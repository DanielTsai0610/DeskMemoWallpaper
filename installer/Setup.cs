using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace DeskMemoWallpaperSetup
{
    public static class SetupProgram
    {
        private const string AppVersion = "1.0.0";
        private const string ExeResourceName = "DeskMemoWallpaper.exe";
        private const string ConfigResourceName = "DeskMemoWallpaper.exe.config";
        private const string StartupRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DeskMemoWallpaper";

        private static string InstallDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Programs\DeskMemoWallpaper");
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--verify-resources")
            {
                return VerifyEmbeddedResources() ? 0 : 1;
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            Window win = BuildInstallerWindow();
            app.MainWindow = win;
            win.Show();
            return app.Run();
        }

        private static bool VerifyEmbeddedResources()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s1 = asm.GetManifestResourceStream(ExeResourceName))
            using (Stream s2 = asm.GetManifestResourceStream(ConfigResourceName))
            {
                return s1 != null && s1.Length > 10000 && s2 != null && s2.Length > 50;
            }
        }

        private static Brush FreezeColor(byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Button CreateStyledButton(string text, Brush bg, Brush fg, double fontSize, Thickness padding)
        {
            Button btn = new Button
            {
                Content = text,
                Background = bg,
                Foreground = fg,
                FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft JhengHei UI, Segoe UI"),
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Padding = padding,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
            tpl.Triggers.Add(hover);
            tpl.Seal();
            btn.Template = tpl;
            return btn;
        }

        private static Window BuildInstallerWindow()
        {
            Brush winBg = FreezeColor(24, 26, 34);
            Brush cardBg = FreezeColor(34, 37, 48);
            Brush cardBorder = FreezeColor(58, 63, 78);
            Brush textPrimary = FreezeColor(245, 246, 250);
            Brush textSecondary = FreezeColor(175, 181, 196);
            Brush accentBlue = FreezeColor(10, 132, 255);
            Brush pillBg = FreezeColor(52, 56, 70);
            Brush dangerRed = FreezeColor(255, 69, 58);
            FontFamily uiFont = new FontFamily("Segoe UI Variable Text, Microsoft JhengHei UI, Segoe UI");

            Window win = new Window
            {
                Title = "DeskMemoWallpaper 安裝程式 (Setup v" + AppVersion + ")",
                Width = 480,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = winBg
            };

            StackPanel root = new StackPanel { Margin = new Thickness(24, 22, 24, 22) };

            root.Children.Add(new TextBlock
            {
                Text = "DeskMemoWallpaper",
                FontFamily = new FontFamily("Segoe UI Variable Display, Microsoft JhengHei UI, Segoe UI"),
                FontSize = 23,
                FontWeight = FontWeights.Bold,
                Foreground = textPrimary
            });
            root.Children.Add(new TextBlock
            {
                Text = "Windows 互動桌面記事桌布 v" + AppVersion + " · 一鍵安裝即用（無須管理員權限）",
                FontFamily = uiFont,
                FontSize = 12,
                Foreground = textSecondary,
                Margin = new Thickness(0, 4, 0, 16)
            });

            Border infoCard = new Border
            {
                Background = cardBg,
                BorderBrush = cardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel infoSp = new StackPanel();
            infoSp.Children.Add(new TextBlock
            {
                Text = "包含功能：",
                FontFamily = uiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            });
            infoSp.Children.Add(new TextBlock
            {
                Text = "• 3D 互動物理積木／地形聲波／透明原生桌布\n• 待辦清單（支援跨日區間）＋ 富文本隨手記事＋ iOS 月曆\n• 底部自訂程式列 (App Bar) ＋ GitHub Gist 手機 PWA 同步\n• 快捷鍵：Ctrl+Alt+D 叫回桌面 · Ctrl+Alt+L 鎖定／解鎖",
                FontFamily = uiFont,
                FontSize = 11.5,
                LineHeight = 18,
                Foreground = textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });
            infoSp.Children.Add(new TextBlock
            {
                Text = "安裝路徑：" + InstallDirectory,
                FontFamily = uiFont,
                FontSize = 11,
                Foreground = textSecondary,
                TextWrapping = TextWrapping.Wrap
            });
            infoCard.Child = infoSp;
            root.Children.Add(infoCard);

            CheckBox shortcutChk = new CheckBox
            {
                Content = "建立桌面與開始功能表捷徑（Desktop & Start Menu Shortcuts）",
                IsChecked = true,
                Foreground = textPrimary,
                FontFamily = uiFont,
                FontSize = 12,
                Margin = new Thickness(2, 0, 0, 8)
            };
            CheckBox startupChk = new CheckBox
            {
                Content = "開機時自動啟動（Start automatically with Windows）",
                IsChecked = true,
                Foreground = textPrimary,
                FontFamily = uiFont,
                FontSize = 12,
                Margin = new Thickness(2, 0, 0, 14)
            };
            root.Children.Add(shortcutChk);
            root.Children.Add(startupChk);

            TextBlock statusText = new TextBlock
            {
                Text = "準備就緒，點擊下方按鈕立即安裝並啟動。",
                FontFamily = uiFont,
                FontSize = 11.5,
                Foreground = textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 0, 14)
            };
            root.Children.Add(statusText);

            Grid btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button installBtn = CreateStyledButton(
                "✨ 一鍵安裝並啟動 (Install & Launch)",
                accentBlue, Brushes.White, 13, new Thickness(16, 10, 16, 10));
            Grid.SetColumn(installBtn, 0);
            btnRow.Children.Add(installBtn);

            string installedExe = Path.Combine(InstallDirectory, "DeskMemoWallpaper.exe");
            bool alreadyInstalled = File.Exists(installedExe);

            Button uninstallBtn = CreateStyledButton(
                "🗑 解除安裝",
                pillBg, dangerRed, 12, new Thickness(12, 10, 12, 10));
            uninstallBtn.Margin = new Thickness(10, 0, 0, 0);
            uninstallBtn.Visibility = alreadyInstalled ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumn(uninstallBtn, 1);
            btnRow.Children.Add(uninstallBtn);

            root.Children.Add(btnRow);
            win.Content = root;

            uninstallBtn.Click += delegate
            {
                if (File.Exists(installedExe))
                {
                    try
                    {
                        Process.Start(installedExe, "--uninstall");
                        win.Close();
                    }
                    catch (Exception ex)
                    {
                        statusText.Text = "啟動解除安裝失敗：" + ex.Message;
                    }
                }
            };

            installBtn.Click += delegate
            {
                bool makeShortcuts = shortcutChk.IsChecked == true;
                bool makeStartup = startupChk.IsChecked == true;
                installBtn.IsEnabled = false;
                uninstallBtn.IsEnabled = false;
                statusText.Text = "正在安裝 DeskMemoWallpaper...";

                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        InstallNow(makeShortcuts, makeStartup);
                        win.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            statusText.Text = "✓ 安裝完成！已啟動 DeskMemoWallpaper。";
                            win.Close();
                        }));
                    }
                    catch (Exception ex)
                    {
                        win.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            installBtn.IsEnabled = true;
                            uninstallBtn.IsEnabled = true;
                            statusText.Text = "安裝失敗：" + ex.Message;
                        }));
                    }
                });
            };

            return win;
        }

        private static void InstallNow(bool createShortcuts, bool enableStartup)
        {
            Process[] running = Process.GetProcessesByName("DeskMemoWallpaper");
            for (int i = 0; i < running.Length; i++)
            {
                try
                {
                    running[i].Kill();
                    running[i].WaitForExit(2000);
                }
                catch { }
            }
            Thread.Sleep(250);

            string installDir = InstallDirectory;
            if (!Directory.Exists(installDir))
                Directory.CreateDirectory(installDir);

            string exePath = Path.Combine(installDir, "DeskMemoWallpaper.exe");
            string cfgPath = Path.Combine(installDir, "DeskMemoWallpaper.exe.config");

            ExtractResourceToFile(ExeResourceName, exePath);
            ExtractResourceToFile(ConfigResourceName, cfgPath);

            RegisterUninstallEntry(installDir, exePath);
            SetStartup(enableStartup, exePath);

            if (createShortcuts)
            {
                try
                {
                    Process pShort = Process.Start(new ProcessStartInfo(exePath, "--install-shortcuts")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    if (pShort != null)
                        pShort.WaitForExit(5000);
                }
                catch { }
            }

            Process.Start("explorer.exe", "\"" + exePath + "\"");
        }

        private static void ExtractResourceToFile(string resourceName, string targetPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream src = asm.GetManifestResourceStream(resourceName))
            {
                if (src == null)
                    throw new InvalidOperationException("找不到內嵌安裝資源：" + resourceName);

                using (FileStream fs = File.Create(targetPath))
                {
                    byte[] buffer = new byte[32768];
                    int read;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fs.Write(buffer, 0, read);
                    }
                }
            }
        }

        private static void RegisterUninstallEntry(string installDir, string exePath)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                if (key == null) return;
                key.SetValue("DisplayName", "DeskMemoWallpaper");
                key.SetValue("DisplayVersion", AppVersion);
                key.SetValue("Publisher", "DanielTsai0610");
                key.SetValue("DisplayIcon", exePath + ",0");
                key.SetValue("InstallLocation", installDir);
                key.SetValue("UninstallString", "\"" + exePath + "\" --uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void SetStartup(bool enable, string exePath)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, true))
            {
                if (key == null) return;
                if (enable)
                    key.SetValue("DeskMemoWallpaper", "\"" + exePath + "\"");
                else if (key.GetValue("DeskMemoWallpaper") != null)
                    key.DeleteValue("DeskMemoWallpaper", false);
            }
        }
    }
}
