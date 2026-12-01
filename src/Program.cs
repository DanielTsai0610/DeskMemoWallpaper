using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

namespace DeskMemoWallpaper
{
    public static class Program
    {
        private const string ReloadSignalName = "Local\\DeskMemoWallpaper_ReloadSignal_v1";
        private static Mutex _singleInstanceMutex;
        private static Forms.NotifyIcon _trayIcon;
        private static MainWindow _mainWindow;
        private static AppData _data;
        private static bool _shownHideBalloon = false;

        private static void TrySignalReload()
        {
            try
            {
                EventWaitHandle sig = EventWaitHandle.OpenExisting(ReloadSignalName);
                sig.Set();
                sig.Close();
            }
            catch { }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try { AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false); } catch { }

            if (args != null && args.Length > 0 && args[0] == "--smoke-test")
            {
                return RunSmokeTest();
            }
            if (args != null && args.Length > 1 && args[0] == "--render-preview")
            {
                bool light = args.Length > 2 && args[2] == "light";
                return RunRenderPreview(args[1], light);
            }
            if (args != null && args.Length > 1 && args[0] == "--render-demo-preview")
            {
                bool light = args.Length > 2 && args[2] == "light";
                return RunRenderDemoPreview(args[1], light);
            }
            if (args != null && args.Length > 0 && args[0] == "--uninstall")
            {
                return RunUninstall();
            }
            if (args != null && args.Length >= 3 && args[0] == "--add-shortcut")
            {
                string nm = args[1];
                string tgt = args[2];
                string iconPath = args.Length > 3 ? (args[3] ?? "") : "";
                string hotkey = args.Length > 4 ? (args[4] ?? "") : "";
                string arguments = args.Length > 5 ? (args[5] ?? "") : "";
                AppData d = DataStore.Load();
                AppShortcutItem existing = null;
                for (int i = 0; i < d.AppShortcuts.Count; i++)
                {
                    if (string.Equals(d.AppShortcuts[i].Name, nm, StringComparison.OrdinalIgnoreCase))
                    {
                        existing = d.AppShortcuts[i];
                        break;
                    }
                }
                if (existing != null)
                {
                    existing.TargetPath = tgt;
                    if (!string.IsNullOrEmpty(iconPath)) existing.CustomIconPath = iconPath;
                    if (!string.IsNullOrEmpty(hotkey)) existing.Hotkey = hotkey;
                    if (!string.IsNullOrEmpty(arguments)) existing.Arguments = arguments;
                }
                else
                {
                    d.AppShortcuts.Add(new AppShortcutItem
                    {
                        Name = nm,
                        TargetPath = tgt,
                        CustomIconPath = iconPath,
                        Hotkey = hotkey,
                        Arguments = arguments,
                        AutoAdded = true
                    });
                }
                d.Settings.AppBarAutoPopulated = true;
                d.Settings.ShowAppBar = true;
                DataStore.Save(d);
                TrySignalReload();
                Console.WriteLine("Shortcut saved: " + nm);
                return 0;
            }
            if (args != null && args.Length > 0 && args[0] == "--auto-populate-appbar")
            {
                AppData d = DataStore.Load();
                int count = AppBarPanel.AutoPopulateStarterApps(d, 8);
                d.Settings.ShowAppBar = true;
                DataStore.Save(d);
                TrySignalReload();
                Console.WriteLine("Auto-populated shortcuts: " + count);
                return 0;
            }
            if (args != null && args.Length > 0 && args[0] == "--reload-data")
            {
                TrySignalReload();
                return 0;
            }
            if (args != null && args.Length > 0 && args[0] == "--install-shortcuts")
            {
                bool ok = Win32DesktopHelper.InstallDesktopAndStartMenuShortcuts(Process.GetCurrentProcess().MainModule.FileName);
                return ok ? 0 : 1;
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Local\\DeskMemoWallpaper_SingleInstance_v1", out createdNew);
            if (!createdNew)
            {
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        EventWaitHandle sig = EventWaitHandle.OpenExisting("Local\\DeskMemoWallpaper_UnlockSignal_v1");
                        sig.Set();
                        sig.Close();
                        break;
                    }
                    catch
                    {
                        if (attempt < 4)
                            Thread.Sleep(150);
                    }
                }
                return 0;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                try
                {
                    string logPath = System.IO.Path.Combine(DataStore.DataDirectory, "error.log");
                    System.IO.File.AppendAllText(logPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + e.Exception.ToString() + Environment.NewLine);
                }
                catch { }
                e.Handled = true;
            };

