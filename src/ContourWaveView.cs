using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace DeskMemoWallpaper
{
    public class ContourWaveView : FrameworkElement
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private struct Ripple
        {
            public double X;
            public double Y;
            public double Radius;
            public double MaxRadius;
            public double Strength;
        }

        private const int ColCount = 46;
        private const int LineCount = 18;

        private readonly double[] _disp = new double[ColCount];
        private readonly double[] _vel = new double[ColCount];
        private readonly double[] _nextVel = new double[ColCount];
        private readonly double[] _smoothDisp = new double[ColCount];
        private readonly Point[] _pts = new Point[ColCount];
        private readonly List<Ripple> _ripples = new List<Ripple>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private double _lastFrameTime;
        private double _phase;
        private double _minFrameInterval = 1.0 / 45.0;
        private Point _lastCursorLocal = new Point(-9999, -9999);
        private bool _hasCursor;
        private bool _isDark = true;
        private bool _isActive = true;
        private bool _isLoaded = false;
        private bool _isRenderHooked = false;

        private Pen[] _linePens;
        private Pen _ripplePen;

        public ContourWaveView()
        {
            IsHitTestVisible = true;
            BuildPens();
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
        }

        private void UpdateRenderSubscription()
        {
            bool want = _isLoaded && _isActive;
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

        public void SetTheme(bool isDark)
        {
            if (_isDark == isDark && _linePens != null) return;
            _isDark = isDark;
            BuildPens();
        }

        public void SetActive(bool active, bool isTransparentOverlay)
        {
            _isActive = active;
            // Transparent layered windows use CPU UpdateLayeredWindow; cap FPS gently there
            _minFrameInterval = isTransparentOverlay ? (1.0 / 24.0) : (1.0 / 48.0);
            Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            UpdateRenderSubscription();
        }

        public void TriggerRipple(Point localPoint, double strength)
        {
            if (!_isActive) return;
            double maxR = Math.Max(ActualWidth, ActualHeight) * 0.55;
            if (maxR < 300) maxR = 600;
            if (_ripples.Count > 5) _ripples.RemoveAt(0);

            _ripples.Add(new Ripple
            {
                X = localPoint.X,
                Y = localPoint.Y,
                Radius = 6,
                MaxRadius = maxR,
                Strength = Math.Min(1.5, Math.Max(0.3, strength))
            });

            if (ActualWidth > 10)
            {
                int centerCol = (int)Math.Round((localPoint.X / ActualWidth) * (ColCount - 1));
                for (int c = Math.Max(0, centerCol - 4); c <= Math.Min(ColCount - 1, centerCol + 4); c++)
                {
                    double dist = Math.Abs(c - centerCol) / 4.0;
                    double falloff = 0.5 * (1.0 + Math.Cos(dist * Math.PI));
                    _vel[c] = Clamp(_vel[c] + strength * 55.0 * falloff, -160.0, 160.0);
                }
            }
        }

        public void TriggerAmbientPulse()
        {
            if (!_isActive || ActualWidth <= 10 || ActualHeight <= 10) return;
            TriggerRipple(new Point(ActualWidth * 0.5, ActualHeight * 0.52), 0.9);
        }

        private void BuildPens()
        {
            Color baseColor = _isDark ? Color.FromRgb(234, 231, 224) : Color.FromRgb(42, 44, 52);
            _linePens = new Pen[LineCount];

            for (int i = 0; i < LineCount; i++)
            {
                double t = (double)i / (LineCount - 1);
                double centerWeight = 1.0 - Math.Abs(t - 0.5) * 2.0;
                byte alpha = (byte)(_isDark
                    ? (32 + centerWeight * 125)
                    : (26 + centerWeight * 105));
                double thickness = 0.8 + centerWeight * 0.9;

                SolidColorBrush b = new SolidColorBrush(Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B));
                b.Freeze();
                Pen p = new Pen(b, thickness);
                p.Freeze();
                _linePens[i] = p;
            }

            SolidColorBrush rb = new SolidColorBrush(Color.FromArgb(_isDark ? (byte)70 : (byte)52, baseColor.R, baseColor.G, baseColor.B));
            rb.Freeze();
            _ripplePen = new Pen(rb, 1.1);
            _ripplePen.Freeze();
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (!_isActive || ActualWidth < 20 || ActualHeight < 20) return;

            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameTime;
            if (dt < _minFrameInterval) return;
            _lastFrameTime = now;
            if (dt > 0.04) dt = 0.04;

            _phase += dt * 0.78;
            SampleCursorInteraction(dt);
            StepWavePhysics(dt * 0.5);
            StepWavePhysics(dt * 0.5);
            StepRipples(dt);
            InvalidateVisual();
        }

        private void SampleCursorInteraction(double dt)
        {
            POINT pt;
            if (!GetCursorPos(out pt)) return;

            Point local;
            try
            {
                local = PointFromScreen(new Point(pt.X, pt.Y));
            }
            catch
            {
                return;
            }

            bool inside = local.X >= 0 && local.X <= ActualWidth && local.Y >= 0 && local.Y <= ActualHeight;
            if (!inside)
            {
                _hasCursor = false;
                return;
            }

            if (_hasCursor)
            {
                double dx = local.X - _lastCursorLocal.X;
                double dy = local.Y - _lastCursorLocal.Y;
                double speed = Math.Sqrt(dx * dx + dy * dy);
                if (speed > 1.0)
                {
                    double bandCenter = ActualHeight * 0.52;
                    double vertDist = Math.Abs(local.Y - bandCenter);
                    double vertInfluence = Math.Exp(-(vertDist * vertDist) / (ActualHeight * ActualHeight * 0.16));

                    int col = (int)Math.Round((local.X / ActualWidth) * (ColCount - 1));
                    double impulse = Clamp(dy * 0.9, -24.0, 24.0) + Clamp(dx * 0.18, -8.0, 8.0) * Math.Sin(_phase * 1.8);
                    impulse *= (0.3 + 0.7 * vertInfluence);

                    for (int c = Math.Max(0, col - 4); c <= Math.Min(ColCount - 1, col + 4); c++)
                    {
                        double d = Math.Abs(c - col) / 4.0;
                        double w = 0.5 * (1.0 + Math.Cos(d * Math.PI));
                        _vel[c] = Clamp(_vel[c] + impulse * w * 6.5 * dt * 60.0, -160.0, 160.0);
                    }
                }
            }

            _lastCursorLocal = local;
            _hasCursor = true;
        }

        private void StepWavePhysics(double subDt)
        {
            // Strictly Courant-safe damped wave equation (spread * subDt^2 << 0.1)
            double tension = 16.0;
            double spread = 24.0;
            double damping = Math.Pow(0.24, subDt);

            for (int i = 0; i < ColCount; i++)
            {
                double left = i > 0 ? _disp[i - 1] : 0;
                double right = i < ColCount - 1 ? _disp[i + 1] : 0;
                double laplacian = left + right - 2.0 * _disp[i];
                double accel = -tension * _disp[i] + spread * laplacian;
                _nextVel[i] = Clamp((_vel[i] + accel * subDt) * damping, -160.0, 160.0);
            }

            for (int i = 0; i < ColCount; i++)
            {
                _vel[i] = _nextVel[i];
                _disp[i] = Clamp(_disp[i] + _vel[i] * subDt, -58.0, 58.0);
            }

            // Spatial low-pass smoothing eliminates any Nyquist zig-zagging
            for (int i = 0; i < ColCount; i++)
            {
                double left = i > 0 ? _disp[i - 1] : _disp[0];
                double right = i < ColCount - 1 ? _disp[i + 1] : _disp[ColCount - 1];
                _smoothDisp[i] = 0.84 * _disp[i] + 0.08 * (left + right);
            }
            for (int i = 0; i < ColCount; i++)
            {
                _disp[i] = _smoothDisp[i];
            }
        }

        private void StepRipples(double dt)
        {
            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                Ripple r = _ripples[i];
                r.Radius += 300.0 * dt;
                if (r.Radius >= r.MaxRadius)
                    _ripples.RemoveAt(i);
                else
                    _ripples[i] = r;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!_isActive || _linePens == null) return;

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 10 || h <= 10) return;

            double centerY = h * 0.52;
            double colStep = w / (ColCount - 1);

            for (int lineIdx = 0; lineIdx < LineCount; lineIdx++)
            {
                double t = (double)lineIdx / (LineCount - 1);
                double lineOffsetNorm = t - 0.5;
                double stringWeight = Math.Max(0.28, 1.0 - Math.Abs(lineOffsetNorm) * 1.05);

                for (int c = 0; c < ColCount; c++)
                {
                    double x = c * colStep;
                    double nx = (double)c / (ColCount - 1);

                    double ribbonSpread = h * (0.13 + 0.13 * Math.Cos(nx * Math.PI * 1.4 - 0.4 + _phase * 0.35));
                    double harmonic1 = Math.Sin(nx * 5.0 + _phase + t * 2.0) * (h * 0.052);
                    double harmonic2 = Math.Cos(nx * 2.6 - _phase * 0.65 + t * 1.35) * (h * 0.038);

                    double baseY = centerY + lineOffsetNorm * ribbonSpread;

                    double cursorWarp = 0;
                    if (_hasCursor)
                    {
                        double dx = x - _lastCursorLocal.X;
                        double dyBase = baseY - _lastCursorLocal.Y;
                        double distSq = dx * dx + dyBase * dyBase;
                        double radiusSq = 230.0 * 230.0;
                        if (distSq < radiusSq)
                        {
                            double falloff = 1.0 - (distSq / radiusSq);
                            cursorWarp = Math.Sign(dyBase == 0 ? 1 : dyBase) * falloff * falloff * 22.0;
                        }
                    }

                    double rippleWarp = 0;
                    for (int r = 0; r < _ripples.Count; r++)
                    {
                        Ripple rp = _ripples[r];
                        double dx = x - rp.X;
                        double dy = baseY - rp.Y;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        double ringDist = Math.Abs(dist - rp.Radius);
                        if (ringDist < 75)
                        {
                            double fade = 1.0 - (rp.Radius / rp.MaxRadius);
                            double ringProfile = Math.Cos((ringDist / 75.0) * Math.PI * 0.5);
                            rippleWarp += Math.Sin((dist - rp.Radius) * 0.075) * ringProfile * fade * 20.0 * rp.Strength;
                        }
                    }

                    double y = baseY
                        + harmonic1
                        + harmonic2
                        + _disp[c] * stringWeight
                        + cursorWarp
                        + rippleWarp;

                    _pts[c] = new Point(x, y);
                }

                // Smooth quadratic Bezier curve through midpoints
                StreamGeometry geo = new StreamGeometry();
                using (StreamGeometryContext ctx = geo.Open())
                {
                    ctx.BeginFigure(_pts[0], false, false);
                    for (int c = 1; c < ColCount - 1; c++)
                    {
                        Point mid = new Point(
                            (_pts[c].X + _pts[c + 1].X) * 0.5,
                            (_pts[c].Y + _pts[c + 1].Y) * 0.5);
                        ctx.QuadraticBezierTo(_pts[c], mid, true, true);
                    }
                    ctx.LineTo(_pts[ColCount - 1], true, true);
                }
                geo.Freeze();
                dc.DrawGeometry(null, _linePens[lineIdx], geo);
            }

            for (int r = 0; r < _ripples.Count; r++)
            {
                Ripple rp = _ripples[r];
                double fade = 1.0 - (rp.Radius / rp.MaxRadius);
                if (fade <= 0.02) continue;
                dc.PushOpacity(fade * 0.7);
                dc.DrawEllipse(null, _ripplePen, new Point(rp.X, rp.Y), rp.Radius, rp.Radius);
                dc.Pop();
            }
        }

        private static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
