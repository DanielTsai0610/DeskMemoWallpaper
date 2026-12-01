using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DeskMemoWallpaper
{
    public class MainWindow : Window
    {
        private readonly AppData _data;
        private readonly bool _previewMode;
        private ThemePalette _palette;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _tempPinnedTop = false;
        private bool _internalZOrderChange = false;
        private DateTime _lastKnownToday = DateTime.Today;
        private const int HotkeyLockId = 9001;
        private const int HotkeyShowId = 9002;
        private const int HotkeyAppBaseId = 9100;
        private readonly Dictionary<int, AppShortcutItem> _registeredAppHotkeys = new Dictionary<int, AppShortcutItem>();
        private Window _unlockPillWin;
        private IntPtr _unlockHwnd = IntPtr.Zero;
        private Border _unlockPillBorder;
        private TextBlock _unlockPillText;

        // Root layout
        private Grid _rootGrid;
        private ContourWaveView _contourWaveView;
        private MinimalPhysicsView _physicsView;
        private Border _leftScrim;
        private Border _rightScrim;
        private ColumnDefinition _leftCol;
        private ColumnDefinition _rightCol;
        private LeftTodoNotesPanel _leftPanel;
        private RightCalendarPanel _rightPanel;
        private AppBarPanel _appBar;

        // Top mini toolbar
        private Border _topPill;
        private TextBlock _clockText;
        private Button _themeBtn;
        private Button _pinBtn;
        private Button _lockBtn;
        private Button _settingsBtn;
        private Button _hideBtn;

        // Settings modal overlay
        private Grid _settingsOverlay;
        private Border _settingsCard;

        // Timers
        private DispatcherTimer _desktopGuardTimer;
        private DispatcherTimer _clockTimer;
        private DispatcherTimer _syncDebounceTimer;
        private DispatcherTimer _syncPollTimer;
        private DispatcherTimer _sliderApplyTimer;
        private DispatcherTimer _trimTimer;
        private int _idleTrimTicks = 0;
        private TextBlock _syncStatusTextRef;

        public event Action RequestHideToTray;
        public event Action<bool> LockStateChanged;
        public event Action RequestRecreateWindow;

        public static bool NeedsLayeredTransparency(string wallpaperMode)
        {
            return string.Equals(wallpaperMode, "Transparent", StringComparison.OrdinalIgnoreCase)
                || string.Equals(wallpaperMode, "ContourOverlay", StringComparison.OrdinalIgnoreCase)
                || string.Equals(wallpaperMode, "PhysicsOverlay", StringComparison.OrdinalIgnoreCase);
        }

        public MainWindow(AppData data) : this(data, false)
        {
        }

        public MainWindow(AppData data, bool previewMode)
        {
            _data = data;
            _previewMode = previewMode;

            bool needsTransparency = NeedsLayeredTransparency(_data.Settings.WallpaperMode);
            Title = "DeskMemoWallpaper";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = needsTransparency;
            Background = needsTransparency
                ? Brushes.Transparent
                : (_data.Settings.DarkMode ? ThemeManager.Freeze(Color.FromRgb(18, 20, 24)) : ThemeManager.Freeze(Color.FromRgb(236, 232, 223)));
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            if (!_previewMode)
                SnapToWorkArea();

            _palette = ThemeManager.BuildPalette(_data.Settings.DarkMode, _data.Settings.CardOpacity, _data.Settings.UiStyle);

            BuildLayout();
            ApplyWallpaperAndTheme();

            SourceInitialized += OnSourceInitialized;
            StateChanged += OnWindowStateChanged;
            IsVisibleChanged += delegate { SyncUnlockPillVisibility(); };
            if (!_previewMode)
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            if (!_previewMode)
            {
                _desktopGuardTimer = new DispatcherTimer();
                _desktopGuardTimer.Interval = TimeSpan.FromMilliseconds(500);
                _desktopGuardTimer.Tick += OnDesktopGuardTick;
                _desktopGuardTimer.Start();
            }

            _clockTimer = new DispatcherTimer();
            _clockTimer.Interval = TimeSpan.FromSeconds(15);
            _clockTimer.Tick += OnClockTick;
            if (!_previewMode)
                _clockTimer.Start();
            UpdateClockText();

            _syncDebounceTimer = new DispatcherTimer();
            _syncDebounceTimer.Interval = TimeSpan.FromSeconds(1.8);
            _syncDebounceTimer.Tick += delegate
            {
                _syncDebounceTimer.Stop();
                TriggerCloudSyncNow();
            };

            _sliderApplyTimer = new DispatcherTimer();
            _sliderApplyTimer.Interval = TimeSpan.FromMilliseconds(50);
            _sliderApplyTimer.Tick += delegate
            {
                _sliderApplyTimer.Stop();
                ApplyWallpaperAndTheme();
                SaveData();
            };

            _trimTimer = new DispatcherTimer();
            _trimTimer.Tick += delegate
            {
                _trimTimer.Stop();
                if (_physicsView != null && !_physicsView.IsSleeping)
                {
                    ScheduleMemoryTrim(3000);
                    return;
                }
                if (_contourWaveView != null && _contourWaveView.Visibility == Visibility.Visible)
                    return;
                Win32DesktopHelper.TrimWorkingSet();
            };

            if (!_previewMode)
            {
                _syncPollTimer = new DispatcherTimer();
                _syncPollTimer.Interval = TimeSpan.FromSeconds(45);
                _syncPollTimer.Tick += delegate
                {
                    if (_data.Settings.SyncEnabled)
                        TriggerCloudSyncNow();
                };
                _syncPollTimer.Start();
            }
        }

        private void ScheduleMemoryTrim(int delayMs)
        {
            if (_previewMode || _trimTimer == null) return;
            _trimTimer.Stop();
            _trimTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(200, delayMs));
            _trimTimer.Start();
        }

        public void RefreshPreviewVisuals()
        {
            if (_physicsView != null)
                _physicsView.ForceRefreshShadows();
        }

        public Forms.Screen GetTargetScreen()
        {
            Forms.Screen[] screens = Forms.Screen.AllScreens;
            if (screens == null || screens.Length == 0)
                return Forms.Screen.PrimaryScreen;

            if (!string.IsNullOrEmpty(_data.Settings.MonitorDeviceName))
            {
                for (int i = 0; i < screens.Length; i++)
                {
                    if (string.Equals(screens[i].DeviceName, _data.Settings.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
                        return screens[i];
                }
            }
            return Forms.Screen.PrimaryScreen;
        }

        public void SelectMonitor(string deviceName)
        {
            _data.Settings.MonitorDeviceName = deviceName ?? "";
            SaveData();
            SnapToWorkArea();
        }

        public void SnapToWorkArea()
        {
            if (_previewMode) return;
            ApplyTargetMonitorBounds();
            if (_hwnd != IntPtr.Zero)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ApplyTargetMonitorBounds));
            }
        }

        private void ApplyTargetMonitorBounds()
        {
            Forms.Screen target = GetTargetScreen();
            System.Drawing.Rectangle wa = target.WorkingArea;

            if (_hwnd != IntPtr.Zero)
            {
                Win32DesktopHelper.SetWindowPos(
                    _hwnd,
                    IntPtr.Zero,
                    wa.Left,
                    wa.Top,
                    wa.Width,
                    wa.Height,
                    Win32DesktopHelper.SWP_NOZORDER | Win32DesktopHelper.SWP_NOACTIVATE);
            }
            else
            {
                Rect primaryWa = SystemParameters.WorkArea;
                Left = primaryWa.Left;
                Top = primaryWa.Top;
                Width = primaryWa.Width;
                Height = primaryWa.Height;
            }
            SyncDpiScaling(target);
            PositionUnlockPill();
        }

        private void SyncDpiScaling(Forms.Screen target)
        {
            if (_previewMode || _rootGrid == null || target == null) return;
            double targetScale = Win32DesktopHelper.GetMonitorDpiScale(target.Bounds);
            double wpfScale = 1.0;
            HwndSource src = PresentationSource.FromVisual(this) as HwndSource;
            if (src != null && src.CompositionTarget != null)
            {
                wpfScale = src.CompositionTarget.TransformToDevice.M11;
            }
            double extraScale = (wpfScale > 0.1) ? (targetScale / wpfScale) : 1.0;
            if (Math.Abs(extraScale - 1.0) > 0.04)
            {
                ScaleTransform cur = _rootGrid.LayoutTransform as ScaleTransform;
                if (cur == null || Math.Abs(cur.ScaleX - extraScale) > 0.01 || Math.Abs(cur.ScaleY - extraScale) > 0.01)
                {
                    _rootGrid.LayoutTransform = new ScaleTransform(extraScale, extraScale);
                }
            }
            else if (_rootGrid.LayoutTransform != Transform.Identity)
            {
                _rootGrid.LayoutTransform = Transform.Identity;
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(SnapToWorkArea));
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            if (_previewMode) return;
            HwndSource source = PresentationSource.FromVisual(this) as HwndSource;
            if (source == null) return;
            _hwnd = source.Handle;

            SnapToWorkArea();
            Win32DesktopHelper.ConfigureDesktopToolWindow(_hwnd);
            Win32DesktopHelper.SetClickThrough(_hwnd, _data.Settings.ClickThroughLocked);
            Win32DesktopHelper.RegisterHotKey(_hwnd, HotkeyLockId, Win32DesktopHelper.MOD_CONTROL | Win32DesktopHelper.MOD_ALT, Win32DesktopHelper.VK_L);
            Win32DesktopHelper.RegisterHotKey(_hwnd, HotkeyShowId, Win32DesktopHelper.MOD_CONTROL | Win32DesktopHelper.MOD_ALT, Win32DesktopHelper.VK_D);
            RefreshAppBarHotkeys();
            if (_data.Settings.AlwaysStayOnDesktop && !_tempPinnedTop)
            {
                PlaceOnDesktopLayerSafe();
            }
            source.AddHook(WndProc);
            SyncUnlockPillVisibility();

            if (_data.Settings.SyncEnabled)
            {
                Dispatcher.BeginInvoke(new Action(TriggerCloudSyncNow), DispatcherPriority.Background);
            }
            ScheduleMemoryTrim(4500);
        }

        private void UnregisterAppBarHotkeys()
        {
            if (_hwnd == IntPtr.Zero) return;
            foreach (int id in _registeredAppHotkeys.Keys)
            {
                Win32DesktopHelper.UnregisterHotKey(_hwnd, id);
            }
            _registeredAppHotkeys.Clear();
        }

        public void RefreshAppBarHotkeys()
        {
            if (_previewMode || _hwnd == IntPtr.Zero) return;
            UnregisterAppBarHotkeys();
            if (_data.AppShortcuts == null) return;

            for (int i = 0; i < _data.AppShortcuts.Count; i++)
            {
                AppShortcutItem item = _data.AppShortcuts[i];
                uint mods;
                uint vk;
                if (Win32DesktopHelper.TryParseHotkey(item.Hotkey, out mods, out vk))
                {
                    if (mods == (Win32DesktopHelper.MOD_CONTROL | Win32DesktopHelper.MOD_ALT)
                        && (vk == Win32DesktopHelper.VK_L || vk == Win32DesktopHelper.VK_D))
                        continue;
                    int id = HotkeyAppBaseId + i;
                    if (Win32DesktopHelper.RegisterHotKey(_hwnd, id, mods, vk))
                        _registeredAppHotkeys[id] = item;
                }
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Win32DesktopHelper.WM_DPICHANGED)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ApplyTargetMonitorBounds));
                return IntPtr.Zero;
            }
            if (msg == Win32DesktopHelper.WM_HOTKEY)
            {
                int hkId = wParam.ToInt32();
                if (hkId == HotkeyLockId)
                {
                    ToggleClickThroughLock();
                    handled = true;
                    return IntPtr.Zero;
                }
                if (hkId == HotkeyShowId)
                {
                    RestoreToDesktop(false);
                    handled = true;
                    return IntPtr.Zero;
                }
                AppShortcutItem scItem;
                if (_registeredAppHotkeys.TryGetValue(hkId, out scItem))
                {
                    AppBarPanel.LaunchShortcut(scItem);
                    handled = true;
                    return IntPtr.Zero;
                }
            }
            if (msg == Win32DesktopHelper.WM_WINDOWPOSCHANGING)
            {
                if (!_internalZOrderChange
                    && _data.Settings.AlwaysStayOnDesktop
                    && !_tempPinnedTop
                    && !Win32DesktopHelper.IsDesktopForeground()
                    && Win32DesktopHelper.GetForegroundWindow() != _hwnd)
                {
                    Win32DesktopHelper.WINDOWPOS wp = (Win32DesktopHelper.WINDOWPOS)
                        System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(Win32DesktopHelper.WINDOWPOS));
                    if ((wp.flags & Win32DesktopHelper.SWP_NOZORDER) == 0)
                    {
                        IntPtr after = Win32DesktopHelper.GetInsertAfterOnDesktopLayer(_hwnd, _unlockHwnd);
                        wp.hwndInsertAfter = (after != IntPtr.Zero) ? after : Win32DesktopHelper.HWND_TOP;
                        System.Runtime.InteropServices.Marshal.StructureToPtr(wp, lParam, false);
                    }
                }
            }
            else if (msg == Win32DesktopHelper.WM_SYSCOMMAND)
            {
                int cmd = wParam.ToInt32() & 0xFFF0;
                if (cmd == Win32DesktopHelper.SC_MINIMIZE && _data.Settings.AlwaysStayOnDesktop)
                {
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized && _data.Settings.AlwaysStayOnDesktop)
            {
                WindowState = WindowState.Normal;
                if (_hwnd != IntPtr.Zero)
                    Win32DesktopHelper.ShowWindow(_hwnd, Win32DesktopHelper.SW_SHOWNOACTIVATE);
            }
        }

        private void OnDesktopGuardTick(object sender, EventArgs e)
        {
            if (!IsVisible || _hwnd == IntPtr.Zero) return;

            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
                Win32DesktopHelper.ShowWindow(_hwnd, Win32DesktopHelper.SW_SHOWNOACTIVATE);
            }

            if (_tempPinnedTop) return;
            if (!_data.Settings.AlwaysStayOnDesktop) return;

            // Keep strictly above desktop wallpaper (Progman/WorkerW), below normal app windows
            if (Win32DesktopHelper.IsDesktopLayerAboveWindow(_hwnd))
            {
                PlaceOnDesktopLayerSafe();
            }
            else if (!Win32DesktopHelper.IsDesktopForeground() && Win32DesktopHelper.GetForegroundWindow() != _hwnd)
            {
                PlaceOnDesktopLayerSafe();
            }

            if (_data.Settings.ClickThroughLocked && _unlockPillWin != null && _unlockPillWin.IsVisible && _unlockHwnd != IntPtr.Zero)
            {
                if (Win32DesktopHelper.IsDesktopLayerAboveWindow(_unlockHwnd))
                {
                    Win32DesktopHelper.BringAboveDesktop(_unlockHwnd);
                }
                Win32DesktopHelper.PlaceWindowBelow(_hwnd, _unlockHwnd);
            }
        }

        private void OnClockTick(object sender, EventArgs e)
        {
            UpdateClockText();
            if (DateTime.Today != _lastKnownToday)
            {
                _lastKnownToday = DateTime.Today;
                _rightPanel.RefreshCalendar();
                _rightPanel.RefreshAgenda();
                _leftPanel.RefreshTodoList();
            }

            _idleTrimTicks++;
            if (_idleTrimTicks >= 40)
            {
                _idleTrimTicks = 0;
                bool settingsClosed = (_settingsOverlay == null || _settingsOverlay.Visibility != Visibility.Visible);
                bool animIdle = (_contourWaveView == null && (_physicsView == null || _physicsView.IsSleeping));
                if (settingsClosed && animIdle)
                {
                    Win32DesktopHelper.TrimWorkingSet();
                }
            }
        }

        private void UpdateClockText()
        {
            if (_clockText != null)
                _clockText.Text = DateTime.Now.ToString("HH:mm");
            if (_leftPanel != null)
                _leftPanel.UpdateEditorialClock();
        }

        private void BuildLayout()
        {
            _rootGrid = new Grid();
            _leftCol = new ColumnDefinition { Width = new GridLength(_data.Settings.PanelWidth) };
            _rightCol = new ColumnDefinition { Width = new GridLength(_data.Settings.PanelWidth) };

            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            _rootGrid.ColumnDefinitions.Add(_leftCol);
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _rootGrid.ColumnDefinitions.Add(_rightCol);
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });

            // Soft borderless edge fade scrims for effortless text legibility over waves (animated wallpaper layers are created lazily in ApplyWallpaperAndTheme)
            _leftScrim = new Border { IsHitTestVisible = false };
            Grid.SetColumn(_leftScrim, 0);
            Grid.SetColumnSpan(_leftScrim, 2);
            _rootGrid.Children.Add(_leftScrim);

            _rightScrim = new Border { IsHitTestVisible = false };
            Grid.SetColumn(_rightScrim, 3);
            Grid.SetColumnSpan(_rightScrim, 2);
            _rootGrid.Children.Add(_rightScrim);

            Action pulseAction = delegate
            {
                if (_contourWaveView != null && _contourWaveView.Visibility == Visibility.Visible)
                    _contourWaveView.TriggerAmbientPulse();
                if (_physicsView != null && _physicsView.Visibility == Visibility.Visible)
                    _physicsView.TriggerHop();
            };

            _rightPanel = new RightCalendarPanel(
                _data,
                _palette,
                SaveData,
                delegate { _leftPanel.RefreshTodoList(); },
                delegate { _leftPanel.UpdateLinkedDateLabel(); },
                pulseAction);

            _leftPanel = new LeftTodoNotesPanel(
                _data,
                _palette,
                delegate { return _rightPanel.SelectedDate; },
                SaveData,
                delegate
                {
                    _rightPanel.RefreshCalendar();
                    _rightPanel.RefreshAgenda();
                },
                pulseAction);

            _leftPanel.Margin = new Thickness(0, 22, 0, 22);
            _rightPanel.Margin = new Thickness(0, 22, 0, 22);

            Grid.SetColumn(_leftPanel, 1);
            Grid.SetColumn(_rightPanel, 3);
            _rootGrid.Children.Add(_leftPanel);
            _rootGrid.Children.Add(_rightPanel);

            if (!_previewMode && !_data.Settings.AppBarAutoPopulated && _data.AppShortcuts.Count == 0)
            {
                if (AppBarPanel.AutoPopulateStarterApps(_data, 6) > 0)
                    DataStore.Save(_data);
                else
                    _data.Settings.AppBarAutoPopulated = true;
            }
            _appBar = new AppBarPanel(_data, _palette, SaveData, RefreshAppBarHotkeys, pulseAction);
            Grid.SetColumn(_appBar, 2);
            _rootGrid.Children.Add(_appBar);

            // Center floating mini control pill (hover to brighten)
            _topPill = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 14, 0, 0),
                Opacity = 0.70,
                Effect = ThemeManager.CreateCardShadow()
            };
            _topPill.MouseEnter += delegate { _topPill.Opacity = 1.0; };
            _topPill.MouseLeave += delegate { _topPill.Opacity = 0.70; };

            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _clockText = new TextBlock
            {
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 10, 0)
            };
            bar.Children.Add(_clockText);

            _themeBtn = ThemeManager.CreateFlatButton("🌓", Brushes.Transparent, Brushes.White, 12.5, new Thickness(7, 3, 7, 3), 9);
            _themeBtn.ToolTip = "切換深色 / 淺色玻璃模式";
            _themeBtn.Margin = new Thickness(0, 0, 4, 0);
            _themeBtn.Click += delegate { ToggleDarkMode(); };

            _pinBtn = ThemeManager.CreateFlatButton("📌 桌面", Brushes.Transparent, Brushes.White, 11.5, new Thickness(8, 3, 8, 3), 9);
            _pinBtn.ToolTip = "切換暫時置頂 / 桌面底層";
            _pinBtn.Margin = new Thickness(0, 0, 4, 0);
            _pinBtn.Click += delegate { ToggleTempPinTop(); };

            _lockBtn = ThemeManager.CreateFlatButton("🔓", Brushes.Transparent, Brushes.White, 12, new Thickness(7, 3, 7, 3), 9);
            _lockBtn.ToolTip = "鎖定桌面（點擊穿透，可從右下角系統匣解鎖）";
            _lockBtn.Margin = new Thickness(0, 0, 4, 0);
            _lockBtn.Click += delegate { ToggleClickThroughLock(); };

            _settingsBtn = ThemeManager.CreateFlatButton("⚙ 設定", Brushes.Transparent, Brushes.White, 11.5, new Thickness(8, 3, 8, 3), 9);
            _settingsBtn.ToolTip = "桌布與外觀設定";
            _settingsBtn.Margin = new Thickness(0, 0, 4, 0);
            _settingsBtn.Click += delegate { OpenSettingsOverlay(); };

            _hideBtn = ThemeManager.CreateFlatButton("—", Brushes.Transparent, Brushes.White, 12, new Thickness(7, 3, 7, 3), 9);
            _hideBtn.ToolTip = "隱藏至系統匣（按 Ctrl+Alt+D 或點桌面捷徑可叫回）";
            _hideBtn.Click += delegate
            {
                if (RequestHideToTray != null) RequestHideToTray();
            };

            bar.Children.Add(_themeBtn);
            bar.Children.Add(_pinBtn);
            bar.Children.Add(_lockBtn);
            bar.Children.Add(_settingsBtn);
            bar.Children.Add(_hideBtn);
            _topPill.Child = bar;

            Grid.SetColumn(_topPill, 2);
            _rootGrid.Children.Add(_topPill);

            // Settings Overlay (hidden initially)
            _settingsOverlay = new Grid
            {
                Background = ThemeManager.Freeze(Color.FromArgb(42, 0, 0, 0)),
                Visibility = Visibility.Collapsed
            };
            _settingsOverlay.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Source == _settingsOverlay) CloseSettingsOverlay();
            };
            Grid.SetColumnSpan(_settingsOverlay, 5);
            _rootGrid.Children.Add(_settingsOverlay);

            Content = _rootGrid;
        }

        public void ToggleDarkMode()
        {
            _data.Settings.DarkMode = !_data.Settings.DarkMode;
            SaveData();
            ApplyWallpaperAndTheme();
        }

        public void ToggleClickThroughLock()
        {
            _data.Settings.ClickThroughLocked = !_data.Settings.ClickThroughLocked;
            SaveData();
            if (_hwnd != IntPtr.Zero)
                Win32DesktopHelper.SetClickThrough(_hwnd, _data.Settings.ClickThroughLocked);
            UpdateToolbarLabels();
            SyncUnlockPillVisibility();
            if (LockStateChanged != null)
                LockStateChanged(_data.Settings.ClickThroughLocked);
        }

        private void EnsureUnlockPill()
        {
            if (_unlockPillWin != null) return;

            _unlockPillWin = new Window
            {
                Title = "DeskMemoUnlockPill",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight
            };

            _unlockPillBorder = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 7, 14, 7),
                Cursor = Cursors.Hand,
                Opacity = 0.85,
                ToolTip = "點擊此處解鎖桌面記事，或按 Ctrl + Alt + L"
            };
            _unlockPillBorder.MouseEnter += delegate { _unlockPillBorder.Opacity = 1.0; };
            _unlockPillBorder.MouseLeave += delegate { _unlockPillBorder.Opacity = 0.85; };
            _unlockPillBorder.MouseLeftButtonUp += delegate
            {
                ToggleClickThroughLock();
            };

            _unlockPillText = new TextBlock
            {
                Text = "🔒 已鎖定 · 點此解鎖 (Ctrl+Alt+L)",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            _unlockPillBorder.Child = _unlockPillText;
            _unlockPillWin.Content = _unlockPillBorder;

            _unlockPillWin.SourceInitialized += delegate
            {
                HwndSource src = PresentationSource.FromVisual(_unlockPillWin) as HwndSource;
                if (src != null)
                {
                    _unlockHwnd = src.Handle;
                    Win32DesktopHelper.ConfigureDesktopToolWindow(_unlockHwnd);
                    src.AddHook(delegate(IntPtr h, int m, IntPtr wp, IntPtr lp, ref bool hd)
                    {
                        if (m == Win32DesktopHelper.WM_DPICHANGED)
                        {
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(PositionUnlockPill));
                        }
                        return IntPtr.Zero;
                    });
                    PositionUnlockPill();
                }
            };
            _unlockPillWin.SizeChanged += delegate { PositionUnlockPill(); };
        }

        private void PositionUnlockPill()
        {
            if (_unlockPillWin == null) return;
            Forms.Screen target = GetTargetScreen();
            System.Drawing.Rectangle wa = target.WorkingArea;
            double targetScale = Win32DesktopHelper.GetMonitorDpiScale(target.Bounds);

            if (_unlockHwnd != IntPtr.Zero)
            {
                double dpiScaleX = 1.0;
                double dpiScaleY = 1.0;
                HwndSource pillSrc = PresentationSource.FromVisual(_unlockPillWin) as HwndSource;
                if (pillSrc != null && pillSrc.CompositionTarget != null)
                {
                    Matrix toDev = pillSrc.CompositionTarget.TransformToDevice;
                    dpiScaleX = toDev.M11;
                    dpiScaleY = toDev.M22;
                }
                if (_unlockPillBorder != null)
                {
                    double extraScale = (dpiScaleX > 0.1) ? (targetScale / dpiScaleX) : 1.0;
                    if (Math.Abs(extraScale - 1.0) > 0.04)
                    {
                        ScaleTransform cur = _unlockPillBorder.LayoutTransform as ScaleTransform;
                        if (cur == null || Math.Abs(cur.ScaleX - extraScale) > 0.01)
                            _unlockPillBorder.LayoutTransform = new ScaleTransform(extraScale, extraScale);
                    }
                    else if (_unlockPillBorder.LayoutTransform != Transform.Identity)
                    {
                        _unlockPillBorder.LayoutTransform = Transform.Identity;
                    }
                }

                double dipW = _unlockPillWin.ActualWidth > 10 ? _unlockPillWin.ActualWidth : 230.0;
                int pillWidthPx = (int)Math.Round(dipW * dpiScaleX);
                int topOffsetPx = (int)Math.Round(14.0 * targetScale);
                int pillLeftPx = wa.Left + (wa.Width - pillWidthPx) / 2;
                int pillTopPx = wa.Top + topOffsetPx;

                Win32DesktopHelper.SetWindowPos(
                    _unlockHwnd,
                    IntPtr.Zero,
                    pillLeftPx,
                    pillTopPx,
                    0,
                    0,
                    Win32DesktopHelper.SWP_NOSIZE | Win32DesktopHelper.SWP_NOZORDER | Win32DesktopHelper.SWP_NOACTIVATE);
            }
            else
            {
                double scaleX = 1.0;
                double scaleY = 1.0;
                HwndSource src = PresentationSource.FromVisual(this) as HwndSource;
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix m = src.CompositionTarget.TransformFromDevice;
                    scaleX = m.M11;
                    scaleY = m.M22;
                }
                double w = _unlockPillWin.ActualWidth > 10 ? _unlockPillWin.ActualWidth : 230;
                _unlockPillWin.Left = wa.Left * scaleX + (wa.Width * scaleX - w) / 2.0;
                _unlockPillWin.Top = wa.Top * scaleY + 14;
            }
        }

        private void SyncUnlockPillVisibility()
        {
            if (_hwnd == IntPtr.Zero) return;
            bool lockedAndVisible = _data.Settings.ClickThroughLocked && IsVisible;

            if (_topPill != null)
                _topPill.Visibility = lockedAndVisible ? Visibility.Collapsed : Visibility.Visible;

            if (lockedAndVisible)
            {
                EnsureUnlockPill();
                if (_palette != null)
                {
                    _unlockPillBorder.Background = _palette.CardBg;
                    _unlockPillBorder.BorderBrush = _palette.CardBorder;
                    _unlockPillText.Foreground = _palette.TextPrimary;
                }
                if (!_unlockPillWin.IsVisible)
                    _unlockPillWin.Show();
                PositionUnlockPill();
                if (_unlockHwnd != IntPtr.Zero)
                {
                    if (_tempPinnedTop)
                        _unlockPillWin.Topmost = true;
                    else
                    {
                        _unlockPillWin.Topmost = false;
                        Win32DesktopHelper.PlaceWindowBelow(_hwnd, _unlockHwnd);
                    }
                }
            }
            else if (_unlockPillWin != null && _unlockPillWin.IsVisible)
            {
                _unlockPillWin.Hide();
            }
        }

        private void PlaceOnDesktopLayerSafe()
        {
            if (_hwnd == IntPtr.Zero) return;
            _internalZOrderChange = true;
            try
            {
                Win32DesktopHelper.PlaceOnDesktopLayer(_hwnd, _unlockHwnd);
            }
            finally
            {
                _internalZOrderChange = false;
            }
        }

        public void ToggleTempPinTop()
        {
            _tempPinnedTop = !_tempPinnedTop;
            Topmost = _tempPinnedTop;
            if (!_tempPinnedTop && _hwnd != IntPtr.Zero && _data.Settings.AlwaysStayOnDesktop)
            {
                PlaceOnDesktopLayerSafe();
            }
            UpdateToolbarLabels();
            SyncUnlockPillVisibility();
        }

        public void BringToFrontTemporarily()
        {
            _tempPinnedTop = true;
            Topmost = true;
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            if (!IsVisible) Show();
            Activate();
            UpdateToolbarLabels();
            SyncUnlockPillVisibility();
        }

        public void RestoreToDesktop(bool alsoUnlock)
        {
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            _tempPinnedTop = false;
            Topmost = false;
            SnapToWorkArea();
            if (!IsVisible)
                Show();
            if (alsoUnlock && _data.Settings.ClickThroughLocked)
                ToggleClickThroughLock();
            if (_hwnd != IntPtr.Zero)
            {
                _internalZOrderChange = true;
                try
                {
                    Win32DesktopHelper.BringAboveDesktop(_hwnd);
                }
                finally
                {
                    _internalZOrderChange = false;
                }
            }
            Activate();
            UpdateToolbarLabels();
            SyncUnlockPillVisibility();
        }

        private void ApplyWallpaperAndTheme()
        {
            _palette = ThemeManager.BuildPalette(_data.Settings.DarkMode, _data.Settings.CardOpacity, _data.Settings.UiStyle);
            if (Application.Current != null)
                ThemeManager.ApplyScrollBarTheme(Application.Current.Resources, _palette);
            else
                ThemeManager.ApplyScrollBarTheme(this.Resources, _palette);
            _rootGrid.Background = ThemeManager.BuildWallpaperBrush(_data.Settings);
            _leftCol.Width = new GridLength(_data.Settings.PanelWidth);
            _rightCol.Width = new GridLength(_data.Settings.PanelWidth);

            bool wavesActive = string.Equals(_data.Settings.WallpaperMode, "ContourWaves", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_data.Settings.WallpaperMode, "ContourOverlay", StringComparison.OrdinalIgnoreCase);
            bool viewTornDown = false;
            if (wavesActive)
            {
                if (_contourWaveView == null)
                {
                    _contourWaveView = new ContourWaveView();
                    _contourWaveView.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                    {
                        _contourWaveView.TriggerRipple(e.GetPosition(_contourWaveView), 1.35);
                    };
                    Grid.SetColumnSpan(_contourWaveView, 5);
                    _rootGrid.Children.Insert(0, _contourWaveView);
                }
                _contourWaveView.SetTheme(_data.Settings.DarkMode);
                _contourWaveView.SetActive(true, AllowsTransparency);
            }
            else if (_contourWaveView != null)
            {
                _contourWaveView.SetActive(false, false);
                _rootGrid.Children.Remove(_contourWaveView);
                _contourWaveView = null;
                viewTornDown = true;
            }

            bool physicsActive = string.Equals(_data.Settings.WallpaperMode, "PhysicsToy", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_data.Settings.WallpaperMode, "PhysicsOverlay", StringComparison.OrdinalIgnoreCase);
            if (physicsActive)
            {
                if (_physicsView == null)
                {
                    _physicsView = new MinimalPhysicsView();
                    Grid.SetColumnSpan(_physicsView, 5);
                    _rootGrid.Children.Insert(0, _physicsView);
                }
                _physicsView.SetTheme(_data.Settings.DarkMode);
                _physicsView.SetActive(true, AllowsTransparency);
            }
            else if (_physicsView != null)
            {
                _physicsView.SetActive(false, false);
                _rootGrid.Children.Remove(_physicsView);
                _physicsView = null;
                viewTornDown = true;
            }

            if (viewTornDown)
            {
                ScheduleMemoryTrim(1200);
            }

            if (_leftScrim != null && _rightScrim != null)
            {
                bool showScrim = _palette.Borderless && !string.Equals(_data.Settings.WallpaperMode, "Transparent", StringComparison.OrdinalIgnoreCase);
                _leftScrim.Background = showScrim ? _palette.EdgeScrimLeft : Brushes.Transparent;
                _rightScrim.Background = showScrim ? _palette.EdgeScrimRight : Brushes.Transparent;
            }

            if (_palette.IsLiquidGlass)
            {
                ThemeManager.ApplyLiquidGlass(_topPill, _palette, 18, new Thickness(12, 6, 12, 6), false);
            }
            else
            {
                ThemeManager.ClearInnerGlassBevel(_topPill);
                _topPill.Background = _palette.CardBg;
                _topPill.BorderBrush = _palette.CardBorder;
                _topPill.BorderThickness = new Thickness(1);
                _topPill.CornerRadius = new CornerRadius(18);
                _topPill.Padding = new Thickness(12, 6, 12, 6);
                _topPill.Effect = ThemeManager.CreateCardShadow();
            }

            _clockText.Foreground = _palette.TextPrimary;
            _clockText.Visibility = (_palette.Borderless || _palette.IsLiquidGlass) ? Visibility.Collapsed : Visibility.Visible;
            _themeBtn.Background = _palette.PillBg;
            _themeBtn.Foreground = _palette.TextPrimary;
            _lockBtn.Background = _palette.PillBg;
            _lockBtn.Foreground = _palette.TextPrimary;
            _settingsBtn.Background = _palette.PillBg;
            _settingsBtn.Foreground = _palette.TextPrimary;
            _hideBtn.Background = _palette.PillBg;
            _hideBtn.Foreground = _palette.TextPrimary;

            if (_unlockPillBorder != null && _unlockPillText != null)
            {
                if (_palette.IsLiquidGlass)
                    ThemeManager.ApplyLiquidGlass(_unlockPillBorder, _palette, 16, new Thickness(14, 7, 14, 7), false);
                else
                {
                    ThemeManager.ClearInnerGlassBevel(_unlockPillBorder);
                    _unlockPillBorder.Background = _palette.CardBg;
                    _unlockPillBorder.BorderBrush = _palette.CardBorder;
                }
                _unlockPillText.Foreground = _palette.TextPrimary;
            }

            UpdateToolbarLabels();
            _leftPanel.ApplyTheme(_palette);
            _rightPanel.ApplyTheme(_palette);
            if (_appBar != null)
            {
                _appBar.Visibility = _data.Settings.ShowAppBar ? Visibility.Visible : Visibility.Collapsed;
                _appBar.ApplyTheme(_palette);
            }
        }

        private void UpdateToolbarLabels()
        {
            if (_palette == null) return;
            _themeBtn.Content = _data.Settings.DarkMode ? "🌙" : "☀️";
            _pinBtn.Content = _tempPinnedTop ? "📌 置頂中" : "🖥️ 桌面";
            _pinBtn.Background = _tempPinnedTop ? _palette.IosBlue : _palette.PillBg;
            _pinBtn.Foreground = _tempPinnedTop ? Brushes.White : _palette.TextPrimary;
            _lockBtn.Content = _data.Settings.ClickThroughLocked ? "🔒 已鎖定" : "🔓";
        }

        public void OpenSettingsOverlay()
        {
            if (_data.Settings.ClickThroughLocked)
            {
                ToggleClickThroughLock();
            }

            double logicalH = ActualHeight > 100 ? ActualHeight : 900.0;
            ScaleTransform rootScale = (_rootGrid != null) ? (_rootGrid.LayoutTransform as ScaleTransform) : null;
            if (rootScale != null && rootScale.ScaleY > 0.1)
                logicalH /= rootScale.ScaleY;

            _settingsOverlay.Children.Clear();
            _settingsCard = new Border
            {
                Width = 470,
                MaxHeight = Math.Min(700.0, Math.Max(420.0, logicalH - 80.0)),
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1),
                Background = _palette.IsDark ? ThemeManager.Freeze(Color.FromRgb(28, 30, 38)) : ThemeManager.Freeze(Color.FromRgb(250, 251, 254)),
                BorderBrush = _palette.CardBorder,
                Padding = new Thickness(24, 20, 24, 20),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = ThemeManager.CreateCardShadow()
            };

            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            DockPanel titleBar = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            TextBlock title = new TextBlock
            {
                Text = "桌面記事桌布設定",
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = _palette.TextPrimary
            };
            Button closeBtn = ThemeManager.CreateFlatButton("完成", _palette.IosBlue, Brushes.White, 12, new Thickness(12, 5, 12, 5), 10);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Click += delegate { CloseSettingsOverlay(); };
            DockPanel.SetDock(title, Dock.Left);
            DockPanel.SetDock(closeBtn, Dock.Right);
            titleBar.Children.Add(title);
            titleBar.Children.Add(closeBtn);
            sp.Children.Add(titleBar);

            // UI Style Mode
            sp.Children.Add(MakeSectionLabel("介面排版風格"));
            StackPanel styleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            string[][] styles = new string[][]
            {
                new string[] { "LiquidGlass", "液態玻璃 (Liquid Glass)" },
                new string[] { "Borderless", "無邊框極簡" },
                new string[] { "ClassicCard", "經典圓角卡片" }
            };
            foreach (string[] st in styles)
            {
                string stKey = st[0];
                string stLabel = st[1];
                bool isSel = string.Equals(_data.Settings.UiStyle, stKey, StringComparison.OrdinalIgnoreCase);
                Button sb = ThemeManager.CreateFlatButton(
                    stLabel,
                    isSel ? _palette.IosBlue : _palette.PillBg,
                    isSel ? Brushes.White : _palette.TextPrimary,
                    11.5, new Thickness(10, 6, 10, 6), 10);
                sb.Margin = new Thickness(0, 0, 6, 0);
                sb.Click += delegate
                {
                    _data.Settings.UiStyle = stKey;
                    _data.Settings.BorderlessStyle = (stKey == "Borderless");
                    SaveData();
                    ApplyWallpaperAndTheme();
                    OpenSettingsOverlay();
                };
                styleRow.Children.Add(sb);
            }
            sp.Children.Add(styleRow);

            // Wallpaper Mode
            sp.Children.Add(MakeSectionLabel("桌布背景模式"));
            WrapPanel wpPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            string[][] modes = new string[][]
            {
                new string[] { "PhysicsToy", "減壓物理積木" },
                new string[] { "PhysicsOverlay", "物理積木疊加 (原桌布)" },
                new string[] { "ContourWaves", "地形等高線／聲波琴弦" },
                new string[] { "ContourOverlay", "聲波疊加 (原桌布)" },
                new string[] { "Transparent", "純透明穿透 (原桌布)" },
                new string[] { "Midnight", "極夜極光" },
                new string[] { "Sunset", "日落暖霞" },
                new string[] { "Ocean", "深海藍" },
                new string[] { "Paper", "柔白紙張" }
            };
            foreach (string[] m in modes)
            {
                string key = m[0];
                string label = m[1];
                bool active = string.Equals(_data.Settings.WallpaperMode, key, StringComparison.OrdinalIgnoreCase);
                Button b = ThemeManager.CreateFlatButton(
                    label,
                    active ? _palette.IosBlue : _palette.PillBg,
                    active ? Brushes.White : _palette.TextPrimary,
                    11.5,
                    new Thickness(10, 6, 10, 6),
                    10);
                b.Margin = new Thickness(0, 0, 6, 6);
                b.Click += delegate
                {
                    _data.Settings.WallpaperMode = key;
                    SaveData();
                    if (AllowsTransparency != NeedsLayeredTransparency(key) && RequestRecreateWindow != null)
                    {
                        RequestRecreateWindow();
                        return;
                    }
                    ApplyWallpaperAndTheme();
                    OpenSettingsOverlay();
                };
                wpPanel.Children.Add(b);
            }

            Button customImgBtn = ThemeManager.CreateFlatButton(
                "🖼 自訂桌布圖片...",
                _data.Settings.WallpaperMode == "CustomImage" ? _palette.IosBlue : _palette.PillBg,
                _data.Settings.WallpaperMode == "CustomImage" ? Brushes.White : _palette.TextPrimary,
                11.5,
                new Thickness(10, 6, 10, 6),
                10);
            customImgBtn.Margin = new Thickness(0, 0, 6, 6);
            customImgBtn.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "選擇桌布圖片",
                    Filter = "圖片檔案 (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp"
                };
                if (ofd.ShowDialog() == true)
                {
                    _data.Settings.CustomWallpaperPath = ofd.FileName;
                    _data.Settings.WallpaperMode = "CustomImage";
                    SaveData();
                    if (AllowsTransparency && RequestRecreateWindow != null)
                    {
                        RequestRecreateWindow();
                        return;
                    }
                    ApplyWallpaperAndTheme();
                    OpenSettingsOverlay();
                }
            };
            wpPanel.Children.Add(customImgBtn);
            sp.Children.Add(wpPanel);

            // Opacity Slider (25%..100% with pointer jump, step buttons, and quick presets)
            double curOpPct = Math.Max(25.0, Math.Min(100.0, Math.Round(_data.Settings.CardOpacity * 100.0)));
            TextBlock opLabel = MakeSectionLabel(string.Format("卡片不透明度：{0}%", (int)curOpPct));
            sp.Children.Add(opLabel);

            Grid opRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            opRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button opMinusBtn = ThemeManager.CreateFlatButton("−", _palette.PillBg, _palette.TextPrimary, 13, new Thickness(9, 2, 9, 3), 8);
            Button opPlusBtn = ThemeManager.CreateFlatButton("＋", _palette.PillBg, _palette.TextPrimary, 12, new Thickness(8, 2, 8, 3), 8);

            Slider opSlider = new Slider
            {
                Minimum = 25.0,
                Maximum = 100.0,
                Value = curOpPct,
                SmallChange = 1.0,
                LargeChange = 5.0,
                TickFrequency = 5.0,
                IsMoveToPointEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Margin = new Thickness(8, 0, 8, 0)
            };

            WrapPanel opPresetRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            int[] opPresets = new int[] { 40, 65, 85, 100 };
            List<Button> opPresetBtns = new List<Button>();
            for (int pi = 0; pi < opPresets.Length; pi++)
            {
                int pct = opPresets[pi];
                bool isMatch = Math.Abs(curOpPct - pct) < 1.5;
                Button pb = ThemeManager.CreateFlatButton(
                    pct + "%",
                    isMatch ? _palette.IosBlue : _palette.PillBg,
                    isMatch ? Brushes.White : _palette.TextPrimary,
                    11, new Thickness(9, 3, 9, 3), 8);
                pb.Margin = new Thickness(0, 0, 6, 0);
                pb.Tag = pct;
                pb.Click += delegate
                {
                    opSlider.Value = pct;
                };
                opPresetBtns.Add(pb);
                opPresetRow.Children.Add(pb);
            }

            opMinusBtn.Click += delegate
            {
                opSlider.Value = Math.Max(25.0, Math.Round(opSlider.Value) - 5.0);
            };
            opPlusBtn.Click += delegate
            {
                opSlider.Value = Math.Min(100.0, Math.Round(opSlider.Value) + 5.0);
            };
            opSlider.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> ev)
            {
                double pct = Math.Max(25.0, Math.Min(100.0, Math.Round(ev.NewValue)));
                _data.Settings.CardOpacity = pct / 100.0;
                opLabel.Text = string.Format("卡片不透明度：{0}%", (int)pct);
                for (int bi = 0; bi < opPresetBtns.Count; bi++)
                {
                    Button pb = opPresetBtns[bi];
                    int targetPct = (int)pb.Tag;
                    bool sel = Math.Abs(pct - targetPct) < 1.5;
                    pb.Background = sel ? _palette.IosBlue : _palette.PillBg;
                    pb.Foreground = sel ? Brushes.White : _palette.TextPrimary;
                }
                if (_sliderApplyTimer != null)
                {
                    _sliderApplyTimer.Stop();
                    _sliderApplyTimer.Start();
                }
            };

            Grid.SetColumn(opMinusBtn, 0);
            Grid.SetColumn(opSlider, 1);
            Grid.SetColumn(opPlusBtn, 2);
            opRow.Children.Add(opMinusBtn);
            opRow.Children.Add(opSlider);
            opRow.Children.Add(opPlusBtn);
            sp.Children.Add(opRow);
            sp.Children.Add(opPresetRow);

            // Panel Width Slider
            TextBlock widthLabel = MakeSectionLabel(string.Format("左右面板寬度：{0} px", (int)_data.Settings.PanelWidth));
            sp.Children.Add(widthLabel);
            Slider widthSlider = new Slider
            {
                Minimum = 310,
                Maximum = 480,
                Value = _data.Settings.PanelWidth,
                SmallChange = 2,
                LargeChange = 10,
                TickFrequency = 10,
                IsMoveToPointEnabled = true,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 0, 14)
            };
            widthSlider.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> ev)
            {
                _data.Settings.PanelWidth = Math.Round(ev.NewValue);
                widthLabel.Text = string.Format("左右面板寬度：{0} px", (int)_data.Settings.PanelWidth);
                if (_sliderApplyTimer != null)
                {
                    _sliderApplyTimer.Stop();
                    _sliderApplyTimer.Start();
                }
            };
            sp.Children.Add(widthSlider);

            // Checkboxes
            CheckBox monChk = MakeStyledCheckbox("週曆以星期一作為每週第一天", _data.Settings.FirstDayMonday);
            monChk.Checked += delegate { _data.Settings.FirstDayMonday = true; SaveData(); _rightPanel.RefreshCalendar(); };
            monChk.Unchecked += delegate { _data.Settings.FirstDayMonday = false; SaveData(); _rightPanel.RefreshCalendar(); };
            sp.Children.Add(monChk);

            CheckBox appBarChk = MakeStyledCheckbox("顯示底部自訂程式列 (App Bar)", _data.Settings.ShowAppBar);
            appBarChk.Checked += delegate { _data.Settings.ShowAppBar = true; SaveData(); ApplyWallpaperAndTheme(); };
            appBarChk.Unchecked += delegate { _data.Settings.ShowAppBar = false; SaveData(); ApplyWallpaperAndTheme(); };
            sp.Children.Add(appBarChk);

            CheckBox deskChk = MakeStyledCheckbox("常駐於桌面底層（不遮蓋其他視窗）", _data.Settings.AlwaysStayOnDesktop);
            deskChk.Checked += delegate { _data.Settings.AlwaysStayOnDesktop = true; SaveData(); };
            deskChk.Unchecked += delegate { _data.Settings.AlwaysStayOnDesktop = false; SaveData(); };
            sp.Children.Add(deskChk);

            CheckBox startupChk = MakeStyledCheckbox("開機時自動啟動", Win32DesktopHelper.IsStartupEnabled());
            startupChk.Checked += delegate { Win32DesktopHelper.SetStartupEnabled(true, Process.GetCurrentProcess().MainModule.FileName); };
            startupChk.Unchecked += delegate { Win32DesktopHelper.SetStartupEnabled(false, ""); };
            sp.Children.Add(startupChk);

            // Monitor Selection
            Forms.Screen[] screens = Forms.Screen.AllScreens;
            Forms.Screen currentScreen = GetTargetScreen();
            sp.Children.Add(MakeSectionLabel(string.Format("顯示螢幕（偵測到 {0} 台）", screens.Length)));
            WrapPanel monPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            for (int si = 0; si < screens.Length; si++)
            {
                Forms.Screen scr = screens[si];
                bool isSel = string.Equals(scr.DeviceName, currentScreen.DeviceName, StringComparison.OrdinalIgnoreCase);
                int dpiPct = (int)Math.Round(Win32DesktopHelper.GetMonitorDpiScale(scr.Bounds) * 100.0);
                string lbl = string.Format("螢幕 {0}{1} ({2}×{3} · {4}%)",
                    si + 1, scr.Primary ? " 主螢幕" : "", scr.Bounds.Width, scr.Bounds.Height, dpiPct);
                Button mb = ThemeManager.CreateFlatButton(
                    lbl,
                    isSel ? _palette.IosBlue : _palette.PillBg,
                    isSel ? Brushes.White : _palette.TextPrimary,
                    11.5, new Thickness(10, 6, 10, 6), 10);
                mb.Margin = new Thickness(0, 0, 6, 6);
                string dev = scr.DeviceName;
                mb.Click += delegate
                {
                    SelectMonitor(dev);
                    OpenSettingsOverlay();
                };
                monPanel.Children.Add(mb);
            }
            sp.Children.Add(monPanel);

            // Cloud Sync (GitHub Gist for Mobile PWA)
            sp.Children.Add(MakeSectionLabel("☁️ 手機雲端同步 (GitHub Gist · 隨時隨地查看)"));
            _syncStatusTextRef = new TextBlock
            {
                Text = _data.Settings.SyncEnabled
                    ? (string.IsNullOrEmpty(_data.Settings.LastSyncAt) ? "狀態：已啟用，等待同步" : "狀態：已同步 " + _data.Settings.LastSyncAt)
                    : "狀態：未啟用（填入 Token 後點建立私密雲端即可）",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                Foreground = _palette.TextMuted,
                Margin = new Thickness(0, 0, 0, 6)
            };
            sp.Children.Add(_syncStatusTextRef);

            TextBox tokenBox = new TextBox
            {
                Text = _data.Settings.GithubToken ?? "",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 6),
                ToolTip = "貼上 GitHub Personal Access Token (僅需 gist 權限)"
            };
            sp.Children.Add(MakeSectionLabel("GitHub Token (gist 權限)："));
            sp.Children.Add(tokenBox);

            TextBox gistBox = new TextBox
            {
                Text = _data.Settings.GistId ?? "",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 8),
                ToolTip = "若已有 Gist ID 可直接貼上，或留空點下方「建立私密雲端」"
            };
            sp.Children.Add(MakeSectionLabel("Gist ID（自動產生或貼上既有 ID）："));
            sp.Children.Add(gistBox);

            WrapPanel syncBtns = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            Button createGistBtn = ThemeManager.CreateFlatButton("✨ 建立私密雲端", _palette.IosBlue, Brushes.White, 11.5, new Thickness(10, 6, 10, 6), 9);
            createGistBtn.Margin = new Thickness(0, 0, 6, 6);
            createGistBtn.Click += delegate
            {
                string tk = (tokenBox.Text ?? "").Trim();
                _data.Settings.GithubToken = tk;
                if (_syncStatusTextRef != null) _syncStatusTextRef.Text = "狀態：建立私密 Gist 中...";
                GistSyncService.CreatePrivateGistAsync(tk, _data, delegate(bool ok, string gid, string msg)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (ok)
                        {
                            _data.Settings.GistId = gid;
                            _data.Settings.SyncEnabled = true;
                            gistBox.Text = gid;
                            DataStore.Save(_data);
                        }
                        if (_syncStatusTextRef != null) _syncStatusTextRef.Text = "狀態：" + msg;
                    }));
                });
            };

            Button syncNowBtn = ThemeManager.CreateFlatButton("🔄 立即同步", _palette.PillBg, _palette.TextPrimary, 11.5, new Thickness(10, 6, 10, 6), 9);
            syncNowBtn.Margin = new Thickness(0, 0, 6, 6);
            syncNowBtn.Click += delegate
            {
                _data.Settings.GithubToken = (tokenBox.Text ?? "").Trim();
                _data.Settings.GistId = (gistBox.Text ?? "").Trim();
                _data.Settings.SyncEnabled = !string.IsNullOrEmpty(_data.Settings.GithubToken) && !string.IsNullOrEmpty(_data.Settings.GistId);
                DataStore.Save(_data);
                TriggerCloudSyncNow();
            };

            Button copyPairBtn = ThemeManager.CreateFlatButton("📋 複製手機配對碼", _palette.PillBg, _palette.TextPrimary, 11.5, new Thickness(10, 6, 10, 6), 9);
            copyPairBtn.Margin = new Thickness(0, 0, 6, 6);
            copyPairBtn.Click += delegate
            {
                string tk = (tokenBox.Text ?? "").Trim();
                string gid = (gistBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(tk) || string.IsNullOrEmpty(gid))
                {
                    if (_syncStatusTextRef != null) _syncStatusTextRef.Text = "狀態：請先建立或填入 Token 與 Gist ID";
                    return;
                }
                string pairCode = "dmw://" + gid + "|" + tk;
                try
                {
                    Clipboard.SetText(pairCode);
                    if (_syncStatusTextRef != null) _syncStatusTextRef.Text = "狀態：已複製手機配對碼！開啟手機 App 貼上即可同步";
                }
                catch { }
            };

            syncBtns.Children.Add(createGistBtn);
            syncBtns.Children.Add(syncNowBtn);
            syncBtns.Children.Add(copyPairBtn);
            sp.Children.Add(syncBtns);

            // Open data, mobile folder & desktop shortcut buttons
            WrapPanel bottomRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
            Button openDataBtn = ThemeManager.CreateFlatButton("📂 開啟記事資料夾", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(10, 6, 10, 6), 9);
            openDataBtn.Margin = new Thickness(0, 0, 8, 6);
            openDataBtn.Click += delegate
            {
                try { Process.Start("explorer.exe", DataStore.DataDirectory); } catch { }
            };
            Button openMobileBtn = ThemeManager.CreateFlatButton("📱 開啟手機版 (PWA)", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(10, 6, 10, 6), 9);
            openMobileBtn.Margin = new Thickness(0, 0, 8, 6);
            openMobileBtn.ToolTip = "開啟線上手機隨身版 (https://danieltsai0610.github.io/DeskMemoWallpaper/)，用手機掃描或開啟並貼上配對碼";
            openMobileBtn.Click += delegate
            {
                try
                {
                    Process.Start(new ProcessStartInfo("https://danieltsai0610.github.io/DeskMemoWallpaper/")
                    {
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            Button createShortcutBtn = ThemeManager.CreateFlatButton("🖥 建立桌面還原捷徑", _palette.PillBg, _palette.IosBlue, 11.5, new Thickness(10, 6, 10, 6), 9);
            createShortcutBtn.Margin = new Thickness(0, 0, 0, 6);
            createShortcutBtn.ToolTip = "在桌面與開始功能表建立 DeskMemoWallpaper 捷徑，誤關時雙擊即可叫回";
            createShortcutBtn.Click += delegate
            {
                try
                {
                    bool ok = Win32DesktopHelper.InstallDesktopAndStartMenuShortcuts(Process.GetCurrentProcess().MainModule.FileName);
                    createShortcutBtn.Content = ok ? "✓ 已建立桌面捷徑" : "建立失敗";
                }
                catch
                {
                    createShortcutBtn.Content = "建立失敗";
                }
            };
            bottomRow.Children.Add(openDataBtn);
            bottomRow.Children.Add(openMobileBtn);
            bottomRow.Children.Add(createShortcutBtn);
            sp.Children.Add(bottomRow);
            sp.Children.Add(new TextBlock
            {
                Text = "快捷鍵：Ctrl+Alt+D 叫回桌面 · Ctrl+Alt+L 鎖定／解鎖",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                Foreground = _palette.TextMuted,
                Margin = new Thickness(2, 2, 0, 0)
            });

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = sp
            };
            _settingsCard.Child = sv;
            _settingsOverlay.Children.Add(_settingsCard);
            _settingsOverlay.Visibility = Visibility.Visible;
        }

        private void CloseSettingsOverlay()
        {
            if (_sliderApplyTimer != null && _sliderApplyTimer.IsEnabled)
            {
                _sliderApplyTimer.Stop();
                ApplyWallpaperAndTheme();
                SaveData();
            }
            _settingsOverlay.Visibility = Visibility.Collapsed;
            _settingsOverlay.Children.Clear();
            _settingsCard = null;
            _syncStatusTextRef = null;
            ScheduleMemoryTrim(900);
        }

        private TextBlock MakeSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextSecondary,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        private CheckBox MakeStyledCheckbox(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = _palette.TextPrimary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        public void SaveData()
        {
            if (_previewMode) return;
            DataStore.Save(_data);
            if (_data.Settings.SyncEnabled && _syncDebounceTimer != null)
            {
                _syncDebounceTimer.Stop();
                _syncDebounceTimer.Start();
            }
        }

        public void TriggerCloudSyncNow()
        {
            if (_previewMode) return;
            if (string.IsNullOrEmpty(_data.Settings.GithubToken) || string.IsNullOrEmpty(_data.Settings.GistId))
                return;
            if (_syncStatusTextRef != null)
                _syncStatusTextRef.Text = "狀態：同步中...";

            GistSyncService.SyncNowAsync(_data, delegate(bool ok, bool localChanged, SyncPayload merged, string msg)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_syncStatusTextRef != null)
                        _syncStatusTextRef.Text = "狀態：" + msg;
                    if (ok && merged != null)
                    {
                        _data.Settings.LastSyncAt = DateTime.Now.ToString("HH:mm:ss");
                        bool needsRePush = false;
                        bool uiChanged = GistSyncService.ApplyMergedPayloadToLocal(_data, merged, out needsRePush);

                        if (localChanged || uiChanged)
                        {
                            DataStore.Save(_data);
                            _leftPanel.RefreshAll();
                            _rightPanel.RefreshCalendar();
                            _rightPanel.RefreshAgenda();
                        }
                        if (needsRePush && _syncDebounceTimer != null)
                        {
                            _syncDebounceTimer.Stop();
                            _syncDebounceTimer.Start();
                        }
                    }
                }));
            });
        }

        public void ReloadFromDisk()
        {
            AppData fresh = DataStore.Load();
            if (fresh == null) return;
            _data.AppShortcuts.Clear();
            if (fresh.AppShortcuts != null)
                _data.AppShortcuts.AddRange(fresh.AppShortcuts);
            if (fresh.Settings != null)
            {
                _data.Settings.ShowAppBar = fresh.Settings.ShowAppBar;
                _data.Settings.AppBarAutoPopulated = fresh.Settings.AppBarAutoPopulated;
            }
            if (_appBar != null)
                _appBar.RefreshIcons();
            RefreshAppBarHotkeys();
            ApplyWallpaperAndTheme();
        }

        protected override void OnClosed(EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_desktopGuardTimer != null) _desktopGuardTimer.Stop();
            if (_clockTimer != null) _clockTimer.Stop();
            if (_syncDebounceTimer != null) _syncDebounceTimer.Stop();
            if (_syncPollTimer != null) _syncPollTimer.Stop();
            if (_sliderApplyTimer != null) _sliderApplyTimer.Stop();
            if (_trimTimer != null) _trimTimer.Stop();
            if (_contourWaveView != null) _contourWaveView.SetActive(false, false);
            if (_physicsView != null) _physicsView.SetActive(false, false);
            UnregisterAppBarHotkeys();
            if (_appBar != null) _appBar.ClearIconCache();
            if (_hwnd != IntPtr.Zero)
            {
                Win32DesktopHelper.UnregisterHotKey(_hwnd, HotkeyLockId);
                Win32DesktopHelper.UnregisterHotKey(_hwnd, HotkeyShowId);
            }
            if (_unlockPillWin != null)
            {
                try { _unlockPillWin.Close(); } catch { }
            }
            if (!_previewMode)
                DataStore.Save(_data);
            base.OnClosed(e);
        }
    }
}