            _data = DataStore.Load();
            SetupTrayIcon(app);
            CreateAndShowMainWindow(false);

            EventWaitHandle wakeSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\DeskMemoWallpaper_UnlockSignal_v1");
            RegisteredWaitHandle wakeReg = ThreadPool.RegisterWaitForSingleObject(wakeSignal, delegate
            {
                if (_mainWindow == null) return;
                _mainWindow.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _mainWindow.RestoreToDesktop(true);
                }));
            }, null, -1, false);

            EventWaitHandle reloadSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ReloadSignalName);
            RegisteredWaitHandle reloadReg = ThreadPool.RegisterWaitForSingleObject(reloadSignal, delegate
            {
                if (_mainWindow == null) return;
                _mainWindow.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _mainWindow.ReloadFromDisk();
                }));
            }, null, -1, false);

            int exitCode = app.Run();

            try { wakeReg.Unregister(null); } catch { }
            try { reloadReg.Unregister(null); } catch { }
            try { wakeSignal.Close(); } catch { }
            try { reloadSignal.Close(); } catch { }

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
            }
            return exitCode;
        }

        private static void CreateAndShowMainWindow(bool reopenSettings)
        {
            MainWindow old = _mainWindow;
            MainWindow next = new MainWindow(_data);
            next.RequestHideToTray += delegate
            {
                next.Hide();
                if (_trayIcon != null && !_shownHideBalloon)
                {
                    _shownHideBalloon = true;
                    _trayIcon.ShowBalloonTip(
                        3000,
                        "桌面記事已隱藏至系統匣",
                        "按 Ctrl+Alt+D、左鍵點系統匣，或雙擊桌面捷徑即可立即叫回。",
                        Forms.ToolTipIcon.Info);
                }
            };
            next.LockStateChanged += delegate(bool locked)
            {
                if (_trayIcon != null && locked)
                {
                    _trayIcon.ShowBalloonTip(
                        3500,
                        "桌面記事已鎖定防誤觸",
                        "可點選畫面上方「點此解鎖」按鈕、按 Ctrl+Alt+L，或左鍵點擊系統匣圖示解鎖。",
                        Forms.ToolTipIcon.Info);
                }
            };
            next.RequestRecreateWindow += delegate
            {
                next.Dispatcher.BeginInvoke(new Action(delegate
                {
                    CreateAndShowMainWindow(true);
                }));
            };

            _mainWindow = next;
            _mainWindow.Show();
            if (reopenSettings)
                _mainWindow.OpenSettingsOverlay();

            if (old != null)
            {
                try { old.Close(); } catch { }
                next.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                    new Action(delegate { Win32DesktopHelper.TrimWorkingSet(); }));
            }
        }

        private static void SetupTrayIcon(Application app)
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Text = "桌面記事桌布 (DeskMemoWallpaper)";
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                _trayIcon.Icon = Icon.ExtractAssociatedIcon(exePath);
            }
            catch
            {
                _trayIcon.Icon = SystemIcons.Application;
            }

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();

            Forms.ToolStripMenuItem toggleVisItem = new Forms.ToolStripMenuItem("顯示 / 隱藏桌面記事 (Ctrl+Alt+D)");
            toggleVisItem.Click += delegate
            {
                if (_mainWindow.IsVisible)
                    _mainWindow.Hide();
                else
                    _mainWindow.RestoreToDesktop(false);
            };

            Forms.ToolStripMenuItem darkModeItem = new Forms.ToolStripMenuItem("切換深色 / 淺色模式");
            darkModeItem.Click += delegate { _mainWindow.ToggleDarkMode(); };

            Forms.ToolStripMenuItem pinTopItem = new Forms.ToolStripMenuItem("切換暫時置頂 / 桌面底層");
            pinTopItem.Click += delegate
            {
                if (!_mainWindow.IsVisible) _mainWindow.Show();
                _mainWindow.ToggleTempPinTop();
            };

            Forms.ToolStripMenuItem lockItem = new Forms.ToolStripMenuItem("鎖定桌面（點擊穿透）");
            lockItem.Click += delegate
            {
                _mainWindow.ToggleClickThroughLock();
                lockItem.Checked = _data.Settings.ClickThroughLocked;
            };

            Forms.ToolStripMenuItem monitorMenu = new Forms.ToolStripMenuItem("切換顯示螢幕");

            Forms.ToolStripMenuItem syncNowItem = new Forms.ToolStripMenuItem("☁️ 立即雲端同步");
            syncNowItem.Click += delegate
            {
                if (_data.Settings.SyncEnabled)
                    _mainWindow.TriggerCloudSyncNow();
                else
                {
                    if (!_mainWindow.IsVisible) _mainWindow.Show();
                    _mainWindow.OpenSettingsOverlay();
                }
            };

            Forms.ToolStripMenuItem settingsItem = new Forms.ToolStripMenuItem("桌布、螢幕與同步設定...");
            settingsItem.Click += delegate
            {
                if (!_mainWindow.IsVisible) _mainWindow.Show();
                _mainWindow.OpenSettingsOverlay();
            };

            Forms.ToolStripMenuItem snapItem = new Forms.ToolStripMenuItem("重新對齊螢幕工作區");
            snapItem.Click += delegate
            {
                _mainWindow.SnapToWorkArea();
                if (!_mainWindow.IsVisible) _mainWindow.Show();
            };

            Forms.ToolStripMenuItem startupItem = new Forms.ToolStripMenuItem("開機自動啟動");
            startupItem.Click += delegate
            {
                bool next = !Win32DesktopHelper.IsStartupEnabled();
                Win32DesktopHelper.SetStartupEnabled(next, Process.GetCurrentProcess().MainModule.FileName);
                startupItem.Checked = Win32DesktopHelper.IsStartupEnabled();
            };

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("結束程式");
            exitItem.Click += delegate
            {
                _mainWindow.SaveData();
                _mainWindow.Close();
                app.Shutdown();
            };

            menu.Opening += delegate
            {
                bool locked = _data.Settings.ClickThroughLocked;
                lockItem.Checked = locked;
                lockItem.Text = locked
                    ? "🔓 解鎖桌面操作 (Ctrl+Alt+L)"
                    : "🔒 鎖定桌面（點擊穿透 · Ctrl+Alt+L）";
                startupItem.Checked = Win32DesktopHelper.IsStartupEnabled();

                monitorMenu.DropDownItems.Clear();
                Forms.Screen[] screens = Forms.Screen.AllScreens;
                Forms.Screen curScreen = _mainWindow.GetTargetScreen();
                for (int i = 0; i < screens.Length; i++)
                {
                    Forms.Screen scr = screens[i];
                    string dev = scr.DeviceName;
                    int dpiPct = (int)Math.Round(Win32DesktopHelper.GetMonitorDpiScale(scr.Bounds) * 100.0);
                    string label = string.Format("螢幕 {0}{1} ({2}×{3} · {4}%)",
                        i + 1, scr.Primary ? " 主螢幕" : "", scr.Bounds.Width, scr.Bounds.Height, dpiPct);
                    Forms.ToolStripMenuItem mi = new Forms.ToolStripMenuItem(label);
                    mi.Checked = string.Equals(dev, curScreen.DeviceName, StringComparison.OrdinalIgnoreCase);
                    mi.Click += delegate
                    {
                        _mainWindow.SelectMonitor(dev);
                        if (!_mainWindow.IsVisible) _mainWindow.Show();
                    };
                    monitorMenu.DropDownItems.Add(mi);
                }
            };

            menu.Items.Add(toggleVisItem);
            menu.Items.Add(darkModeItem);
            menu.Items.Add(pinTopItem);
            menu.Items.Add(lockItem);
            menu.Items.Add(monitorMenu);
            menu.Items.Add(syncNowItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(settingsItem);
            menu.Items.Add(snapItem);
            menu.Items.Add(startupItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    if (!_mainWindow.IsVisible)
                        _mainWindow.RestoreToDesktop(true);
                    else if (_data.Settings.ClickThroughLocked)
                        _mainWindow.ToggleClickThroughLock();
                    else
                        _mainWindow.Activate();
                }
            };
            _trayIcon.Visible = true;
        }

        private static System.Windows.Controls.Slider FindOpacitySlider(DependencyObject node)
        {
            if (node == null) return null;
            System.Windows.Controls.Slider sl = node as System.Windows.Controls.Slider;
            if (sl != null && Math.Abs(sl.Minimum - 25.0) < 0.01 && Math.Abs(sl.Maximum - 100.0) < 0.01)
                return sl;
            foreach (object child in LogicalTreeHelper.GetChildren(node))
            {
                DependencyObject dep = child as DependencyObject;
                System.Windows.Controls.Slider found = FindOpacitySlider(dep);
                if (found != null) return found;
            }
            return null;
        }

        private static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                    System.IO.File.Delete(path);
            }
            catch { }
        }

        private static int RunSmokeTest()
        {
            string smokePath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "DeskMemoWallpaper_smoke_" + Guid.NewGuid().ToString("N") + ".json");
            DataStore.FilePathOverride = smokePath;
            DataStore.SuppressWrites = false;
            try
            {
                AppData d = DataStore.Load();
                if (d == null || d.Todos == null || d.Events == null || d.Notes == null || d.Settings == null)
                    return 2;

                // Verify round-trip serialization on isolated temp copy
                int origCount = d.Todos.Count;
                int origScCount = d.AppShortcuts.Count;
                TodoItem smokeItem = new TodoItem
                {
                    Title = "__smoke_test_item__",
                    StartDate = "2026-12-01",
                    DueDate = "2026-12-06"
                };
                smokeItem.NormalizeDateRange();
                AppShortcutItem smokeShortcut = new AppShortcutItem
                {
                    Name = "__smoke_shortcut__",
                    TargetPath = @"C:\Windows\explorer.exe",
                    Hotkey = "Ctrl+Alt+9"
                };
                AppData reloaded = null;
                try
                {
                    d.Todos.Add(smokeItem);
                    d.AppShortcuts.Add(smokeShortcut);
                    DataStore.Save(d);
                    reloaded = DataStore.Load();
                    if (reloaded.Todos.Count != origCount + 1)
                        return 3;
                    if (reloaded.AppShortcuts.Count != origScCount + 1)
                        return 12;

                    TodoItem loadedSmoke = null;
                    for (int i = 0; i < reloaded.Todos.Count; i++)
                    {
                        if (reloaded.Todos[i].Title == "__smoke_test_item__")
                        {
                            loadedSmoke = reloaded.Todos[i];
                            break;
                        }
                    }
                    if (loadedSmoke == null || loadedSmoke.StartDate != "2026-12-01" || loadedSmoke.DueDate != "2026-12-06")
                        return 7;
                    if (!loadedSmoke.HasDateRange()
                        || loadedSmoke.CoversDate("2026-11-30")
                        || !loadedSmoke.CoversDate("2026-12-01")
                        || !loadedSmoke.CoversDate("2026-12-03")
                        || !loadedSmoke.CoversDate("2026-12-06")
                        || loadedSmoke.CoversDate("2026-12-07"))
                        return 8;

                    AppShortcutItem loadedSc = null;
                    for (int i = 0; i < reloaded.AppShortcuts.Count; i++)
                    {
                        if (reloaded.AppShortcuts[i].Name == "__smoke_shortcut__")
                        {
                            loadedSc = reloaded.AppShortcuts[i];
                            break;
                        }
                    }
                    if (loadedSc == null || loadedSc.Hotkey != "Ctrl+Alt+9")
                        return 13;
                }
                finally
                {
                    d.Todos.RemoveAll(delegate(TodoItem t) { return t.Title == "__smoke_test_item__"; });
                    d.AppShortcuts.RemoveAll(delegate(AppShortcutItem s) { return s.Name == "__smoke_shortcut__"; });
                    DataStore.Save(d);
                }
                reloaded = DataStore.Load();

                // Personal settings persistence round-trip test
                d.Settings.ShowAppBar = false;
                d.Settings.WallpaperMode = "Transparent";
                d.Settings.CardOpacity = 1.0;
                d.Settings.DarkMode = true;
                DataStore.Save(d);
                reloaded = DataStore.Load();
                if (reloaded.Settings.ShowAppBar
                    || reloaded.Settings.WallpaperMode != "Transparent"
                    || Math.Abs(reloaded.Settings.CardOpacity - 1.0) > 0.001
                    || !reloaded.Settings.DarkMode)
                    return 26;

                // Preview window & SuppressWrites guard test
                AppData previewClone = DataStore.Load();
                previewClone.Settings.WallpaperMode = "PhysicsToy";
                previewClone.Settings.ShowAppBar = true;
                previewClone.Settings.DarkMode = false;
                MainWindow previewWin = new MainWindow(previewClone, true);
                previewWin.Close();
                AppData afterPreview = DataStore.Load();
                if (afterPreview.Settings.ShowAppBar
                    || afterPreview.Settings.WallpaperMode != "Transparent"
                    || !afterPreview.Settings.DarkMode)
                    return 27;

                DataStore.SuppressWrites = true;
                try
                {
                    afterPreview.Settings.ShowAppBar = true;
                    DataStore.Save(afterPreview);
                }
                finally
                {
                    DataStore.SuppressWrites = false;
                }
                AppData afterSuppressed = DataStore.Load();
                if (afterSuppressed.Settings.ShowAppBar)
                    return 27;

                // High-opacity LiquidGlass scaling test
                ThemePalette solidGlass = ThemeManager.BuildPalette(true, 1.0, "LiquidGlass");
                ThemePalette sheerGlass = ThemeManager.BuildPalette(true, 0.40, "LiquidGlass");
                System.Windows.Media.LinearGradientBrush solidBrush = solidGlass.GlassFill as System.Windows.Media.LinearGradientBrush;
                System.Windows.Media.LinearGradientBrush sheerBrush = sheerGlass.GlassFill as System.Windows.Media.LinearGradientBrush;
                if (solidBrush == null || sheerBrush == null
                    || solidBrush.GradientStops.Count < 3 || sheerBrush.GradientStops.Count < 3
                    || solidBrush.GradientStops[2].Color.A < 245
                    || solidGlass.CardBg.Color.A != 255
                    || sheerBrush.GradientStops[2].Color.A > 95)
                    return 28;

                // Opacity slider usability & value mapping check
                AppData sliderTestData = DataStore.Load();
                MainWindow sliderWin = new MainWindow(sliderTestData, true);
                sliderWin.OpenSettingsOverlay();
                sliderWin.UpdateLayout();
                System.Windows.Controls.Slider foundOpSlider = FindOpacitySlider(sliderWin);
                if (foundOpSlider == null || !foundOpSlider.IsMoveToPointEnabled || foundOpSlider.LargeChange > 10.0)
                {
                    sliderWin.Close();
                    return 29;
                }
                foundOpSlider.Value = 70.0;
                sliderWin.Close();
                if (Math.Abs(sliderTestData.Settings.CardOpacity - 0.70) > 0.001)
                    return 29;

                // Desktop restore hotkey & Windows .lnk shortcut check
                uint restoreMods;
                uint restoreVk;
                if (!Win32DesktopHelper.TryParseHotkey("Ctrl+Alt+D", out restoreMods, out restoreVk)
                    || restoreVk != Win32DesktopHelper.VK_D)
                    return 30;
                string tempLnk = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(),
                    "DeskMemoWallpaper_test_" + Guid.NewGuid().ToString("N") + ".lnk");
                try
                {
                    string exeSelf = Process.GetCurrentProcess().MainModule.FileName;
                    if (!Win32DesktopHelper.CreateWindowsShortcut(tempLnk, exeSelf, "Smoke Test"))
                        return 30;

                    string resolvedIconFile;
                    int resolvedIconIdx;
                    string resolvedTargetExe;
                    Win32DesktopHelper.ResolveShortcutIconSource(tempLnk, out resolvedIconFile, out resolvedIconIdx, out resolvedTargetExe);
                    if (string.IsNullOrEmpty(resolvedTargetExe)
                        || !string.Equals(System.IO.Path.GetFullPath(resolvedTargetExe), System.IO.Path.GetFullPath(exeSelf), StringComparison.OrdinalIgnoreCase))
                        return 31;

                    System.Windows.Media.Imaging.BitmapSource extracted = Win32DesktopHelper.ExtractShellIcon(tempLnk);
                    if (extracted == null || extracted.PixelWidth < 32)
                        return 31;
                }
                finally
                {
                    SafeDeleteFile(tempLnk);
                }

                // Z-order desktop layer helper & preview-mode RestoreToDesktop safety checks
                IntPtr topDesktop = Win32DesktopHelper.FindTopmostDesktopLayerWindow();
                Win32DesktopHelper.GetInsertAfterOnDesktopLayer(IntPtr.Zero, IntPtr.Zero);
                if (topDesktop != IntPtr.Zero)
                {
                    if (Win32DesktopHelper.IsDirectlyAboveDesktopLayer(IntPtr.Zero, IntPtr.Zero))
                        return 32;
                }
                AppData zTestData = DataStore.Load();
                MainWindow zTestWin = new MainWindow(zTestData, true);
                zTestWin.RestoreToDesktop(false);
                zTestWin.Close();

                // Custom Liquid-Glass ScrollBar theme check (Code 33)
                ResourceDictionary scrollRes = new ResourceDictionary();
                ThemePalette scrollDark = ThemeManager.BuildPalette(true, 0.85, "LiquidGlass");
                ThemePalette scrollLight = ThemeManager.BuildPalette(false, 0.85, "LiquidGlass");
                ThemeManager.ApplyScrollBarTheme(scrollRes, scrollDark);
                if (!scrollRes.Contains("DeskScrollThemeInstalled")
                    || !(scrollRes["DeskScrollThumbIdle"] is System.Windows.Media.SolidColorBrush))
                    return 33;
                if (scrollRes[typeof(System.Windows.Controls.Primitives.ScrollBar)] == null
                    || scrollRes[typeof(System.Windows.Controls.ScrollViewer)] == null)
                {
                    bool foundSb = false;
                    bool foundSv = false;
                    for (int di = 0; di < scrollRes.MergedDictionaries.Count; di++)
                    {
                        ResourceDictionary md = scrollRes.MergedDictionaries[di];
                        if (md.Contains(typeof(System.Windows.Controls.Primitives.ScrollBar))) foundSb = true;
                        if (md.Contains(typeof(System.Windows.Controls.ScrollViewer))) foundSv = true;
                    }
                    if (!foundSb || !foundSv) return 33;
                }
                ThemeManager.ApplyScrollBarTheme(scrollRes, scrollLight);
                if (!(scrollRes["DeskScrollThumbIdle"] is System.Windows.Media.SolidColorBrush))
                    return 33;

                // NoteZoom normalization, persistence & zoomed preview layout check (Code 34)
                AppData nzBad = new AppData();
                nzBad.Settings.NoteZoom = 0.0;
                DataStore.Normalize(nzBad);
                if (Math.Abs(nzBad.Settings.NoteZoom - 1.0) > 0.001)
                    return 34;

                d.Settings.NoteZoom = 1.5;
                DataStore.Save(d);
                AppData nzReloaded = DataStore.Load();
                if (Math.Abs(nzReloaded.Settings.NoteZoom - 1.5) > 0.001)
                    return 34;
                MainWindow zoomWin = new MainWindow(nzReloaded, true);
                zoomWin.Measure(new System.Windows.Size(1600, 900));
                zoomWin.Arrange(new Rect(0, 0, 1600, 900));
                zoomWin.UpdateLayout();
                zoomWin.Close();
                d.Settings.NoteZoom = 1.0;
                DataStore.Save(d);

                TodoItem revItem = new TodoItem { Title = "rev", StartDate = "2026-12-06", DueDate = "2026-12-01" };
                revItem.NormalizeDateRange();
                if (revItem.StartDate != "2026-12-01" || revItem.DueDate != "2026-12-06")
                    return 9;

                TodoItem eqItem = new TodoItem { Title = "eq", StartDate = "2026-12-01", DueDate = "2026-12-01" };
                eqItem.NormalizeDateRange();
                if (!string.IsNullOrEmpty(eqItem.StartDate) || eqItem.DueDate != "2026-12-01" || eqItem.HasDateRange())
                    return 10;

                DateTime parsedFlex;
                if (!TodoItem.TryParseFlexibleDate("12-6", new DateTime(2026, 12, 1), out parsedFlex)
                    || parsedFlex != new DateTime(2026, 12, 6))
                    return 11;

                uint hkMods;
                uint hkVk;
                if (!Win32DesktopHelper.TryParseHotkey("Ctrl+Alt+1", out hkMods, out hkVk))
                    return 14;
                if (Win32DesktopHelper.TryParseHotkey("InvalidKey", out hkMods, out hkVk))
                    return 15;
                List<DiscoveredApp> discApps = AppBarPanel.DiscoverRecommendedApps(reloaded.AppShortcuts);
                if (discApps == null)
                    return 16;

                ThemePalette dark = ThemeManager.BuildPalette(true, 0.86);
                ThemePalette light = ThemeManager.BuildPalette(false, 0.86);
                if (dark.CardBg == null || light.CardBg == null)
                    return 4;

                // Note Markdown Renderer offline tests
                System.Windows.Controls.StackPanel noteTestSp = new System.Windows.Controls.StackPanel();
                NoteMarkdownRenderer.RenderInto(
                    noteTestSp,
                    "# 大標題\n## 副標題\n**記得喝水**\n==重點== !!紅字!! *斜體* ~~刪除~~ `code`\n> 引言\n- [ ] 買水\n- 項目\n---",
                    dark,
                    null);
                if (noteTestSp.Children.Count != 8)
                    return 23;

                string toggled1 = NoteMarkdownRenderer.ToggleCheckboxAtLine("# 標題\n- [ ] 買水\n- [x] 喝水", 1);
                string toggled2 = NoteMarkdownRenderer.ToggleCheckboxAtLine(toggled1, 2);
                if (!toggled1.Contains("- [x] 買水") || !toggled1.Contains("- [x] 喝水") || !toggled2.Contains("- [ ] 喝水"))
                    return 24;

                if (NoteMarkdownRenderer.BuildGuidePanel(dark, null, null) == null
                    || NoteMarkdownRenderer.GetGuideEntries().Count < 10)
                    return 25;

                MainWindow win = new MainWindow(reloaded, true);
                win.Measure(new System.Windows.Size(1600, 900));
                win.Arrange(new Rect(0, 0, 1600, 900));
                win.UpdateLayout();
                win.Close();

                string physicsReport;
                if (!MinimalPhysicsView.RunPhysicsSelfTest(out physicsReport))
                {
                    Console.Error.WriteLine(physicsReport);
                    return 5;
                }
                Console.WriteLine(physicsReport);

                double dpiScale = Win32DesktopHelper.GetMonitorDpiScale(Forms.Screen.PrimaryScreen);
                if (dpiScale <= 0.5)
                    return 6;

                return 0;
            }
            catch
            {
                return 1;
            }
            finally
            {
                DataStore.FilePathOverride = null;
                DataStore.SuppressWrites = false;
                SafeDeleteFile(smokePath);
                SafeDeleteFile(smokePath + ".bak");
                SafeDeleteFile(smokePath + ".tmp");
            }
        }

        private static int RunRenderPreview(string outPngPath, bool lightMode)
        {
            try
            {
                AppData d = DataStore.Load();
                DataStore.SuppressWrites = true;
                d.Settings.WallpaperMode = "PhysicsToy";
                d.Settings.UiStyle = "LiquidGlass";
                d.Settings.BorderlessStyle = false;
                d.Settings.DarkMode = !lightMode;
                d.Settings.ShowAppBar = true;
                if (d.AppShortcuts == null || d.AppShortcuts.Count == 0)
                {
                    AppBarPanel.AutoPopulateStarterApps(d, 6);
                }
                MainWindow win = new MainWindow(d, true);
                win.Left = 0;
                win.Top = 0;
                win.Width = 1600;
                win.Height = 900;
                win.AllowsTransparency = false;
                win.WindowStyle = WindowStyle.None;
                win.ShowInTaskbar = false;
                win.Opacity = 0.01;
                win.Show();
                win.UpdateLayout();

                System.Windows.Media.Imaging.RenderTargetBitmap rtb =
                    new System.Windows.Media.Imaging.RenderTargetBitmap(
                        1600, 900, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                System.Windows.UIElement root = win.Content as System.Windows.UIElement;
                if (root != null)
                {
                    root.Measure(new System.Windows.Size(1600, 900));
                    root.Arrange(new Rect(0, 0, 1600, 900));
                    root.UpdateLayout();
                    win.RefreshPreviewVisuals();
                    root.UpdateLayout();
                    rtb.Render(root);
                }

                System.Windows.Media.Imaging.PngBitmapEncoder encoder =
                    new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (System.IO.FileStream fs = System.IO.File.Create(outPngPath))
                {
                    encoder.Save(fs);
                }
                win.Close();
                return 0;
            }
            catch
            {
                return 1;
            }
            finally
            {
                DataStore.SuppressWrites = false;
            }
        }

        private static int RunRenderDemoPreview(string outPngPath, bool lightMode)
        {
            DataStore.SuppressWrites = true;
            try
            {
                string outDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(outPngPath));
                if (!string.IsNullOrEmpty(outDir) && !System.IO.Directory.Exists(outDir))
                    System.IO.Directory.CreateDirectory(outDir);

                AppData d = DataStore.CreateDefaultData();
                d.Settings.WallpaperMode = "PhysicsToy";
                d.Settings.UiStyle = "LiquidGlass";
                d.Settings.BorderlessStyle = false;
                d.Settings.DarkMode = !lightMode;
                d.Settings.CardOpacity = 0.88;
                d.Settings.ShowAppBar = true;
                AppBarPanel.AutoPopulateStarterApps(d, 10);
                d.AppShortcuts.RemoveAll(delegate(AppShortcutItem sc)
                {
                    return sc != null && sc.Name != null
                        && sc.Name.IndexOf("T3 Code", StringComparison.OrdinalIgnoreCase) >= 0;
                });
                if (d.AppShortcuts.Count > 6)
                    d.AppShortcuts.RemoveRange(6, d.AppShortcuts.Count - 6);

                MainWindow win = new MainWindow(d, true);
                win.Left = 0;
                win.Top = 0;
                win.Width = 1600;
                win.Height = 900;
                win.AllowsTransparency = false;
                win.WindowStyle = WindowStyle.None;
                win.ShowInTaskbar = false;
                win.Opacity = 0.01;
                win.Show();
                win.UpdateLayout();

                System.Windows.Media.Imaging.RenderTargetBitmap rtb =
                    new System.Windows.Media.Imaging.RenderTargetBitmap(
                        1600, 900, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                System.Windows.UIElement root = win.Content as System.Windows.UIElement;
                if (root != null)
                {
                    root.Measure(new System.Windows.Size(1600, 900));
                    root.Arrange(new Rect(0, 0, 1600, 900));
                    root.UpdateLayout();
                    win.RefreshPreviewVisuals();
                    root.UpdateLayout();
                    rtb.Render(root);
                }

                System.Windows.Media.Imaging.PngBitmapEncoder encoder =
                    new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (System.IO.FileStream fs = System.IO.File.Create(outPngPath))
                {
                    encoder.Save(fs);
                }
                win.Close();
                return 0;
            }
            catch
            {
                return 1;
            }
            finally
            {
                DataStore.SuppressWrites = false;
            }
        }

        private static int RunUninstall()
        {
            MessageBoxResult confirm = MessageBox.Show(
                "確定要解除安裝 DeskMemoWallpaper 嗎？",
                "解除安裝 DeskMemoWallpaper",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return 0;

            MessageBoxResult deleteDataRes = MessageBox.Show(
                "是否同時刪除本機的待辦、記事與設定資料？\n（選「否」可保留資料供日後重裝使用）",
                "保留或刪除個人資料",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            int myPid = Process.GetCurrentProcess().Id;
            Process[] others = Process.GetProcessesByName("DeskMemoWallpaper");
            for (int i = 0; i < others.Length; i++)
            {
                try
                {
                    if (others[i].Id != myPid)
                    {
                        others[i].Kill();
                        others[i].WaitForExit(2000);
                    }
                }
                catch { }
            }

            Win32DesktopHelper.SetStartupEnabled(false, "");
            Win32DesktopHelper.RemoveDesktopAndStartMenuShortcuts();
            Win32DesktopHelper.UnregisterUninstallEntry();

            if (deleteDataRes == MessageBoxResult.Yes)
            {
                try
                {
                    if (System.IO.Directory.Exists(DataStore.DataDirectory))
                        System.IO.Directory.Delete(DataStore.DataDirectory, true);
                }
                catch { }
            }

            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                string exeDir = System.IO.Path.GetDirectoryName(exePath) ?? "";
                string expectedInstallDir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Programs\DeskMemoWallpaper");
                if (string.Equals(
                    System.IO.Path.GetFullPath(exeDir).TrimEnd('\\'),
                    System.IO.Path.GetFullPath(expectedInstallDir).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase))
                {
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c timeout /t 2 >nul & rmdir /s /q \"" + exeDir + "\"");
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }
            }
            catch { }

            MessageBox.Show("DeskMemoWallpaper 已解除安裝完成。", "DeskMemoWallpaper", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
    }
}
