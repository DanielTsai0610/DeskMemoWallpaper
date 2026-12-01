using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace DeskMemoWallpaper
{
    public class MinimalPhysicsView : Grid
    {

        private enum ToyShape
        {
            Sphere,
            Capsule,
            Cube
        }

        private class PhysicsBody3D
        {
            public ToyShape Shape;
            public double Scale;
            public double X, Y, Z;
            public double Vx, Vy, Vz;
            public double Radius;
            public double RestHeight;
            public double Mass;
            public double InvMass;
            public double InvIx, InvIy, InvIz;
            public Quaternion Q;
            public double Wx, Wy, Wz;

            // Cached local axes per substep
            public Vector3D Ux, Uy, Uz;

            public ModelVisual3D Visual;
            public GeometryModel3D GeomModel;
            public TranslateTransform3D Translate;
            public QuaternionRotation3D RotQuat;
        }

        private class ContactPoint
        {
            public PhysicsBody3D A;
            public PhysicsBody3D B;
            public Point3D Point;
            public Vector3D Normal;
            public double Pen;
            public double Restitution;
            public double Friction;
            public Vector3D T1;
            public Vector3D T2;
            public double InitialVn;
            public double NormalImpulseSum;
            public double TangentImpulse1;
            public double TangentImpulse2;
        }

        private const int ShadowBufW = 384;
        private const int ShadowBufH = 216;

        private readonly Viewport3D _viewport;
        private readonly Image _shadowImage;
        private readonly WriteableBitmap _shadowBitmap;
        private readonly byte[] _shadowAlphaBuf = new byte[ShadowBufW * ShadowBufH];
        private readonly byte[] _shadowPixelBuf = new byte[ShadowBufW * ShadowBufH * 4];
        private readonly ModelVisual3D _lightRoot;
        private readonly PerspectiveCamera _camera;
        private readonly List<PhysicsBody3D> _bodies = new List<PhysicsBody3D>();
        private readonly List<ContactPoint> _contacts = new List<ContactPoint>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Random _rng = new Random(20261201);

        private double _lastFrameTime;
        private double _minFrameInterval = 1.0 / 60.0;
        private bool _isDark = false;
        private bool _isActive = false;
        private bool _initialized = false;
        private bool _isLoaded = false;
        private bool _isRenderHooked = false;
        private bool _isSleeping = false;
        private int _settledFrames = 0;
        private double[] _snapX;
        private double[] _snapY;
        private double[] _snapZ;
        private double[] _snapQx;
        private double[] _snapQy;
        private double[] _snapQz;
        private double[] _snapQw;

        public bool IsSleeping
        {
            get { return _isSleeping; }
        }

        // Camera orbit / parallax
        private double _camYaw = 0.0;      // radians
        private double _camPitch = 0.38;   // looking down onto the 3D desk
        private double _camDist = 9.9;
        private bool _orbiting = false;
        private Point _lastMousePos;

        // 3D Grab / Drag / Throw
        private PhysicsBody3D _grabbedBody = null;
        private Point3D _grabAnchorPoint;
        private Vector3D _grabOffset3D;
        private double _throwVx = 0;
        private double _throwVy = 0;
        private double _throwVz = 0;
        private double _throwWx = 0;
        private double _throwWy = 0;
        private double _throwWz = 0;

        // Shared meshes
        private MeshGeometry3D _sphereMesh;
        private MeshGeometry3D _capsuleMesh;
        private MeshGeometry3D _cubeMesh;

        // 3D Stage bounds (full desktop arena)
        private const double StageMinZ = -3.4;
        private const double StageMaxZ = 2.6;
        private const double FloorY = 0.0;

        private double GetStageHalfX()
        {
            double w = ActualWidth > 100 ? ActualWidth : 1600;
            double h = ActualHeight > 100 ? ActualHeight : 900;
            double aspect = w / h;
            return Math.Max(3.6, aspect * 3.15);
        }

        public MinimalPhysicsView()
        {
            Background = Brushes.Transparent;
            IsHitTestVisible = true;

            _camera = new PerspectiveCamera
            {
                FieldOfView = 40,
                NearPlaneDistance = 0.2,
                FarPlaneDistance = 80
            };
            UpdateCameraTransform();

            _shadowBitmap = new WriteableBitmap(ShadowBufW, ShadowBufH, 96, 96, PixelFormats.Pbgra32, null);
            _shadowImage = new Image
            {
                Source = _shadowBitmap,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(_shadowImage, BitmapScalingMode.Linear);
            Children.Add(_shadowImage);

            _viewport = new Viewport3D
            {
                Camera = _camera,
                ClipToBounds = false
            };
            _viewport.SizeChanged += delegate { if (_initialized) { RenderShadowBuffer(); if (_isActive) WakePhysics(); } };
            SizeChanged += delegate { if (_initialized) { RenderShadowBuffer(); if (_isActive) WakePhysics(); } };

            _lightRoot = new ModelVisual3D();
            _viewport.Children.Add(_lightRoot);
            Children.Add(_viewport);

            BuildSharedMeshes();
            RebuildLightingAndMaterials();

            Loaded += delegate
            {
                _isLoaded = true;
                UpdateRenderSubscription();
            };
            Unloaded += delegate
            {
                _isLoaded = false;
                UpdateRenderSubscription();
            };

            MouseLeftButtonDown += OnMouseDown;
            MouseRightButtonDown += OnRightDown;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseUp;
            MouseRightButtonUp += OnRightUp;
            MouseWheel += OnMouseWheel;
            LostMouseCapture += delegate { _grabbedBody = null; _orbiting = false; };
        }

        public void SetTheme(bool isDark)
        {
            if (_isDark == isDark && _initialized) return;
            _isDark = isDark;
            RebuildLightingAndMaterials();
            if (_initialized)
                InitSceneBodies();
        }

        private void UpdateRenderSubscription()
        {
            bool want = _isLoaded && _isActive && !_isSleeping;
            if (want && !_isRenderHooked)
            {
                _lastFrameTime = _clock.Elapsed.TotalSeconds;
                CompositionTarget.Rendering += OnRendering;
                _isRenderHooked = true;
            }
            else if (!want && _isRenderHooked)
            {
                CompositionTarget.Rendering -= OnRendering;
                _isRenderHooked = false;
            }
        }

        private void WakePhysics()
        {
            _isSleeping = false;
            _settledFrames = 0;
            _lastFrameTime = _clock.Elapsed.TotalSeconds;
            UpdateRenderSubscription();
        }

        public void SetActive(bool active, bool isTransparentOverlay)
        {
            _isActive = active;
            _minFrameInterval = isTransparentOverlay ? (1.0 / 32.0) : (1.0 / 60.0);
            Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            if (active && !_initialized)
                InitSceneBodies();
            if (active)
                WakePhysics();
            else
                UpdateRenderSubscription();
        }

        public void TriggerHop()
        {
            if (!_isActive) return;
            for (int i = 0; i < _bodies.Count; i++)
            {
                PhysicsBody3D b = _bodies[i];
                b.Vy += 3.2 + _rng.NextDouble() * 2.4;
                b.Vx += (_rng.NextDouble() - 0.5) * 2.6;
                b.Vz += (_rng.NextDouble() - 0.5) * 2.6;
                b.Wx += (_rng.NextDouble() - 0.5) * 6.5;
                b.Wy += (_rng.NextDouble() - 0.5) * 6.5;
                b.Wz += (_rng.NextDouble() - 0.5) * 6.5;
            }
            WakePhysics();
        }

        public void ForceRefreshShadows()
        {
            if (_isActive && !_initialized)
                InitSceneBodies();
            RenderShadowBuffer();
        }

        private void UpdateCameraTransform()
        {
            double targetY = 0.55;
            double cosP = Math.Cos(_camPitch);
            double sinP = Math.Sin(_camPitch);
            double x = _camDist * cosP * Math.Sin(_camYaw);
            double y = targetY + _camDist * sinP;
            double z = _camDist * cosP * Math.Cos(_camYaw);

            _camera.Position = new Point3D(x, y, z);
            Vector3D look = new Vector3D(-x, targetY - y, -z);
            look.Normalize();
            _camera.LookDirection = look;
            _camera.UpDirection = new Vector3D(0, 1, 0);
            if (_initialized && _shadowBitmap != null && !_isRenderHooked)
                RenderShadowBuffer();
        }

        private void BuildSharedMeshes()
        {
            _sphereMesh = BuildSphereMesh(1.0, 26, 18);
            _sphereMesh.Freeze();
            _capsuleMesh = BuildCapsuleMesh(0.46, 0.56, 24, 16);
            _capsuleMesh.Freeze();
            _cubeMesh = BuildRoundedCubeMesh(0.44, 0.10, 7);
            _cubeMesh.Freeze();
        }

        private void RebuildLightingAndMaterials()
        {
            Model3DGroup lights = new Model3DGroup();
            lights.Children.Add(new DirectionalLight(
                _isDark ? Color.FromRgb(245, 242, 236) : Color.FromRgb(255, 252, 246),
                new Vector3D(-0.45, -0.82, -0.55)));
            lights.Children.Add(new DirectionalLight(
                _isDark ? Color.FromRgb(105, 118, 140) : Color.FromRgb(155, 164, 178),
                new Vector3D(0.65, -0.35, 0.55)));
            lights.Children.Add(new AmbientLight(
                _isDark ? Color.FromRgb(64, 68, 78) : Color.FromRgb(118, 114, 108)));

            _lightRoot.Content = lights;

            if (_initialized && _shadowBitmap != null)
                RenderShadowBuffer();
        }

        private void InitSceneBodies()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                _viewport.Children.Remove(_bodies[i].Visual);
            }
            _bodies.Clear();

            Color cream = _isDark ? Color.FromRgb(220, 214, 200) : Color.FromRgb(242, 236, 222);
            Color sand = _isDark ? Color.FromRgb(186, 178, 164) : Color.FromRgb(218, 209, 190);
            Color sage = _isDark ? Color.FromRgb(142, 160, 148) : Color.FromRgb(180, 189, 176);
            Color terra = Color.FromRgb(204, 114, 84);
            Color charcoal = _isDark ? Color.FromRgb(92, 97, 108) : Color.FromRgb(98, 100, 106);

            // Studio cluster resting flush on the 3D tabletop (Y = 0), spaced cleanly in center stage
            AddBody(ToyShape.Sphere, -1.25, 0.42, 0.35, 0.42, cream, 0, 0, 0);
            AddBody(ToyShape.Sphere, -0.78, 0.32, 1.15, 0.32, cream, 0, 0, 0);
            AddBody(ToyShape.Capsule, -0.58, 0.30, -0.68, 0.62, sand, 0, 26, 90);
            AddBody(ToyShape.Capsule, 0.62, 0.30, -0.72, 0.64, sage, 0, -24, 90);
            AddBody(ToyShape.Cube, -0.05, 0.32, 0.25, 0.72, terra, 0, 28, 0);
            AddBody(ToyShape.Cube, -0.15, 0.30, 1.22, 0.66, terra, 0, -18, 0);
            AddBody(ToyShape.Cube, 0.78, 0.30, 0.72, 0.68, charcoal, 0, 18, 0);
            AddBody(ToyShape.Cube, 1.38, 0.32, 0.08, 0.70, charcoal, 0, -32, 0);
            AddBody(ToyShape.Sphere, 0.42, 0.28, 1.48, 0.28, sand, 0, 0, 0);

            for (int i = 0; i < _bodies.Count; i++)
            {
                _bodies[i].RestHeight = ComputeExactRestHeight(_bodies[i]);
                _bodies[i].Y = FloorY + _bodies[i].RestHeight;
            }
            SyncVisualTransforms();

            _initialized = true;
            WakePhysics();
        }

        private static PhysicsBody3D CreatePhysicsBodyData(ToyShape shape, double x, double y, double z, double scale, double rxDeg, double ryDeg, double rzDeg)
        {
            double mass = scale * scale * scale * 8.0;
            double invMass = 1.0 / mass;
            double colRadius;
            double invIx, invIy, invIz;

            if (shape == ToyShape.Sphere)
            {
                colRadius = scale;
                double inertia = 0.4 * mass * scale * scale;
                invIx = invIy = invIz = 1.0 / inertia;
            }
            else if (shape == ToyShape.Capsule)
            {
                colRadius = scale * 1.02;
                double r = 0.46 * scale;
                double h = 0.56 * scale;
                double iy = 0.45 * mass * r * r;
                double len = 2.0 * h + r;
                double ixz = mass * (0.25 * r * r + (1.0 / 12.0) * len * len);
                invIx = 1.0 / ixz;
                invIy = 1.0 / iy;
                invIz = 1.0 / ixz;
            }
            else
            {
                colRadius = scale * 0.69;
                double a = 0.88 * scale;
                double inertia = (1.0 / 6.0) * mass * a * a;
                invIx = invIy = invIz = 1.0 / inertia;
            }

            Quaternion qx = new Quaternion(new Vector3D(1, 0, 0), rxDeg);
            Quaternion qz = new Quaternion(new Vector3D(0, 0, 1), rzDeg);
            Quaternion qy = new Quaternion(new Vector3D(0, 1, 0), ryDeg);
            Quaternion q = Quaternion.Multiply(qy, Quaternion.Multiply(qz, qx));
            q.Normalize();

            PhysicsBody3D body = new PhysicsBody3D
            {
                Shape = shape,
                Scale = scale,
                X = x,
                Y = y,
                Z = z,
                Radius = colRadius,
                RestHeight = scale * 0.44,
                Mass = mass,
                InvMass = invMass,
                InvIx = invIx,
                InvIy = invIy,
                InvIz = invIz,
                Q = q
            };
            body.RestHeight = ComputeExactRestHeight(body);
            return body;
        }

        private void AddBody(ToyShape shape, double x, double y, double z, double scale, Color color, double rx, double ry, double rz)
        {
            MeshGeometry3D mesh;
            if (shape == ToyShape.Sphere)
                mesh = _sphereMesh;
            else if (shape == ToyShape.Capsule)
                mesh = _capsuleMesh;
            else
                mesh = _cubeMesh;

            PhysicsBody3D body = CreatePhysicsBodyData(shape, x, y, z, scale, rx, ry, rz);

            MaterialGroup mat = new MaterialGroup();
            SolidColorBrush difBrush = new SolidColorBrush(color);
            difBrush.Freeze();
            mat.Children.Add(new DiffuseMaterial(difBrush));
            SolidColorBrush specBrush = new SolidColorBrush(Color.FromArgb(42, 255, 255, 255));
            specBrush.Freeze();
            mat.Children.Add(new SpecularMaterial(specBrush, 24.0));
            mat.Freeze();

            GeometryModel3D gm = new GeometryModel3D(mesh, mat);

            ScaleTransform3D st = new ScaleTransform3D(scale, scale, scale);
            QuaternionRotation3D qr = new QuaternionRotation3D(body.Q);
            RotateTransform3D rt = new RotateTransform3D(qr);
            TranslateTransform3D tr = new TranslateTransform3D(x, y, z);

            Transform3DGroup tg = new Transform3DGroup();
            tg.Children.Add(st);
            tg.Children.Add(rt);
            tg.Children.Add(tr);

            ModelVisual3D vis = new ModelVisual3D
            {
                Content = gm,
                Transform = tg
            };

            _viewport.Children.Add(vis);

            body.Visual = vis;
            body.GeomModel = gm;
            body.Translate = tr;
            body.RotQuat = qr;
            _bodies.Add(body);
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isActive) return;
            WakePhysics();
            Point pos = e.GetPosition(_viewport);
            _lastMousePos = pos;
            _throwVx = 0;
            _throwVy = 0;
            _throwVz = 0;
            _throwWx = 0;
            _throwWy = 0;
            _throwWz = 0;

            // 3D Raycast HitTest against meshes in Viewport3D
            PhysicsBody3D hitBody = null;
            VisualTreeHelper.HitTest(
                _viewport,
                null,
                delegate(HitTestResult result)
                {
                    RayMeshGeometry3DHitTestResult meshHit = result as RayMeshGeometry3DHitTestResult;
                    if (meshHit != null)
                    {
                        for (int i = 0; i < _bodies.Count; i++)
                        {
                            if (_bodies[i].GeomModel == meshHit.ModelHit)
                            {
                                hitBody = _bodies[i];
                                return HitTestResultBehavior.Stop;
                            }
                        }
                    }
                    return HitTestResultBehavior.Continue;
                },
                new PointHitTestParameters(pos));

            if (hitBody != null)
            {
                _grabbedBody = hitBody;
                _grabAnchorPoint = new Point3D(hitBody.X, hitBody.Y, hitBody.Z);
                Point3D initialHit;
                if (ScreenToCameraPlane(pos, _grabAnchorPoint, out initialHit))
                    _grabOffset3D = _grabAnchorPoint - initialHit;
                else
                    _grabOffset3D = new Vector3D(0, 0, 0);

                hitBody.Vx = 0;
                hitBody.Vy = 0;
                hitBody.Vz = 0;
                hitBody.Wx = 0;
                hitBody.Wy = 0;
                hitBody.Wz = 0;
                CaptureMouse();
                e.Handled = true;
                return;
            }

            // Clicking empty 3D floor sends a 3D shockwave bounce!
            Point3D floorHit;
            if (ScreenToFloorPlane(pos, 0.0, out floorHit))
            {
                for (int i = 0; i < _bodies.Count; i++)
                {
                    PhysicsBody3D b = _bodies[i];
                    double dx = b.X - floorHit.X;
                    double dz = b.Z - floorHit.Z;
                    double dist = Math.Sqrt(dx * dx + dz * dz);
                    if (dist < 4.5)
                    {
                        double factor = 1.0 - dist / 4.5;
                        double nx = dist > 0.05 ? dx / dist : (_rng.NextDouble() - 0.5);
                        double nz = dist > 0.05 ? dz / dist : (_rng.NextDouble() - 0.5);
                        b.Vy += 3.5 + 3.0 * factor;
                        b.Vx += nx * 3.8 * factor;
                        b.Vz += nz * 3.8 * factor;
                        b.Wx += nz * 6.0 * factor;
                        b.Wz -= nx * 6.0 * factor;
                    }
                }
            }
        }

        private void OnRightDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isActive) return;
            _orbiting = true;
            _lastMousePos = e.GetPosition(this);
            WakePhysics();
            CaptureMouse();
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isActive) return;
            if (_orbiting || _grabbedBody != null)
            {
                if (_isSleeping) WakePhysics();
            }
            Point pos = e.GetPosition(_viewport);

            if (_orbiting)
            {
                double dx = pos.X - _lastMousePos.X;
                double dy = pos.Y - _lastMousePos.Y;
                _camYaw = Clamp(_camYaw - dx * 0.0045, -0.75, 0.75);
                _camPitch = Clamp(_camPitch + dy * 0.004, 0.14, 0.85);
                UpdateCameraTransform();
                _lastMousePos = pos;
                return;
            }

            if (_grabbedBody != null)
            {
                double maxHalfX = GetStageHalfX();
                Point3D worldPt;
                if (ScreenToCameraPlane(pos, _grabAnchorPoint, out worldPt))
                {
                    Point3D target = worldPt + _grabOffset3D;
                    double minH = ComputeExactRestHeight(_grabbedBody);
                    _grabbedBody.RestHeight = minH;

                    double nx = Clamp(target.X, -maxHalfX, maxHalfX);
                    double ny = Clamp(target.Y, FloorY + minH, 4.6);
                    double nz = Clamp(target.Z, StageMinZ, StageMaxZ);

                    double dx = Clamp(nx - _grabbedBody.X, -1.2, 1.2);
                    double dy = Clamp(ny - _grabbedBody.Y, -1.2, 1.2);
                    double dz = Clamp(nz - _grabbedBody.Z, -1.2, 1.2);
                    _throwVx = _throwVx * 0.4 + dx * 28.0;
                    _throwVy = _throwVy * 0.4 + dy * 28.0;
                    _throwVz = _throwVz * 0.4 + dz * 24.0;
                    _throwWz = _throwWz * 0.4 - dx * 6.0;
                    _throwWx = _throwWx * 0.4 + (dz * 6.0 + dy * 3.0);
                    _throwWy = _throwWy * 0.4;

                    _grabbedBody.X += dx;
                    _grabbedBody.Y = Clamp(_grabbedBody.Y + dy, FloorY + minH, 4.6);
                    _grabbedBody.Z += dz;
                    _grabbedBody.Q = IntegrateQuaternion(_grabbedBody.Q, dz * 1.4 + dy * 0.7, 0.0, -dx * 1.4, 1.0);
                }
                _lastMousePos = pos;
            }
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_grabbedBody != null)
            {
                _grabbedBody.Vx = Clamp(_throwVx, -14.0, 14.0);
                _grabbedBody.Vy = Clamp(_throwVy, -14.0, 14.0);
                _grabbedBody.Vz = Clamp(_throwVz, -12.0, 12.0);
                _grabbedBody.Wx = Clamp(_throwWx, -16.0, 16.0);
                _grabbedBody.Wy = Clamp(_throwWy, -16.0, 16.0);
                _grabbedBody.Wz = Clamp(_throwWz, -16.0, 16.0);
                _grabbedBody = null;
                ReleaseMouseCapture();
                e.Handled = true;
            }
        }

        private void OnRightUp(object sender, MouseButtonEventArgs e)
        {
            if (_orbiting)
            {
                _orbiting = false;
                ReleaseMouseCapture();
                e.Handled = true;
            }
        }

        private void OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_isActive) return;
            WakePhysics();
            if (_grabbedBody != null)
            {
                double deltaZ = -e.Delta * 0.003;
                _grabAnchorPoint.Z = Clamp(_grabAnchorPoint.Z + deltaZ, StageMinZ, StageMaxZ);
                _grabbedBody.Z = Clamp(_grabbedBody.Z + deltaZ, StageMinZ, StageMaxZ);
            }
            else
            {
                _camDist = Clamp(_camDist - e.Delta * 0.0035, 6.0, 15.0);
                UpdateCameraTransform();
            }
            e.Handled = true;
        }

        private bool ScreenToFloorPlane(Point screenPos, double planeY, out Point3D hit)
        {
            Point3D origin;
            Vector3D dir;
            if (!GetCameraRay(screenPos, out origin, out dir) || Math.Abs(dir.Y) < 0.001)
            {
                hit = new Point3D();
                return false;
            }
            double t = (planeY - origin.Y) / dir.Y;
            if (t < 0)
            {
                hit = new Point3D();
                return false;
            }
            hit = origin + dir * t;
            return true;
        }

        private bool ScreenToCameraPlane(Point screenPos, Point3D planePoint, out Point3D hit)
        {
            Point3D origin;
            Vector3D dir;
            if (!GetCameraRay(screenPos, out origin, out dir))
            {
                hit = new Point3D();
                return false;
            }
            Vector3D n = _camera.LookDirection;
            n.Normalize();
            double denom = Vector3D.DotProduct(dir, n);
            if (Math.Abs(denom) < 0.001)
            {
                hit = new Point3D();
                return false;
            }
            double t = Vector3D.DotProduct(planePoint - origin, n) / denom;
            if (t < 0)
            {
                hit = new Point3D();
                return false;
            }
            hit = origin + dir * t;
            return true;
        }

        private bool GetCameraRay(Point pos, out Point3D origin, out Vector3D dir)
        {
            double w = _viewport.ActualWidth;
            double h = _viewport.ActualHeight;
            if (w <= 10 || h <= 10)
            {
                origin = new Point3D();
                dir = new Vector3D();
                return false;
            }

            double ndcX = (pos.X / w) * 2.0 - 1.0;
            double ndcY = 1.0 - (pos.Y / h) * 2.0;

            Vector3D forward = _camera.LookDirection;
            forward.Normalize();
            Vector3D right = Vector3D.CrossProduct(forward, _camera.UpDirection);
            right.Normalize();
            Vector3D up = Vector3D.CrossProduct(right, forward);
            up.Normalize();

            double fovRad = _camera.FieldOfView * Math.PI / 180.0;
            double halfW = Math.Tan(fovRad * 0.5);
            double halfH = halfW / (w / h);

            origin = _camera.Position;
            dir = forward + right * (ndcX * halfW) + up * (ndcY * halfH);
            dir.Normalize();
            return true;
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (!_isActive || ActualWidth < 100 || ActualHeight < 100) return;

            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameTime;
            if (dt < _minFrameInterval) return;
            _lastFrameTime = now;
            if (dt > 0.030) dt = 0.030;

            if (!_initialized)
                InitSceneBodies();

            int bodyCount = _bodies.Count;
            if (_snapX == null || _snapX.Length < bodyCount)
            {
                _snapX = new double[bodyCount];
                _snapY = new double[bodyCount];
                _snapZ = new double[bodyCount];
                _snapQx = new double[bodyCount];
                _snapQy = new double[bodyCount];
                _snapQz = new double[bodyCount];
                _snapQw = new double[bodyCount];
            }
            for (int i = 0; i < bodyCount; i++)
            {
                PhysicsBody3D b = _bodies[i];
                _snapX[i] = b.X;
                _snapY[i] = b.Y;
                _snapZ[i] = b.Z;
                _snapQx[i] = b.Q.X;
                _snapQy[i] = b.Q.Y;
                _snapQz[i] = b.Q.Z;
                _snapQw[i] = b.Q.W;
            }

            double subDt = dt * 0.25;
            for (int s = 0; s < 4; s++)
            {
                StepPhysics3D(subDt);
            }

            bool allCalm = (_grabbedBody == null && !_orbiting);
            if (allCalm)
            {
                for (int i = 0; i < bodyCount; i++)
                {
                    PhysicsBody3D b = _bodies[i];
                    double linSq = b.Vx * b.Vx + b.Vy * b.Vy + b.Vz * b.Vz;
                    double angSq = b.Wx * b.Wx + b.Wy * b.Wy + b.Wz * b.Wz;
                    if (linSq >= 0.0004 || angSq >= 0.0025)
                    {
                        allCalm = false;
                        break;
                    }
                    double dx = Math.Abs(b.X - _snapX[i]);
                    double dy = Math.Abs(b.Y - _snapY[i]);
                    double dz = Math.Abs(b.Z - _snapZ[i]);
                    double dqx = Math.Abs(b.Q.X - _snapQx[i]);
                    double dqy = Math.Abs(b.Q.Y - _snapQy[i]);
                    double dqz = Math.Abs(b.Q.Z - _snapQz[i]);
                    double dqw = Math.Abs(b.Q.W - _snapQw[i]);
                    if (dx >= 1e-4 || dy >= 1e-4 || dz >= 1e-4
                        || dqx >= 1e-4 || dqy >= 1e-4 || dqz >= 1e-4 || dqw >= 1e-4)
                    {
                        allCalm = false;
                        break;
                    }
                }
            }

            if (allCalm)
            {
                _settledFrames++;
                if (_settledFrames >= 35)
                {
                    SyncVisualTransforms();
                    _isSleeping = true;
                    UpdateRenderSubscription();
                    return;
                }
            }
            else
            {
                _settledFrames = 0;
            }
            SyncVisualTransforms();
        }

        private void StepPhysics3D(double dt)
        {
            StepPhysicsList(_bodies, _contacts, _grabbedBody, GetStageHalfX(), dt);
        }

        private static void StepPhysicsList(
            List<PhysicsBody3D> bodies,
            List<ContactPoint> contacts,
            PhysicsBody3D grabbedBody,
            double maxHalfX,
            double dt)
        {
            const double gravity = -14.5;
            const double ceilingY = 4.8;
            double linAir = Math.Pow(0.992, dt * 60.0);
            double angAir = Math.Pow(0.985, dt * 60.0);
            double floorRollDamp = Math.Pow(0.975, dt * 60.0);

            // Phase 1: Forces, mild air drag, and cache body axes
            for (int i = 0; i < bodies.Count; i++)
            {
                PhysicsBody3D b = bodies[i];
                GetLocalAxes(b, out b.Ux, out b.Uy, out b.Uz);
                if (b == grabbedBody) continue;

                b.Vy += gravity * dt;
                b.Vx *= linAir;
                b.Vy *= linAir;
                b.Vz *= linAir;
                b.Wx *= angAir;
                b.Wy *= angAir;
                b.Wz *= angAir;
            }

            // Phase 2: Generate all static boundary & body-pair contacts
            contacts.Clear();
            for (int i = 0; i < bodies.Count; i++)
            {
                PhysicsBody3D b = bodies[i];
                if (b == grabbedBody) continue;
                GenerateBoundaryContacts(b, maxHalfX, ceilingY, contacts);
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    GeneratePairContacts(bodies[i], bodies[j], contacts);
                }
            }

            // Phase 3: Precompute tangent frames & initial relative velocities, then Sequential Impulse Solver (8 iterations)
            for (int k = 0; k < contacts.Count; k++)
            {
                ContactPoint c = contacts[k];
                Vector3D seed = Math.Abs(c.Normal.X) < 0.7 ? new Vector3D(1, 0, 0) : new Vector3D(0, 0, 1);
                c.T1 = Vector3D.CrossProduct(c.Normal, seed);
                c.T1.Normalize();
                c.T2 = Vector3D.CrossProduct(c.Normal, c.T1);
                c.T2.Normalize();

                Vector3D rA = (c.A != null) ? (c.Point - new Point3D(c.A.X, c.A.Y, c.A.Z)) : new Vector3D();
                Vector3D rB = c.Point - new Point3D(c.B.X, c.B.Y, c.B.Z);
                Vector3D vA = GetPointVelocity(c.A, grabbedBody, rA);
                Vector3D vB = GetPointVelocity(c.B, grabbedBody, rB);
                c.InitialVn = Vector3D.DotProduct(vB - vA, c.Normal);
            }

            double invDt = dt > 1e-6 ? (1.0 / dt) : 60.0;
            for (int iter = 0; iter < 8; iter++)
            {
                for (int k = 0; k < contacts.Count; k++)
                {
                    ContactPoint c = contacts[k];
                    double invMassA = (c.A != null && c.A != grabbedBody) ? c.A.InvMass : 0.0;
                    double invMassB = (c.B != null && c.B != grabbedBody) ? c.B.InvMass : 0.0;
                    if (invMassA <= 0.0 && invMassB <= 0.0) continue;

                    Vector3D rA = (c.A != null) ? (c.Point - new Point3D(c.A.X, c.A.Y, c.A.Z)) : new Vector3D();
                    Vector3D rB = c.Point - new Point3D(c.B.X, c.B.Y, c.B.Z);

                    // Normal impulse
                    Vector3D vA = GetPointVelocity(c.A, grabbedBody, rA);
                    Vector3D vB = GetPointVelocity(c.B, grabbedBody, rB);
                    double vn = Vector3D.DotProduct(vB - vA, c.Normal);

                    double kN = ComputeEffectiveMass(c.A, c.B, grabbedBody, rA, rB, c.Normal, invMassA, invMassB);
                    if (kN > 1e-10)
                    {
                        double effRest = (c.InitialVn < -0.9) ? c.Restitution : 0.0;
                        double bias = 0.16 * invDt * Math.Max(0.0, c.Pen - 0.002);
                        double dJn = (bias - effRest * c.InitialVn - vn) / kN;
                        double newSum = Math.Max(0.0, c.NormalImpulseSum + dJn);
                        double appliedJn = newSum - c.NormalImpulseSum;
                        c.NormalImpulseSum = newSum;

                        if (Math.Abs(appliedJn) > 1e-12)
                        {
                            Vector3D jn = c.Normal * appliedJn;
                            ApplyImpulse(c.A, c.B, grabbedBody, rA, rB, jn, invMassA, invMassB);
                        }
                    }

                    // Coulomb friction impulses (T1, T2)
                    if (c.NormalImpulseSum > 0.0)
                    {
                        vA = GetPointVelocity(c.A, grabbedBody, rA);
                        vB = GetPointVelocity(c.B, grabbedBody, rB);
                        Vector3D vRel = vB - vA;

                        double kT1 = ComputeEffectiveMass(c.A, c.B, grabbedBody, rA, rB, c.T1, invMassA, invMassB);
                        double kT2 = ComputeEffectiveMass(c.A, c.B, grabbedBody, rA, rB, c.T2, invMassA, invMassB);
                        double dJt1 = kT1 > 1e-10 ? (-Vector3D.DotProduct(vRel, c.T1) / kT1) : 0.0;
                        double dJt2 = kT2 > 1e-10 ? (-Vector3D.DotProduct(vRel, c.T2) / kT2) : 0.0;

                        double newT1 = c.TangentImpulse1 + dJt1;
                        double newT2 = c.TangentImpulse2 + dJt2;
                        double maxF = c.Friction * c.NormalImpulseSum;
                        double lenSq = newT1 * newT1 + newT2 * newT2;
                        if (lenSq > maxF * maxF && lenSq > 1e-16)
                        {
                            double scale = maxF / Math.Sqrt(lenSq);
                            newT1 *= scale;
                            newT2 *= scale;
                        }
                        double appliedT1 = newT1 - c.TangentImpulse1;
                        double appliedT2 = newT2 - c.TangentImpulse2;
                        c.TangentImpulse1 = newT1;
                        c.TangentImpulse2 = newT2;

                        if (Math.Abs(appliedT1) > 1e-12 || Math.Abs(appliedT2) > 1e-12)
                        {
                            Vector3D jt = c.T1 * appliedT1 + c.T2 * appliedT2;
                            ApplyImpulse(c.A, c.B, grabbedBody, rA, rB, jt, invMassA, invMassB);
                        }
                    }
                }
            }

            // Phase 4: Integrate positions & quaternions, mild floor rolling resistance, anti-tunneling guard
            for (int i = 0; i < bodies.Count; i++)
            {
                PhysicsBody3D b = bodies[i];
                if (b == grabbedBody) continue;

                b.X += b.Vx * dt;
                b.Y += b.Vy * dt;
                b.Z += b.Vz * dt;
                b.Q = IntegrateQuaternion(b.Q, b.Wx, b.Wy, b.Wz, dt);

                GetLocalAxes(b, out b.Ux, out b.Uy, out b.Uz);
                b.RestHeight = ComputeRestHeightFromAxes(b);

                if (b.Y <= FloorY + b.RestHeight + 0.02)
                {
                    b.Wx *= floorRollDamp;
                    b.Wy *= floorRollDamp;
                    b.Wz *= floorRollDamp;

                    double linSpeedSq = b.Vx * b.Vx + b.Vy * b.Vy + b.Vz * b.Vz;
                    double angSpeedSq = b.Wx * b.Wx + b.Wy * b.Wy + b.Wz * b.Wz;
                    if (linSpeedSq < 0.0004 && angSpeedSq < 0.0025)
                    {
                        b.Vx = 0.0;
                        b.Vy = 0.0;
                        b.Vz = 0.0;
                        b.Wx = 0.0;
                        b.Wy = 0.0;
                        b.Wz = 0.0;
                    }
                }

                if (b.Y < FloorY + b.RestHeight - 0.04)
                {
                    b.Y = FloorY + b.RestHeight - 0.04;
                    if (b.Vy < 0.0) b.Vy = 0.0;
                }
                if (b.Y > ceilingY)
                {
                    b.Y = ceilingY;
                    if (b.Vy > 0.0) b.Vy = -b.Vy * 0.3;
                }
            }
        }

        private static Vector3D GetPointVelocity(PhysicsBody3D b, PhysicsBody3D grabbedBody, Vector3D r)
        {
            if (b == null || b == grabbedBody) return new Vector3D();
            Vector3D w = new Vector3D(b.Wx, b.Wy, b.Wz);
            Vector3D wCrossR = Vector3D.CrossProduct(w, r);
            return new Vector3D(b.Vx + wCrossR.X, b.Vy + wCrossR.Y, b.Vz + wCrossR.Z);
        }

        private static double ComputeEffectiveMass(
            PhysicsBody3D a, PhysicsBody3D b, PhysicsBody3D grabbedBody,
            Vector3D rA, Vector3D rB, Vector3D dir,
            double invMassA, double invMassB)
        {
            double angTerm = 0.0;
            if (invMassA > 0.0 && a != null && a != grabbedBody)
            {
                Vector3D rACrossD = Vector3D.CrossProduct(rA, dir);
                Vector3D invIrA = ApplyWorldInvInertia(a, rACrossD);
                angTerm += Vector3D.DotProduct(Vector3D.CrossProduct(invIrA, rA), dir);
            }
            if (invMassB > 0.0 && b != null && b != grabbedBody)
            {
                Vector3D rBCrossD = Vector3D.CrossProduct(rB, dir);
                Vector3D invIrB = ApplyWorldInvInertia(b, rBCrossD);
                angTerm += Vector3D.DotProduct(Vector3D.CrossProduct(invIrB, rB), dir);
            }
            return invMassA + invMassB + angTerm;
        }

        private static void ApplyImpulse(
            PhysicsBody3D a, PhysicsBody3D b, PhysicsBody3D grabbedBody,
            Vector3D rA, Vector3D rB, Vector3D impulse,
            double invMassA, double invMassB)
        {
            if (invMassA > 0.0 && a != null && a != grabbedBody)
            {
                a.Vx -= impulse.X * invMassA;
                a.Vy -= impulse.Y * invMassA;
                a.Vz -= impulse.Z * invMassA;
                Vector3D angA = ApplyWorldInvInertia(a, Vector3D.CrossProduct(rA, impulse));
                a.Wx -= angA.X;
                a.Wy -= angA.Y;
                a.Wz -= angA.Z;
            }
            if (invMassB > 0.0 && b != null && b != grabbedBody)
            {
                b.Vx += impulse.X * invMassB;
                b.Vy += impulse.Y * invMassB;
                b.Vz += impulse.Z * invMassB;
                Vector3D angB = ApplyWorldInvInertia(b, Vector3D.CrossProduct(rB, impulse));
                b.Wx += angB.X;
                b.Wy += angB.Y;
                b.Wz += angB.Z;
            }
        }

        private static Vector3D ApplyWorldInvInertia(PhysicsBody3D b, Vector3D v)
        {
            double lx = Vector3D.DotProduct(v, b.Ux) * b.InvIx;
            double ly = Vector3D.DotProduct(v, b.Uy) * b.InvIy;
            double lz = Vector3D.DotProduct(v, b.Uz) * b.InvIz;
            return b.Ux * lx + b.Uy * ly + b.Uz * lz;
        }

        private static Quaternion IntegrateQuaternion(Quaternion q, double wx, double wy, double wz, double dt)
        {
            double wLen = Math.Sqrt(wx * wx + wy * wy + wz * wz);
            if (wLen <= 1e-8) return q;
            double halfAngle = 0.5 * wLen * dt;
            double s = Math.Sin(halfAngle) / wLen;
            Quaternion dq = new Quaternion(wx * s, wy * s, wz * s, Math.Cos(halfAngle));
            Quaternion next = Quaternion.Multiply(dq, q);
            next.Normalize();
            return next;
        }

        private static void GenerateBoundaryContacts(
            PhysicsBody3D b,
            double maxHalfX,
            double ceilingY,
            List<ContactPoint> contacts)
        {
            double skin = GetSkinRadius(b);
            double friction = (b.Shape == ToyShape.Sphere) ? 0.45 : 0.56;
            const double restitution = 0.34;
            Point3D center = new Point3D(b.X, b.Y, b.Z);

            if (b.Shape == ToyShape.Sphere)
            {
                TestPointAgainstPlanes(b, center, skin, friction, restitution, maxHalfX, ceilingY, contacts);
            }
            else if (b.Shape == ToyShape.Capsule)
            {
                double hc = 0.56 * b.Scale;
                TestPointAgainstPlanes(b, center - b.Uy * hc, skin, friction, restitution, maxHalfX, ceilingY, contacts);
                TestPointAgainstPlanes(b, center + b.Uy * hc, skin, friction, restitution, maxHalfX, ceilingY, contacts);
            }
            else
            {
                double inner = 0.34 * b.Scale;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iy = -1; iy <= 1; iy += 2)
                    {
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            Point3D pt = center + b.Ux * (ix * inner) + b.Uy * (iy * inner) + b.Uz * (iz * inner);
                            TestPointAgainstPlanes(b, pt, skin, friction, restitution, maxHalfX, ceilingY, contacts);
                        }
                    }
                }
            }
        }

        private static void TestPointAgainstPlanes(
            PhysicsBody3D b,
            Point3D pt,
            double skin,
            double friction,
            double restitution,
            double maxHalfX,
            double ceilingY,
            List<ContactPoint> contacts)
        {
            const double specMargin = 0.0015;

            // Floor (Y >= FloorY)
            double dFloor = pt.Y - FloorY;
            if (dFloor < skin + specMargin)
            {
                Vector3D n = new Vector3D(0, 1, 0);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = Math.Max(0.0, skin - dFloor),
                    Restitution = restitution,
                    Friction = friction
                });
            }

            // Ceiling (Y <= ceilingY)
            double dCeil = ceilingY - pt.Y;
            if (dCeil < skin)
            {
                Vector3D n = new Vector3D(0, -1, 0);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = skin - dCeil,
                    Restitution = restitution,
                    Friction = friction
                });
            }

            // Left wall (X >= -maxHalfX)
            double dLeft = pt.X - (-maxHalfX);
            if (dLeft < skin)
            {
                Vector3D n = new Vector3D(1, 0, 0);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = skin - dLeft,
                    Restitution = 0.50,
                    Friction = friction
                });
            }

            // Right wall (X <= maxHalfX)
            double dRight = maxHalfX - pt.X;
            if (dRight < skin)
            {
                Vector3D n = new Vector3D(-1, 0, 0);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = skin - dRight,
                    Restitution = 0.50,
                    Friction = friction
                });
            }

            // Back wall (Z >= StageMinZ)
            double dBack = pt.Z - StageMinZ;
            if (dBack < skin)
            {
                Vector3D n = new Vector3D(0, 0, 1);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = skin - dBack,
                    Restitution = 0.50,
                    Friction = friction
                });
            }

            // Front wall (Z <= StageMaxZ)
            double dFront = StageMaxZ - pt.Z;
            if (dFront < skin)
            {
                Vector3D n = new Vector3D(0, 0, -1);
                contacts.Add(new ContactPoint
                {
                    A = null,
                    B = b,
                    Point = pt - n * skin,
                    Normal = n,
                    Pen = skin - dFront,
                    Restitution = 0.50,
                    Friction = friction
                });
            }
        }

        private static void GeneratePairContacts(PhysicsBody3D a, PhysicsBody3D b, List<ContactPoint> contacts)
        {
            double broadR = a.Radius + b.Radius + 0.04;
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double dz = b.Z - a.Z;
            if (dx * dx + dy * dy + dz * dz > broadR * broadR)
                return;

            double friction = (a.Shape == ToyShape.Sphere || b.Shape == ToyShape.Sphere) ? 0.46 : 0.56;
            const double restitution = 0.36;

            if (a.Shape == ToyShape.Cube && b.Shape == ToyShape.Cube)
            {
                EmitCubeCubeContacts(a, b, friction, restitution, contacts);
                return;
            }

            if (a.Shape == ToyShape.Sphere && b.Shape == ToyShape.Sphere)
            {
                double minDist = a.Scale + b.Scale;
                double dSq = dx * dx + dy * dy + dz * dz;
                if (dSq >= minDist * minDist) return;
                Vector3D normal;
                double pen;
                if (dSq > 1e-10)
                {
                    double dist = Math.Sqrt(dSq);
                    normal = new Vector3D(dx / dist, dy / dist, dz / dist);
                    pen = minDist - dist;
                }
                else
                {
                    normal = new Vector3D(0, 1, 0);
                    pen = minDist;
                }
                Point3D contactPt = new Point3D(a.X, a.Y, a.Z) + normal * (a.Scale - 0.5 * pen);
                contacts.Add(new ContactPoint
                {
                    A = a, B = b, Point = contactPt, Normal = normal,
                    Pen = pen, Restitution = restitution, Friction = friction
                });
                return;
            }

            if (a.Shape == ToyShape.Capsule && b.Shape == ToyShape.Capsule)
            {
                EmitCapsuleCapsuleContacts(a, b, friction, restitution, contacts);
                return;
            }

            if (a.Shape == ToyShape.Sphere || b.Shape == ToyShape.Sphere)
            {
                bool sphereIsA = (a.Shape == ToyShape.Sphere);
                PhysicsBody3D sph = sphereIsA ? a : b;
                PhysicsBody3D other = sphereIsA ? b : a;
                Point3D sphC = new Point3D(sph.X, sph.Y, sph.Z);
                Point3D corePt = ProjectPointOntoCore(other, sphC);
                double otherSkin = GetSkinRadius(other);
                double minDist = sph.Scale + otherSkin;
                Vector3D diff = sphC - corePt;
                double dSq = diff.LengthSquared;

                if (dSq >= minDist * minDist) return;

                Vector3D dirOtherToSph;
                double pen;
                if (dSq > 1e-10)
                {
                    double dist = Math.Sqrt(dSq);
                    dirOtherToSph = diff / dist;
                    pen = minDist - dist;
                }
                else if (other.Shape == ToyShape.Cube)
                {
                    double insideDepth;
                    ClosestPointOnObbExit(other, sphC, 0.34 * other.Scale, out corePt, out dirOtherToSph, out insideDepth);
                    pen = minDist + insideDepth;
                }
                else
                {
                    Vector3D cDiff = sphC - new Point3D(other.X, other.Y, other.Z);
                    dirOtherToSph = cDiff.LengthSquared > 1e-10 ? cDiff : new Vector3D(0, 1, 0);
                    dirOtherToSph.Normalize();
                    pen = minDist;
                }

                Vector3D normal = sphereIsA ? -dirOtherToSph : dirOtherToSph;
                Point3D contactPt = corePt + dirOtherToSph * (otherSkin - 0.5 * pen);
                contacts.Add(new ContactPoint
                {
                    A = a, B = b, Point = contactPt, Normal = normal,
                    Pen = pen, Restitution = restitution, Friction = friction
                });
                return;
            }

            // Capsule vs Cube
            bool capIsA = (a.Shape == ToyShape.Capsule);
            EmitCapsuleCubeContacts(a, b, capIsA ? a : b, capIsA ? b : a, capIsA, friction, restitution, contacts);
        }

        private static void EmitCapsuleCapsuleContacts(
            PhysicsBody3D a, PhysicsBody3D b,
            double friction, double restitution,
            List<ContactPoint> contacts)
        {
            double rA = 0.46 * a.Scale;
            double rB = 0.46 * b.Scale;
            double hA = 0.56 * a.Scale;
            double hB = 0.56 * b.Scale;
            double minDist = rA + rB;

            Point3D cA = new Point3D(a.X, a.Y, a.Z);
            Point3D cB = new Point3D(b.X, b.Y, b.Z);
            Point3D a0 = cA - a.Uy * hA;
            Point3D a1 = cA + a.Uy * hA;
            Point3D b0 = cB - b.Uy * hB;
            Point3D b1 = cB + b.Uy * hB;

            List<Point3D> pts = new List<Point3D>(4);

            Point3D pA, pB;
            ClosestPointsOnSegments(a0, a1, b0, b1, out pA, out pB);
            TryAddCapsulePairPoint(a, b, pA, pB, rA, minDist, friction, restitution, pts, contacts);

            if (Math.Abs(Vector3D.DotProduct(a.Uy, b.Uy)) > 0.90)
            {
                Point3D[] aEnds = new Point3D[] { a0, a1 };
                for (int i = 0; i < 2; i++)
                {
                    Point3D qB = ProjectPointOntoSegment(aEnds[i], b0, b1);
                    TryAddCapsulePairPoint(a, b, aEnds[i], qB, rA, minDist, friction, restitution, pts, contacts);
                }
                Point3D[] bEnds = new Point3D[] { b0, b1 };
                for (int i = 0; i < 2; i++)
                {
                    Point3D qA = ProjectPointOntoSegment(bEnds[i], a0, a1);
                    TryAddCapsulePairPoint(a, b, qA, bEnds[i], rA, minDist, friction, restitution, pts, contacts);
                }
            }
        }

        private static void TryAddCapsulePairPoint(
            PhysicsBody3D a, PhysicsBody3D b,
            Point3D pA, Point3D pB,
            double rA, double minDist,
            double friction, double restitution,
            List<Point3D> seenPts, List<ContactPoint> contacts)
        {
            if (seenPts.Count >= 2) return;
            Vector3D diff = pB - pA;
            double dSq = diff.LengthSquared;
            if (dSq >= minDist * minDist) return;

            Vector3D normal;
            double pen;
            if (dSq > 1e-10)
            {
                double dist = Math.Sqrt(dSq);
                normal = diff / dist;
                pen = minDist - dist;
            }
            else
            {
                Vector3D cDiff = new Point3D(b.X, b.Y, b.Z) - new Point3D(a.X, a.Y, a.Z);
                normal = cDiff.LengthSquared > 1e-10 ? cDiff : new Vector3D(0, 1, 0);
                normal.Normalize();
                pen = minDist;
            }

            Point3D contactPt = pA + normal * (rA - 0.5 * pen);
            for (int k = 0; k < seenPts.Count; k++)
            {
                if ((contactPt - seenPts[k]).LengthSquared < 0.01)
                    return;
            }
            seenPts.Add(contactPt);
            contacts.Add(new ContactPoint
            {
                A = a, B = b, Point = contactPt, Normal = normal,
                Pen = pen, Restitution = restitution, Friction = friction
            });
        }

        private static void EmitCapsuleCubeContacts(
            PhysicsBody3D a, PhysicsBody3D b,
            PhysicsBody3D cap, PhysicsBody3D cube,
            bool capIsA,
            double friction, double restitution,
            List<ContactPoint> contacts)
        {
            double rCap = 0.46 * cap.Scale;
            double hCap = 0.56 * cap.Scale;
            double hCube = 0.34 * cube.Scale;
            double bevelCube = 0.10 * cube.Scale;
            double minDist = rCap + bevelCube;

            Point3D cCap = new Point3D(cap.X, cap.Y, cap.Z);
            Point3D s0 = cCap - cap.Uy * hCap;
            Point3D s1 = cCap + cap.Uy * hCap;

            // Iterative closest point on capsule segment to cube core
            Point3D pCap = cCap;
            Point3D pCube = new Point3D(cube.X, cube.Y, cube.Z);
            for (int iter = 0; iter < 6; iter++)
            {
                pCube = ProjectPointOntoCore(cube, pCap);
                pCap = ProjectPointOntoCore(cap, pCube);
            }

            Point3D[] candidates = new Point3D[] { pCap, s0, s1 };
            List<Point3D> emittedPts = new List<Point3D>(3);
            double dedupSq = Math.Pow(0.08 * cap.Scale, 2.0);

            for (int i = 0; i < candidates.Length; i++)
            {
                Point3D cPt = candidates[i];
                if (i > 0 && (cPt - pCap).LengthSquared < dedupSq)
                    continue;

                Point3D qPt = ProjectPointOntoCore(cube, cPt);
                Vector3D diff = cPt - qPt;
                double dSq = diff.LengthSquared;
                if (dSq >= minDist * minDist)
                    continue;

                Vector3D dirCubeToCap;
                double pen;
                if (dSq > 1e-10)
                {
                    double dist = Math.Sqrt(dSq);
                    dirCubeToCap = diff / dist;
                    pen = minDist - dist;
                }
                else
                {
                    double insideDepth;
                    ClosestPointOnObbExit(cube, cPt, hCube, out qPt, out dirCubeToCap, out insideDepth);
                    pen = minDist + insideDepth;
                }

                Point3D contactPt = qPt + dirCubeToCap * (bevelCube - 0.5 * pen);
                bool dup = false;
                for (int k = 0; k < emittedPts.Count; k++)
                {
                    if ((contactPt - emittedPts[k]).LengthSquared < dedupSq)
                    {
                        dup = true;
                        break;
                    }
                }
                if (dup) continue;

                emittedPts.Add(contactPt);
                contacts.Add(new ContactPoint
                {
                    A = a,
                    B = b,
                    Point = contactPt,
                    Normal = capIsA ? -dirCubeToCap : dirCubeToCap,
                    Pen = pen,
                    Restitution = restitution,
                    Friction = friction
                });
            }
        }

        private static void EmitCubeCubeContacts(
            PhysicsBody3D a, PhysicsBody3D b,
            double friction, double restitution,
            List<ContactPoint> contacts)
        {
            double hA = 0.34 * a.Scale;
            double bevelA = 0.10 * a.Scale;
            double hB = 0.34 * b.Scale;
            double bevelB = 0.10 * b.Scale;
            double totalBevel = bevelA + bevelB;

            Point3D cA = new Point3D(a.X, a.Y, a.Z);
            Point3D cB = new Point3D(b.X, b.Y, b.Z);
            Vector3D d = cB - cA;

            Vector3D[] axesA = new Vector3D[] { a.Ux, a.Uy, a.Uz };
            Vector3D[] axesB = new Vector3D[] { b.Ux, b.Uy, b.Uz };

            double bestFaceOverlap = double.MaxValue;
            int bestFaceIdx = -1; // 0..2 for A, 3..5 for B
            Vector3D bestFaceNormal = new Vector3D();

            // 3 face axes of A
            for (int i = 0; i < 3; i++)
            {
                Vector3D axis = axesA[i];
                double rProj = hA + hB * (Math.Abs(Vector3D.DotProduct(axis, axesB[0]))
                                        + Math.Abs(Vector3D.DotProduct(axis, axesB[1]))
                                        + Math.Abs(Vector3D.DotProduct(axis, axesB[2]))) + totalBevel;
                double dist = Vector3D.DotProduct(d, axis);
                double overlap = rProj - Math.Abs(dist);
                if (overlap <= -0.0015) return;
                if (overlap < bestFaceOverlap)
                {
                    bestFaceOverlap = overlap;
                    bestFaceIdx = i;
                    bestFaceNormal = dist >= 0.0 ? axis : -axis;
                }
            }

            // 3 face axes of B
            for (int j = 0; j < 3; j++)
            {
                Vector3D axis = axesB[j];
                double rProj = hB + hA * (Math.Abs(Vector3D.DotProduct(axis, axesA[0]))
                                        + Math.Abs(Vector3D.DotProduct(axis, axesA[1]))
                                        + Math.Abs(Vector3D.DotProduct(axis, axesA[2]))) + totalBevel;
                double dist = Vector3D.DotProduct(d, axis);
                double overlap = rProj - Math.Abs(dist);
                if (overlap <= -0.0015) return;
                if (overlap < bestFaceOverlap)
                {
                    bestFaceOverlap = overlap;
                    bestFaceIdx = 3 + j;
                    bestFaceNormal = dist >= 0.0 ? axis : -axis;
                }
            }

            // 9 edge-edge cross axes
            double bestEdgeOverlap = double.MaxValue;
            int bestEdgeI = -1;
            int bestEdgeJ = -1;
            Vector3D bestEdgeNormal = new Vector3D();

            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    Vector3D axis = Vector3D.CrossProduct(axesA[i], axesB[j]);
                    double lenSq = axis.LengthSquared;
                    if (lenSq < 1e-8) continue;
                    axis /= Math.Sqrt(lenSq);

                    double rA = hA * (Math.Abs(Vector3D.DotProduct(axis, axesA[0]))
                                    + Math.Abs(Vector3D.DotProduct(axis, axesA[1]))
                                    + Math.Abs(Vector3D.DotProduct(axis, axesA[2])));
                    double rB = hB * (Math.Abs(Vector3D.DotProduct(axis, axesB[0]))
                                    + Math.Abs(Vector3D.DotProduct(axis, axesB[1]))
                                    + Math.Abs(Vector3D.DotProduct(axis, axesB[2])));
                    double dist = Vector3D.DotProduct(d, axis);
                    double overlap = (rA + rB + totalBevel) - Math.Abs(dist);
                    if (overlap <= 0.0) return;
                    if (overlap < bestEdgeOverlap)
                    {
                        bestEdgeOverlap = overlap;
                        bestEdgeI = i;
                        bestEdgeJ = j;
                        bestEdgeNormal = dist >= 0.0 ? axis : -axis;
                    }
                }
            }

            // Prefer face contact unless edge-edge overlap is strictly smaller
            if (bestEdgeI >= 0 && bestEdgeOverlap < bestFaceOverlap * 0.96 - 1e-4)
            {
                Vector3D L = bestEdgeNormal; // A -> B
                Point3D midA = cA;
                for (int k = 0; k < 3; k++)
                {
                    if (k != bestEdgeI)
                        midA += axesA[k] * (Vector3D.DotProduct(axesA[k], L) >= 0.0 ? hA : -hA);
                }
                Point3D midB = cB;
                for (int m = 0; m < 3; m++)
                {
                    if (m != bestEdgeJ)
                        midB += axesB[m] * (Vector3D.DotProduct(axesB[m], -L) >= 0.0 ? hB : -hB);
                }

                Point3D segA0 = midA - axesA[bestEdgeI] * hA;
                Point3D segA1 = midA + axesA[bestEdgeI] * hA;
                Point3D segB0 = midB - axesB[bestEdgeJ] * hB;
                Point3D segB1 = midB + axesB[bestEdgeJ] * hB;
                Point3D pA, pB;
                ClosestPointsOnSegments(segA0, segA1, segB0, segB1, out pA, out pB);

                Point3D contactPt = new Point3D(0.5 * (pA.X + pB.X), 0.5 * (pA.Y + pB.Y), 0.5 * (pA.Z + pB.Z))
                                  + L * ((bevelA - bevelB) * 0.5);
                contacts.Add(new ContactPoint
                {
                    A = a, B = b, Point = contactPt, Normal = L,
                    Pen = bestEdgeOverlap, Restitution = restitution, Friction = friction
                });
                return;
            }

            // Face-to-face Sutherland-Hodgman clipping
            bool refIsA = bestFaceIdx < 3;
            PhysicsBody3D refBody = refIsA ? a : b;
            PhysicsBody3D incBody = refIsA ? b : a;
            double hRef = refIsA ? hA : hB;
            double bevelRef = refIsA ? bevelA : bevelB;
            double hInc = refIsA ? hB : hA;
            double bevelInc = refIsA ? bevelB : bevelA;
            Vector3D[] refAxes = refIsA ? axesA : axesB;
            Vector3D[] incAxes = refIsA ? axesB : axesA;
            Point3D refCenter = refIsA ? cA : cB;
            Point3D incCenter = refIsA ? cB : cA;

            int refAxisIdx = refIsA ? bestFaceIdx : (bestFaceIdx - 3);
            Vector3D contactNormal = bestFaceNormal; // always A -> B
            Vector3D refOutNormal = refIsA ? contactNormal : -contactNormal;
            Vector3D refU = refAxes[(refAxisIdx + 1) % 3];
            Vector3D refV = refAxes[(refAxisIdx + 2) % 3];
            Point3D refFaceCenter = refCenter + refOutNormal * hRef;

            // Find most anti-parallel incident face
            int incAxisIdx = 0;
            double minDot = double.MaxValue;
            Vector3D incN = incAxes[0];
            for (int k = 0; k < 3; k++)
            {
                double dp = Vector3D.DotProduct(incAxes[k], refOutNormal);
                if (dp < minDot) { minDot = dp; incAxisIdx = k; incN = incAxes[k]; }
                if (-dp < minDot) { minDot = -dp; incAxisIdx = k; incN = -incAxes[k]; }
            }
            Vector3D incU = incAxes[(incAxisIdx + 1) % 3];
            Vector3D incV = incAxes[(incAxisIdx + 2) % 3];
            Point3D incFaceCenter = incCenter + incN * hInc;

            List<Point3D> poly = new List<Point3D>(8);
            poly.Add(incFaceCenter - incU * hInc - incV * hInc);
            poly.Add(incFaceCenter + incU * hInc - incV * hInc);
            poly.Add(incFaceCenter + incU * hInc + incV * hInc);
            poly.Add(incFaceCenter - incU * hInc + incV * hInc);

            double sideLimit = hRef + bevelRef;
            poly = ClipPolygonAgainstPlane(poly, refFaceCenter + refU * sideLimit, refU);
            poly = ClipPolygonAgainstPlane(poly, refFaceCenter - refU * sideLimit, -refU);
            poly = ClipPolygonAgainstPlane(poly, refFaceCenter + refV * sideLimit, refV);
            poly = ClipPolygonAgainstPlane(poly, refFaceCenter - refV * sideLimit, -refV);

            List<Point3D> candPts = new List<Point3D>(8);
            List<double> candPens = new List<double>(8);
            double refTotalDepth = hRef + bevelRef + bevelInc;
            for (int i = 0; i < poly.Count; i++)
            {
                double distFromRefCore = Vector3D.DotProduct(poly[i] - refCenter, refOutNormal);
                double rawPen = refTotalDepth - distFromRefCore;
                if (rawPen > -0.0015)
                {
                    double pen = Math.Max(0.0, rawPen);
                    Point3D cPt = poly[i] - refOutNormal * (bevelInc - 0.5 * pen);
                    bool dup = false;
                    for (int k = 0; k < candPts.Count; k++)
                    {
                        if ((cPt - candPts[k]).LengthSquared < 1e-6)
                        {
                            if (pen > candPens[k]) candPens[k] = pen;
                            dup = true;
                            break;
                        }
                    }
                    if (!dup)
                    {
                        candPts.Add(cPt);
                        candPens.Add(pen);
                    }
                }
            }

            if (candPts.Count == 0) return;

            if (candPts.Count <= 4)
            {
                for (int i = 0; i < candPts.Count; i++)
                {
                    contacts.Add(new ContactPoint
                    {
                        A = a, B = b, Point = candPts[i], Normal = contactNormal,
                        Pen = candPens[i], Restitution = restitution, Friction = friction
                    });
                }
                return;
            }

            // Select up to 4 well-spread points across the contact patch
            int i0 = 0;
            for (int i = 1; i < candPts.Count; i++)
            {
                if (candPens[i] > candPens[i0]) i0 = i;
            }
            int i1 = -1;
            double maxDistSq = -1.0;
            for (int i = 0; i < candPts.Count; i++)
            {
                if (i == i0) continue;
                double ds = (candPts[i] - candPts[i0]).LengthSquared;
                if (ds > maxDistSq) { maxDistSq = ds; i1 = i; }
            }
            Vector3D sideDir = Vector3D.CrossProduct(refOutNormal, candPts[i1] - candPts[i0]);
            int i2 = -1;
            double maxSide = double.MinValue;
            int i3 = -1;
            double minSide = double.MaxValue;
            for (int i = 0; i < candPts.Count; i++)
            {
                if (i == i0 || i == i1) continue;
                double s = Vector3D.DotProduct(candPts[i] - candPts[i0], sideDir);
                if (s > maxSide) { maxSide = s; i2 = i; }
                if (s < minSide) { minSide = s; i3 = i; }
            }

            int[] sel = new int[] { i0, i1, i2, i3 };
            for (int k = 0; k < 4; k++)
            {
                int idx = sel[k];
                if (idx < 0) continue;
                bool dupIdx = false;
                for (int m = 0; m < k; m++)
                {
                    if (sel[m] == idx) { dupIdx = true; break; }
                }
                if (dupIdx) continue;
                contacts.Add(new ContactPoint
                {
                    A = a, B = b, Point = candPts[idx], Normal = contactNormal,
                    Pen = candPens[idx], Restitution = restitution, Friction = friction
                });
            }
        }

        private static List<Point3D> ClipPolygonAgainstPlane(List<Point3D> input, Point3D planePt, Vector3D planeOutNormal)
        {
            List<Point3D> output = new List<Point3D>(8);
            int count = input.Count;
            if (count == 0) return output;

            Point3D prev = input[count - 1];
            double prevDist = Vector3D.DotProduct(prev - planePt, planeOutNormal);
            bool prevIn = prevDist <= 1e-6;

            for (int i = 0; i < count; i++)
            {
                Point3D cur = input[i];
                double curDist = Vector3D.DotProduct(cur - planePt, planeOutNormal);
                bool curIn = curDist <= 1e-6;

                if (curIn)
                {
                    if (!prevIn)
                    {
                        double denom = prevDist - curDist;
                        double t = Math.Abs(denom) > 1e-9 ? (prevDist / denom) : 0.0;
                        output.Add(prev + (cur - prev) * Clamp(t, 0.0, 1.0));
                    }
                    output.Add(cur);
                }
                else if (prevIn)
                {
                    double denom = prevDist - curDist;
                    double t = Math.Abs(denom) > 1e-9 ? (prevDist / denom) : 0.0;
                    output.Add(prev + (cur - prev) * Clamp(t, 0.0, 1.0));
                }

                prev = cur;
                prevDist = curDist;
                prevIn = curIn;
            }
            return output;
        }

        private static double GetSkinRadius(PhysicsBody3D b)
        {
            if (b.Shape == ToyShape.Sphere) return b.Scale;
            if (b.Shape == ToyShape.Capsule) return 0.46 * b.Scale;
            return 0.10 * b.Scale;
        }

        private static void GetLocalAxes(PhysicsBody3D b, out Vector3D ux, out Vector3D uy, out Vector3D uz)
        {
            Quaternion q = b.Q;
            double lenSq = q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W;
            if (lenSq > 1e-12 && Math.Abs(lenSq - 1.0) > 1e-8)
            {
                double invLen = 1.0 / Math.Sqrt(lenSq);
                q = new Quaternion(q.X * invLen, q.Y * invLen, q.Z * invLen, q.W * invLen);
            }
            double xx = q.X * q.X, yy = q.Y * q.Y, zz = q.Z * q.Z;
            double xy = q.X * q.Y, xz = q.X * q.Z, yz = q.Y * q.Z;
            double wx = q.W * q.X, wy = q.W * q.Y, wz = q.W * q.Z;

            ux = new Vector3D(1.0 - 2.0 * (yy + zz), 2.0 * (xy + wz),       2.0 * (xz - wy));
            uy = new Vector3D(2.0 * (xy - wz),       1.0 - 2.0 * (xx + zz), 2.0 * (yz + wx));
            uz = new Vector3D(2.0 * (xz + wy),       2.0 * (yz - wx),       1.0 - 2.0 * (xx + yy));
        }

        private static Point3D ProjectPointOntoSegment(Point3D pt, Point3D a, Point3D b)
        {
            Vector3D ab = b - a;
            double lenSq = ab.LengthSquared;
            if (lenSq <= 1e-10) return a;
            double t = Clamp(Vector3D.DotProduct(pt - a, ab) / lenSq, 0.0, 1.0);
            return a + ab * t;
        }

        private static void ClosestPointOnObbExit(
            PhysicsBody3D box, Point3D pt, double hBox,
            out Point3D surfPt, out Vector3D outNormal, out double insideDepth)
        {
            Point3D c = new Point3D(box.X, box.Y, box.Z);
            Vector3D d = pt - c;
            double lx = Vector3D.DotProduct(d, box.Ux);
            double ly = Vector3D.DotProduct(d, box.Uy);
            double lz = Vector3D.DotProduct(d, box.Uz);
            double dx = hBox - Math.Abs(lx);
            double dy = hBox - Math.Abs(ly);
            double dz = hBox - Math.Abs(lz);
            if (dx <= dy && dx <= dz)
            {
                double sx = lx >= 0 ? 1.0 : -1.0;
                outNormal = box.Ux * sx;
                surfPt = c + box.Ux * (sx * hBox) + box.Uy * Clamp(ly, -hBox, hBox) + box.Uz * Clamp(lz, -hBox, hBox);
                insideDepth = dx;
            }
            else if (dy <= dz)
            {
                double sy = ly >= 0 ? 1.0 : -1.0;
                outNormal = box.Uy * sy;
                surfPt = c + box.Ux * Clamp(lx, -hBox, hBox) + box.Uy * (sy * hBox) + box.Uz * Clamp(lz, -hBox, hBox);
                insideDepth = dy;
            }
            else
            {
                double sz = lz >= 0 ? 1.0 : -1.0;
                outNormal = box.Uz * sz;
                surfPt = c + box.Ux * Clamp(lx, -hBox, hBox) + box.Uy * Clamp(ly, -hBox, hBox) + box.Uz * (sz * hBox);
                insideDepth = dz;
            }
        }

        private static Point3D ProjectPointOntoCore(PhysicsBody3D b, Point3D pt)
        {
            Point3D center = new Point3D(b.X, b.Y, b.Z);
            if (b.Shape == ToyShape.Sphere)
                return center;

            Vector3D ux, uy, uz;
            GetLocalAxes(b, out ux, out uy, out uz);
            Vector3D d = pt - center;

            if (b.Shape == ToyShape.Capsule)
            {
                double halfCyl = 0.56 * b.Scale;
                double proj = Clamp(Vector3D.DotProduct(d, uy), -halfCyl, halfCyl);
                return center + uy * proj;
            }
            else
            {
                double inner = 0.34 * b.Scale;
                double lx = Clamp(Vector3D.DotProduct(d, ux), -inner, inner);
                double ly = Clamp(Vector3D.DotProduct(d, uy), -inner, inner);
                double lz = Clamp(Vector3D.DotProduct(d, uz), -inner, inner);
                return center + ux * lx + uy * ly + uz * lz;
            }
        }

        private static void ClosestPointsOnSegments(Point3D p1, Point3D q1, Point3D p2, Point3D q2, out Point3D c1, out Point3D c2)
        {
            Vector3D d1 = q1 - p1;
            Vector3D d2 = q2 - p2;
            Vector3D r = p1 - p2;
            double a = d1.LengthSquared;
            double e = d2.LengthSquared;
            double f = Vector3D.DotProduct(d2, r);
            double s, t;

            if (a <= 1e-8 && e <= 1e-8)
            {
                c1 = p1; c2 = p2; return;
            }
            if (a <= 1e-8)
            {
                s = 0.0;
                t = Clamp(f / e, 0.0, 1.0);
            }
            else
            {
                double c = Vector3D.DotProduct(d1, r);
                if (e <= 1e-8)
                {
                    t = 0.0;
                    s = Clamp(-c / a, 0.0, 1.0);
                }
                else
                {
                    double b = Vector3D.DotProduct(d1, d2);
                    double denom = a * e - b * b;
                    s = denom != 0.0 ? Clamp((b * f - c * e) / denom, 0.0, 1.0) : 0.0;
                    t = (b * s + f) / e;
                    if (t < 0.0) { t = 0.0; s = Clamp(-c / a, 0.0, 1.0); }
                    else if (t > 1.0) { t = 1.0; s = Clamp((b - c) / a, 0.0, 1.0); }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }

        private static double ComputeExactRestHeight(PhysicsBody3D b)
        {
            GetLocalAxes(b, out b.Ux, out b.Uy, out b.Uz);
            return ComputeRestHeightFromAxes(b);
        }

        private static double ComputeRestHeightFromAxes(PhysicsBody3D b)
        {
            if (b.Shape == ToyShape.Sphere)
                return b.Scale;
            if (b.Shape == ToyShape.Capsule)
                return Math.Abs(b.Uy.Y) * 0.56 * b.Scale + 0.46 * b.Scale;
            return (Math.Abs(b.Ux.Y) + Math.Abs(b.Uy.Y) + Math.Abs(b.Uz.Y)) * 0.34 * b.Scale + 0.10 * b.Scale;
        }

        public static bool RunPhysicsSelfTest(out string report)
        {
            List<string> lines = new List<string>();
            bool allOk = true;
            const double frameDt = 1.0 / 60.0;
            const double subDt = frameDt * 0.25;
            const double halfX = 5.6;

            // Case A: Tilted Cube on Floor naturally tips and settles flat
            {
                List<PhysicsBody3D> list = new List<PhysicsBody3D>();
                List<ContactPoint> cts = new List<ContactPoint>();
                PhysicsBody3D cube = CreatePhysicsBodyData(ToyShape.Cube, 0.0, 1.2, 0.0, 0.70, 28.0, 15.0, 18.0);
                list.Add(cube);
                for (int f = 0; f < 210; f++)
                {
                    for (int s = 0; s < 4; s++)
                        StepPhysicsList(list, cts, null, halfX, subDt);
                }
                Vector3D ux, uy, uz;
                GetLocalAxes(cube, out ux, out uy, out uz);
                double maxFlat = Math.Max(Math.Abs(ux.Y), Math.Max(Math.Abs(uy.Y), Math.Abs(uz.Y)));
                double errY = Math.Abs(cube.Y - 0.44 * cube.Scale);
                bool ok = maxFlat > 0.99 && errY < 0.02;
                if (!ok) allOk = false;
                lines.Add(string.Format("CaseA(TiltedCubeFloor): flat={0:F4} errY={1:F4} ok={2}", maxFlat, errY, ok));
            }

            // Case B: Tilted Cube balancing on corner above another flat Cube tips and settles flat
            {
                List<PhysicsBody3D> list = new List<PhysicsBody3D>();
                List<ContactPoint> cts = new List<ContactPoint>();
                PhysicsBody3D cubeA = CreatePhysicsBodyData(ToyShape.Cube, 0.0, 0.44 * 0.72, 0.0, 0.72, 0.0, 18.0, 0.0);
                PhysicsBody3D cubeB = CreatePhysicsBodyData(ToyShape.Cube, 0.04, 1.55, 0.02, 0.68, 42.0, 12.0, 22.0);
                list.Add(cubeA);
                list.Add(cubeB);
                for (int f = 0; f < 240; f++)
                {
                    for (int s = 0; s < 4; s++)
                        StepPhysicsList(list, cts, null, halfX, subDt);
                }
                Vector3D ux, uy, uz;
                GetLocalAxes(cubeB, out ux, out uy, out uz);
                double maxFlat = Math.Max(Math.Abs(ux.Y), Math.Max(Math.Abs(uy.Y), Math.Abs(uz.Y)));
                bool ok = maxFlat > 0.985;
                if (!ok) allOk = false;
                lines.Add(string.Format("CaseB(CornerCubeOnCube): flat={0:F4} posB=({1:F2},{2:F2},{3:F2}) ok={4}", maxFlat, cubeB.X, cubeB.Y, cubeB.Z, ok));
            }

            // Case C: Flat Cube centered on top of Flat Cube remains stably stacked
            {
                List<PhysicsBody3D> list = new List<PhysicsBody3D>();
                List<ContactPoint> cts = new List<ContactPoint>();
                PhysicsBody3D cubeA = CreatePhysicsBodyData(ToyShape.Cube, 0.0, 0.44 * 0.72, 0.0, 0.72, 0.0, 0.0, 0.0);
                PhysicsBody3D cubeB = CreatePhysicsBodyData(ToyShape.Cube, 0.0, 0.88 * 0.72 + 0.44 * 0.66, 0.0, 0.66, 0.0, 25.0, 0.0);
                list.Add(cubeA);
                list.Add(cubeB);
                for (int f = 0; f < 120; f++)
                {
                    for (int s = 0; s < 4; s++)
                        StepPhysicsList(list, cts, null, halfX, subDt);
                }
                Vector3D ux, uy, uz;
                GetLocalAxes(cubeB, out ux, out uy, out uz);
                double maxFlat = Math.Max(Math.Abs(ux.Y), Math.Max(Math.Abs(uy.Y), Math.Abs(uz.Y)));
                double minStackY = 0.8 * (0.88 * cubeA.Scale + 0.44 * cubeB.Scale);
                bool ok = maxFlat > 0.995 && cubeB.Y > minStackY;
                if (!ok) allOk = false;
                lines.Add(string.Format("CaseC(FlatStack): flat={0:F4} yB={1:F4} ok={2}", maxFlat, cubeB.Y, ok));
            }

            // Case D: Capsule tilted 55 deg from vertical naturally tips flat onto its side
            {
                List<PhysicsBody3D> list = new List<PhysicsBody3D>();
                List<ContactPoint> cts = new List<ContactPoint>();
                PhysicsBody3D cap = CreatePhysicsBodyData(ToyShape.Capsule, 0.0, 1.3, 0.0, 0.64, 0.0, 20.0, 55.0);
                list.Add(cap);
                for (int f = 0; f < 210; f++)
                {
                    for (int s = 0; s < 4; s++)
                        StepPhysicsList(list, cts, null, halfX, subDt);
                }
                Vector3D ux, uy, uz;
                GetLocalAxes(cap, out ux, out uy, out uz);
                bool ok = Math.Abs(uy.Y) < 0.05;
                if (!ok) allOk = false;
                lines.Add(string.Format("CaseD(TiltedCapsule): |uy.Y|={0:F4} y={1:F4} ok={2}", Math.Abs(uy.Y), cap.Y, ok));
            }

            report = string.Join(" | ", lines.ToArray());
            return allOk;
        }

        private void SyncVisualTransforms()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                PhysicsBody3D b = _bodies[i];
                b.Translate.OffsetX = b.X;
                b.Translate.OffsetY = b.Y;
                b.Translate.OffsetZ = b.Z;
                b.RotQuat.Quaternion = b.Q;
            }
            if (_shadowBitmap != null)
                RenderShadowBuffer();
        }

        private void RenderShadowBuffer()
        {
            if (!_isActive || _shadowBitmap == null) return;

            if (_bodies.Count == 0)
            {
                Array.Clear(_shadowAlphaBuf, 0, _shadowAlphaBuf.Length);
                Array.Clear(_shadowPixelBuf, 0, _shadowPixelBuf.Length);
                _shadowBitmap.WritePixels(new Int32Rect(0, 0, ShadowBufW, ShadowBufH), _shadowPixelBuf, ShadowBufW * 4, 0);
                return;
            }

            double w = _viewport.ActualWidth > 10 ? _viewport.ActualWidth : (ActualWidth > 10 ? ActualWidth : 1600.0);
            double h = _viewport.ActualHeight > 10 ? _viewport.ActualHeight : (ActualHeight > 10 ? ActualHeight : 900.0);
            double aspect = w / h;

            Vector3D forward = _camera.LookDirection;
            forward.Normalize();
            Vector3D right = Vector3D.CrossProduct(forward, _camera.UpDirection);
            right.Normalize();
            Vector3D up = Vector3D.CrossProduct(right, forward);
            up.Normalize();

            double tanHalfX = Math.Tan(_camera.FieldOfView * Math.PI / 360.0);
            double tanHalfY = tanHalfX / aspect;
            Point3D camPos = _camera.Position;

            Array.Clear(_shadowAlphaBuf, 0, _shadowAlphaBuf.Length);

            double contactMax = _isDark ? 0.56 : 0.25;
            double dropMax = _isDark ? 0.34 : 0.14;

            double[] rawX = new double[8];
            double[] rawZ = new double[8];
            double[] hullX = new double[8];
            double[] hullZ = new double[8];
            double[] edgeNx = new double[8];
            double[] edgeNz = new double[8];

            for (int i = 0; i < _bodies.Count; i++)
            {
                PhysicsBody3D b = _bodies[i];
                double s = b.Scale;
                double hAbove = Math.Max(0.0, b.Y - b.RestHeight);
                double shiftX = -0.20 * b.Y;
                double shiftZ = -0.15 * b.Y;

                double contactFade = Clamp(1.0 - hAbove / 0.55, 0.0, 1.0);
                contactFade *= contactFade;
                double dropFade = Clamp(1.0 - hAbove / 4.2, 0.18, 1.0);
                double extraBlur = hAbove * 0.32;

                double p1x = 0, p1z = 0, p2x = 0, p2z = 0;
                int hullCount = 0;
                double maxExt;

                if (b.Shape == ToyShape.Sphere)
                {
                    maxExt = s * 1.45 + 0.25 + extraBlur;
                }
                else if (b.Shape == ToyShape.Capsule)
                {
                    Vector3D ux, uy, uz;
                    GetLocalAxes(b, out ux, out uy, out uz);
                    double hc = 0.56 * s;
                    p1x = b.X - uy.X * hc;
                    p1z = b.Z - uy.Z * hc;
                    p2x = b.X + uy.X * hc;
                    p2z = b.Z + uy.Z * hc;
                    maxExt = s * 1.35 + 0.25 + extraBlur;
                }
                else
                {
                    Vector3D ux, uy, uz;
                    GetLocalAxes(b, out ux, out uy, out uz);
                    double inner = 0.34 * s;
                    int idx8 = 0;
                    for (int ix = -1; ix <= 1; ix += 2)
                    {
                        for (int iy = -1; iy <= 1; iy += 2)
                        {
                            for (int iz = -1; iz <= 1; iz += 2)
                            {
                                rawX[idx8] = b.X + ix * inner * ux.X + iy * inner * uy.X + iz * inner * uz.X;
                                rawZ[idx8] = b.Z + ix * inner * ux.Z + iy * inner * uy.Z + iz * inner * uz.Z;
                                idx8++;
                            }
                        }
                    }
                    hullCount = BuildConvexHull2D(rawX, rawZ, 8, hullX, hullZ, edgeNx, edgeNz);
                    maxExt = s * 1.05 + 0.25 + extraBlur;
                }

                double minWx = Math.Min(b.X, b.X + shiftX) - maxExt;
                double maxWx = Math.Max(b.X, b.X + shiftX) + maxExt;
                double minWz = Math.Min(b.Z, b.Z + shiftZ) - maxExt;
                double maxWz = Math.Max(b.Z, b.Z + shiftZ) + maxExt;

                int minPx, maxPx, minPy, maxPy;
                ComputeFloorRectPixelBounds(
                    minWx, maxWx, minWz, maxWz,
                    camPos, forward, right, up, tanHalfX, tanHalfY,
                    out minPx, out maxPx, out minPy, out maxPy);

                double stepDirX = right.X * (2.0 * tanHalfX / ShadowBufW);
                double stepDirY = right.Y * (2.0 * tanHalfX / ShadowBufW);
                double stepDirZ = right.Z * (2.0 * tanHalfX / ShadowBufW);
                double startNdcX = ((minPx + 0.5) / ShadowBufW) * 2.0 - 1.0;

                for (int py = minPy; py <= maxPy; py++)
                {
                    double ndcY = 1.0 - ((py + 0.5) / ShadowBufH) * 2.0;
                    double dirX = forward.X + up.X * (ndcY * tanHalfY) + right.X * (startNdcX * tanHalfX);
                    double dirY = forward.Y + up.Y * (ndcY * tanHalfY) + right.Y * (startNdcX * tanHalfX);
                    double dirZ = forward.Z + up.Z * (ndcY * tanHalfY) + right.Z * (startNdcX * tanHalfX);
                    int rowOffset = py * ShadowBufW;

                    for (int px = minPx; px <= maxPx; px++)
                    {
                        if (dirY < -1e-4)
                        {
                            double t = (FloorY - camPos.Y) / dirY;
                            double wx = camPos.X + dirX * t;
                            double wz = camPos.Z + dirZ * t;
                            double wxDrop = wx - shiftX;
                            double wzDrop = wz - shiftZ;

                            double dContact;
                            double dDrop;
                            double fContact;
                            double fDrop;

                            if (b.Shape == ToyShape.Sphere)
                            {
                                double dxC = wx - b.X;
                                double dzC = wz - b.Z;
                                dContact = Math.Sqrt(dxC * dxC + dzC * dzC) - 0.35 * s;
                                fContact = SmoothFalloff(dContact, -0.18 * s, 0.52 * s);

                                double dxD = wxDrop - b.X;
                                double dzD = wzDrop - b.Z;
                                dDrop = Math.Sqrt(dxD * dxD + dzD * dzD) - 0.72 * s;
                                fDrop = SmoothFalloff(dDrop, -0.22 * s, 0.42 * s + 0.10 + extraBlur);
                            }
                            else if (b.Shape == ToyShape.Capsule)
                            {
                                dContact = Math.Sqrt(DistPointToSegmentSq2D(wx, wz, p1x, p1z, p2x, p2z)) - 0.28 * s;
                                fContact = SmoothFalloff(dContact, -0.16 * s, 0.32 * s);

                                dDrop = Math.Sqrt(DistPointToSegmentSq2D(wxDrop, wzDrop, p1x, p1z, p2x, p2z)) - 0.42 * s;
                                fDrop = SmoothFalloff(dDrop, -0.20 * s, 0.34 * s + 0.10 + extraBlur);
                            }
                            else
                            {
                                double polyC = hullCount >= 3
                                    ? SignedDistConvexPoly2D(wx, wz, hullX, hullZ, edgeNx, edgeNz, hullCount)
                                    : Math.Sqrt((wx - b.X) * (wx - b.X) + (wz - b.Z) * (wz - b.Z)) - 0.34 * s;
                                dContact = polyC - 0.10 * s;
                                fContact = SmoothFalloff(dContact, -0.12 * s, 0.16 * s);

                                double polyD = hullCount >= 3
                                    ? SignedDistConvexPoly2D(wxDrop, wzDrop, hullX, hullZ, edgeNx, edgeNz, hullCount)
                                    : Math.Sqrt((wxDrop - b.X) * (wxDrop - b.X) + (wzDrop - b.Z) * (wzDrop - b.Z)) - 0.34 * s;
                                dDrop = polyD - 0.10 * s;
                                fDrop = SmoothFalloff(dDrop, -0.18 * s, 0.32 * s + 0.10 + extraBlur);
                            }

                            double aContact = contactMax * contactFade * fContact;
                            double aDrop = dropMax * dropFade * fDrop;
                            double aTotal = aDrop + aContact * (1.0 - aDrop);
                            if (aTotal > 0.0)
                            {
                                byte ab = (byte)(Clamp(aTotal, 0.0, 1.0) * 255.0 + 0.5);
                                int pIdx = rowOffset + px;
                                if (ab > _shadowAlphaBuf[pIdx])
                                    _shadowAlphaBuf[pIdx] = ab;
                            }
                        }

                        dirX += stepDirX;
                        dirY += stepDirY;
                        dirZ += stepDirZ;
                    }
                }
            }

            byte tintR = _isDark ? (byte)4 : (byte)38;
            byte tintG = _isDark ? (byte)6 : (byte)32;
            byte tintB = _isDark ? (byte)12 : (byte)26;

            int totalPixels = ShadowBufW * ShadowBufH;
            for (int p = 0; p < totalPixels; p++)
            {
                byte a = _shadowAlphaBuf[p];
                int off = p * 4;
                if (a == 0)
                {
                    _shadowPixelBuf[off] = 0;
                    _shadowPixelBuf[off + 1] = 0;
                    _shadowPixelBuf[off + 2] = 0;
                    _shadowPixelBuf[off + 3] = 0;
                }
                else
                {
                    _shadowPixelBuf[off] = (byte)((tintB * a + 127) / 255);
                    _shadowPixelBuf[off + 1] = (byte)((tintG * a + 127) / 255);
                    _shadowPixelBuf[off + 2] = (byte)((tintR * a + 127) / 255);
                    _shadowPixelBuf[off + 3] = a;
                }
            }

            _shadowBitmap.WritePixels(new Int32Rect(0, 0, ShadowBufW, ShadowBufH), _shadowPixelBuf, ShadowBufW * 4, 0);
        }

        private static void ComputeFloorRectPixelBounds(
            double minWx, double maxWx, double minWz, double maxWz,
            Point3D camPos, Vector3D forward, Vector3D right, Vector3D up,
            double tanHalfX, double tanHalfY,
            out int minPx, out int maxPx, out int minPy, out int maxPy)
        {
            double fMinX = ShadowBufW;
            double fMaxX = -1.0;
            double fMinY = ShadowBufH;
            double fMaxY = -1.0;

            double[] cx = new double[] { minWx, maxWx, minWx, maxWx };
            double[] cz = new double[] { minWz, minWz, maxWz, maxWz };

            for (int k = 0; k < 4; k++)
            {
                Vector3D rel = new Point3D(cx[k], FloorY, cz[k]) - camPos;
                double depth = Vector3D.DotProduct(rel, forward);
                if (depth <= 0.3)
                {
                    minPx = 0; maxPx = ShadowBufW - 1;
                    minPy = 0; maxPy = ShadowBufH - 1;
                    return;
                }
                double ndcX = Vector3D.DotProduct(rel, right) / (depth * tanHalfX);
                double ndcY = Vector3D.DotProduct(rel, up) / (depth * tanHalfY);
                double fpx = (ndcX * 0.5 + 0.5) * ShadowBufW;
                double fpy = (0.5 - ndcY * 0.5) * ShadowBufH;
                if (fpx < fMinX) fMinX = fpx;
                if (fpx > fMaxX) fMaxX = fpx;
                if (fpy < fMinY) fMinY = fpy;
                if (fpy > fMaxY) fMaxY = fpy;
            }

            minPx = Math.Max(0, (int)Math.Floor(fMinX) - 2);
            maxPx = Math.Min(ShadowBufW - 1, (int)Math.Ceiling(fMaxX) + 2);
            minPy = Math.Max(0, (int)Math.Floor(fMinY) - 2);
            maxPy = Math.Min(ShadowBufH - 1, (int)Math.Ceiling(fMaxY) + 2);
        }

        private static double SmoothFalloff(double d, double innerEdge, double outerEdge)
        {
            if (d <= innerEdge) return 1.0;
            if (d >= outerEdge) return 0.0;
            double t = (outerEdge - d) / (outerEdge - innerEdge);
            return t * t * (3.0 - 2.0 * t);
        }

        private static double DistPointToSegmentSq2D(double px, double pz, double ax, double az, double bx, double bz)
        {
            double abx = bx - ax;
            double abz = bz - az;
            double lenSq = abx * abx + abz * abz;
            if (lenSq <= 1e-10)
            {
                double dx0 = px - ax;
                double dz0 = pz - az;
                return dx0 * dx0 + dz0 * dz0;
            }
            double t = ((px - ax) * abx + (pz - az) * abz) / lenSq;
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            double cx = ax + abx * t;
            double cz = az + abz * t;
            double dx = px - cx;
            double dz = pz - cz;
            return dx * dx + dz * dz;
        }

        private static int BuildConvexHull2D(
            double[] rawX, double[] rawZ, int rawCount,
            double[] hullX, double[] hullZ, double[] edgeNx, double[] edgeNz)
        {
            double[] sx = new double[rawCount];
            double[] sz = new double[rawCount];
            int n = 0;
            for (int i = 0; i < rawCount; i++)
            {
                bool dup = false;
                for (int j = 0; j < n; j++)
                {
                    double dx = rawX[i] - sx[j];
                    double dz = rawZ[i] - sz[j];
                    if (dx * dx + dz * dz < 1e-8)
                    {
                        dup = true;
                        break;
                    }
                }
                if (!dup)
                {
                    sx[n] = rawX[i];
                    sz[n] = rawZ[i];
                    n++;
                }
            }
            if (n < 3) return 0;

            for (int i = 0; i < n - 1; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (sx[j] < sx[i] - 1e-9 || (Math.Abs(sx[j] - sx[i]) <= 1e-9 && sz[j] < sz[i]))
                    {
                        double tx = sx[i]; sx[i] = sx[j]; sx[j] = tx;
                        double tz = sz[i]; sz[i] = sz[j]; sz[j] = tz;
                    }
                }
            }

            double[] tmpX = new double[n * 2];
            double[] tmpZ = new double[n * 2];
            int k = 0;

            for (int i = 0; i < n; i++)
            {
                while (k >= 2 && Cross2D(tmpX[k - 2], tmpZ[k - 2], tmpX[k - 1], tmpZ[k - 1], sx[i], sz[i]) <= 1e-9)
                    k--;
                tmpX[k] = sx[i];
                tmpZ[k] = sz[i];
                k++;
            }

            int t = k + 1;
            for (int i = n - 2; i >= 0; i--)
            {
                while (k >= t && Cross2D(tmpX[k - 2], tmpZ[k - 2], tmpX[k - 1], tmpZ[k - 1], sx[i], sz[i]) <= 1e-9)
                    k--;
                tmpX[k] = sx[i];
                tmpZ[k] = sz[i];
                k++;
            }

            int m = Math.Min(k - 1, 8);
            if (m < 3) return 0;

            for (int i = 0; i < m; i++)
            {
                hullX[i] = tmpX[i];
                hullZ[i] = tmpZ[i];
            }

            for (int i = 0; i < m; i++)
            {
                int next = (i + 1) % m;
                double ex = hullX[next] - hullX[i];
                double ez = hullZ[next] - hullZ[i];
                double len = Math.Sqrt(ex * ex + ez * ez);
                if (len > 1e-8)
                {
                    edgeNx[i] = ez / len;
                    edgeNz[i] = -ex / len;
                }
                else
                {
                    edgeNx[i] = 0.0;
                    edgeNz[i] = 0.0;
                }
            }
            return m;
        }

        private static double Cross2D(double ox, double oz, double ax, double az, double bx, double bz)
        {
            return (ax - ox) * (bz - oz) - (az - oz) * (bx - ox);
        }

        private static double SignedDistConvexPoly2D(
            double px, double pz,
            double[] hullX, double[] hullZ, double[] edgeNx, double[] edgeNz, int count)
        {
            bool inside = true;
            double minDistSq = double.MaxValue;
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                double dx = px - hullX[i];
                double dz = pz - hullZ[i];
                if (dx * edgeNx[i] + dz * edgeNz[i] > 0.0)
                    inside = false;

                double dSq = DistPointToSegmentSq2D(px, pz, hullX[i], hullZ[i], hullX[next], hullZ[next]);
                if (dSq < minDistSq)
                    minDistSq = dSq;
            }
            double dist = Math.Sqrt(minDistSq);
            return inside ? -dist : dist;
        }

        private static MeshGeometry3D BuildSphereMesh(double radius, int slices, int stacks)
        {
            MeshGeometry3D mesh = new MeshGeometry3D();
            for (int lat = 0; lat <= stacks; lat++)
            {
                double phi = lat * Math.PI / stacks;
                double sinP = Math.Sin(phi);
                double cosP = Math.Cos(phi);
                for (int lon = 0; lon <= slices; lon++)
                {
                    double theta = lon * 2.0 * Math.PI / slices;
                    double nx = sinP * Math.Cos(theta);
                    double ny = cosP;
                    double nz = sinP * Math.Sin(theta);
                    mesh.Positions.Add(new Point3D(nx * radius, ny * radius, nz * radius));
                    mesh.Normals.Add(new Vector3D(nx, ny, nz));
                }
            }
            int stride = slices + 1;
            for (int lat = 0; lat < stacks; lat++)
            {
                for (int lon = 0; lon < slices; lon++)
                {
                    int i00 = lat * stride + lon;
                    int i10 = lat * stride + lon + 1;
                    int i01 = (lat + 1) * stride + lon;
                    int i11 = (lat + 1) * stride + lon + 1;
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i10);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i01);
                }
            }
            mesh.Freeze();
            return mesh;
        }

        private static MeshGeometry3D BuildCapsuleMesh(double radius, double halfCyl, int slices, int stacks)
        {
            MeshGeometry3D mesh = new MeshGeometry3D();
            int halfStacks = stacks / 2;

            for (int lat = 0; lat <= stacks + 1; lat++)
            {
                bool isTop = lat <= halfStacks;
                double phi = isTop
                    ? (lat * (Math.PI * 0.5) / halfStacks)
                    : (((lat - 1) * (Math.PI * 0.5) / halfStacks));
                double yShift = isTop ? halfCyl : -halfCyl;
                double sinP = Math.Sin(phi);
                double cosP = Math.Cos(phi);

                for (int lon = 0; lon <= slices; lon++)
                {
                    double theta = lon * 2.0 * Math.PI / slices;
                    double nx = sinP * Math.Cos(theta);
                    double ny = cosP;
                    double nz = sinP * Math.Sin(theta);
                    mesh.Positions.Add(new Point3D(nx * radius, ny * radius + yShift, nz * radius));
                    mesh.Normals.Add(new Vector3D(nx, ny, nz));
                }
            }

            int stride = slices + 1;
            for (int lat = 0; lat < stacks + 1; lat++)
            {
                for (int lon = 0; lon < slices; lon++)
                {
                    int i00 = lat * stride + lon;
                    int i10 = lat * stride + lon + 1;
                    int i01 = (lat + 1) * stride + lon;
                    int i11 = (lat + 1) * stride + lon + 1;
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i10);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00);
                    mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i01);
                }
            }
            mesh.Freeze();
            return mesh;
        }

        private static MeshGeometry3D BuildRoundedCubeMesh(double halfSize, double bevel, int div)
        {
            MeshGeometry3D mesh = new MeshGeometry3D();
            double inner = Math.Max(0.01, halfSize - bevel);

            Vector3D[] normals = new Vector3D[]
            {
                new Vector3D(0, 0, 1), new Vector3D(0, 0, -1),
                new Vector3D(1, 0, 0), new Vector3D(-1, 0, 0),
                new Vector3D(0, 1, 0), new Vector3D(0, -1, 0)
            };
            Vector3D[] uAxes = new Vector3D[]
            {
                new Vector3D(1, 0, 0), new Vector3D(-1, 0, 0),
                new Vector3D(0, 0, -1), new Vector3D(0, 0, 1),
                new Vector3D(1, 0, 0), new Vector3D(1, 0, 0)
            };
            Vector3D[] vAxes = new Vector3D[]
            {
                new Vector3D(0, 1, 0), new Vector3D(0, 1, 0),
                new Vector3D(0, 1, 0), new Vector3D(0, 1, 0),
                new Vector3D(0, 0, -1), new Vector3D(0, 0, 1)
            };

            for (int f = 0; f < 6; f++)
            {
                int baseIdx = mesh.Positions.Count;
                Vector3D n = normals[f];
                Vector3D u = uAxes[f];
                Vector3D v = vAxes[f];

                for (int j = 0; j <= div; j++)
                {
                    double tv = ((double)j / div) * 2.0 - 1.0;
                    for (int i = 0; i <= div; i++)
                    {
                        double tu = ((double)i / div) * 2.0 - 1.0;
                        Vector3D p = n * halfSize + u * (tu * halfSize) + v * (tv * halfSize);

                        double cx = Clamp(p.X, -inner, inner);
                        double cy = Clamp(p.Y, -inner, inner);
                        double cz = Clamp(p.Z, -inner, inner);
                        Vector3D dir = new Vector3D(p.X - cx, p.Y - cy, p.Z - cz);
                        if (dir.LengthSquared > 1e-8)
                            dir.Normalize();
                        else
                            dir = n;

                        Point3D finalPos = new Point3D(cx + dir.X * bevel, cy + dir.Y * bevel, cz + dir.Z * bevel);
                        mesh.Positions.Add(finalPos);
                        mesh.Normals.Add(dir);
                    }
                }

                int stride = div + 1;
                for (int j = 0; j < div; j++)
                {
                    for (int i = 0; i < div; i++)
                    {
                        int i00 = baseIdx + j * stride + i;
                        int i10 = baseIdx + j * stride + i + 1;
                        int i01 = baseIdx + (j + 1) * stride + i;
                        int i11 = baseIdx + (j + 1) * stride + i + 1;
                        mesh.TriangleIndices.Add(i00);
                        mesh.TriangleIndices.Add(i10);
                        mesh.TriangleIndices.Add(i11);
                        mesh.TriangleIndices.Add(i00);
                        mesh.TriangleIndices.Add(i11);
                        mesh.TriangleIndices.Add(i01);
                    }
                }
            }
            mesh.Freeze();
            return mesh;
        }

        private static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
