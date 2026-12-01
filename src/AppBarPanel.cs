using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DeskMemoWallpaper
{
    public class DiscoveredApp
    {
        public string Name { get; set; }
        public string TargetPath { get; set; }
        public string CategoryTag { get; set; }
        public string Keywords { get; set; }
        public int Score { get; set; }
        public bool AlreadyAdded { get; set; }
    }

    public class AppBarPanel : Border
    {
        private readonly AppData _data;
        private readonly Action _saveCallback;
        private readonly Action _hotkeysChangedCallback;
        private readonly Action _pulseCallback;
        private ThemePalette _palette;

        private readonly Grid _rootGrid;
        private readonly ScrollViewer _scrollViewer;
        private readonly StackPanel _itemsPanel;
        private readonly Border _divider;
        private readonly Button _addBtn;
        private readonly Button _aiAutoBtn;

        private readonly Dictionary<string, BitmapSource> _iconCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        private static readonly string[] ImageExtensions = new string[] { ".png", ".jpg", ".jpeg", ".ico", ".bmp", ".webp" };
        private static readonly string[] IgnoreShortcutWords = new string[]
        {
            "uninstall", "remove", "help", "readme", "manual", "updater", "setup",
            "installer", "license", "release notes", "troubleshoot", "deskmemo", "網站", "解除安裝", "說明"
        };

        private sealed class AppCategoryRule
        {
            public string[] Tokens;
            public string Tag;
            public string Keywords;
            public int Bonus;
        }

        private static readonly AppCategoryRule[] CategoryRules = new AppCategoryRule[]
        {
            new AppCategoryRule
            {
                Tokens = new string[] { "chrome", "edge", "firefox", "brave", "opera", "arc", "vivaldi" },
                Tag = "瀏覽器",
                Keywords = "browser web internet 網頁 瀏覽器 上網",
                Bonus = 45
            },
            new AppCategoryRule
            {
                Tokens = new string[] { "t3 code", "cursor", "visual studio", "vscode", "code", "github", "terminal", "powershell", "git", "python", "roblox studio", "blender", "unity", "android studio", "pycharm", "idea" },
                Tag = "開發 / AI",
                Keywords = "dev code ai ide terminal programming 寫程式 開發",
                Bonus = 42
            },
            new AppCategoryRule
            {
                Tokens = new string[] { "discord", "wechat", "line", "telegram", "slack", "teams", "zoom", "whatsapp", "qq" },
                Tag = "通訊社交",
                Keywords = "chat social message talk 通訊 聊天 訊息",
                Bonus = 40
            },
            new AppCategoryRule
            {
                Tokens = new string[] { "explorer", "檔案總管", "notepad", "記事本", "calculator", "小算盤", "snipping", "paint" },
                Tag = "系統工具",
                Keywords = "system tool files utility 系統 工具 檔案",
                Bonus = 35
            },
            new AppCategoryRule
            {
                Tokens = new string[] { "notion", "obsidian", "onenote", "word", "excel", "powerpoint", "figma", "canva", "office" },
                Tag = "筆記 / 效率",
                Keywords = "notes office work docs 筆記 文書 效率",
                Bonus = 35
            },
            new AppCategoryRule
            {
                Tokens = new string[] { "spotify", "vlc", "steam", "epic", "obs", "music", "itunes", "foobar" },
                Tag = "影音 / 遊戲",
                Keywords = "media game music video audio 影音 遊戲 音樂",
                Bonus = 30
            }
        };

        public AppBarPanel(
            AppData data,
            ThemePalette palette,
            Action saveCallback,
            Action hotkeysChangedCallback,
            Action pulseCallback)
        {
            _data = data;
            _palette = palette;
            _saveCallback = saveCallback;
            _hotkeysChangedCallback = hotkeysChangedCallback;
            _pulseCallback = pulseCallback;

            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Bottom;
            Margin = new Thickness(12, 0, 12, 22);
            AllowDrop = true;
            DragOver += OnBarDragOver;
            Drop += OnBarDrop;

            _rootGrid = new Grid();
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _scrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.HorizontalOnly
            };
            _scrollViewer.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                if (_scrollViewer.ScrollableWidth > 0)
                {
                    _scrollViewer.ScrollToHorizontalOffset(_scrollViewer.HorizontalOffset - e.Delta * 0.5);
                    e.Handled = true;
                }
            };

            _itemsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _scrollViewer.Content = _itemsPanel;
            Grid.SetColumn(_scrollViewer, 0);

            _divider = new Border
            {
                Width = 1,
                Height = 34,
                Margin = new Thickness(7, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_divider, 1);

            StackPanel actionCol = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _addBtn = ThemeManager.CreateFlatButton("＋", Brushes.Transparent, Brushes.White, 14, new Thickness(8, 6, 8, 6), 11);
            _addBtn.FontWeight = FontWeights.Bold;
            _addBtn.ToolTip = "新增自訂捷徑（可選自訂圖片與快捷鍵，亦可直接拖曳捷徑至此）";
            _addBtn.Margin = new Thickness(0, 0, 5, 0);
            _addBtn.Click += delegate { ShowShortcutEditorDialog(null); };

            _aiAutoBtn = ThemeManager.CreateFlatButton("✨", Brushes.Transparent, Brushes.White, 13.5, new Thickness(8, 6, 8, 6), 11);
            _aiAutoBtn.ToolTip = "AI 智慧掃描並自動新增常用程式（或請 AI 幫你自動加入）";
            _aiAutoBtn.Click += delegate { ShowAiAutoAddDialog(); };

            actionCol.Children.Add(_addBtn);
            actionCol.Children.Add(_aiAutoBtn);
            Grid.SetColumn(actionCol, 2);

            _rootGrid.Children.Add(_scrollViewer);
            _rootGrid.Children.Add(_divider);
            _rootGrid.Children.Add(actionCol);
            Child = _rootGrid;

            ApplyTheme(palette);
        }

        public void ApplyTheme(ThemePalette p)
        {
            if (p == null) return;
            _palette = p;
            bool bl = p.Borderless;
            bool lg = p.IsLiquidGlass;

            if (!lg)
                ThemeManager.ClearInnerGlassBevel(this);

            if (lg)
            {
                ThemeManager.ApplyLiquidGlass(this, p, 22, new Thickness(12, 8, 10, 8), false);
            }
            else if (bl)
            {
                Background = p.PillBg;
                BorderBrush = p.Hairline;
                BorderThickness = new Thickness(1);
                CornerRadius = new CornerRadius(18);
                Padding = new Thickness(12, 8, 10, 8);
                Effect = null;
            }
            else
            {
                Background = p.CardBg;
                BorderBrush = p.CardBorder;
                BorderThickness = new Thickness(1);
                CornerRadius = new CornerRadius(20);
                Padding = new Thickness(12, 8, 10, 8);
                Effect = ThemeManager.CreateCardShadow();
            }

            _divider.Background = p.Divider;
            _addBtn.Background = p.PillBg;
            _addBtn.Foreground = p.TextPrimary;
            _aiAutoBtn.Background = bl ? p.PillActiveBg : p.IosBlue;
            _aiAutoBtn.Foreground = bl ? p.PillActiveText : Brushes.White;

            RefreshIcons();
        }

        public void ClearIconCache()
        {
            _iconCache.Clear();
        }

        public void RefreshIcons()
        {
            if (_palette == null) return;
            _itemsPanel.Children.Clear();

            if (_data.AppShortcuts.Count == 0)
            {
                TextBlock empty = new TextBlock
                {
                    Text = "拖曳程式到此，或點 ＋ / ✨ 加入捷徑",
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = 11.5,
                    Foreground = _palette.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 4, 0)
                };
                _itemsPanel.Children.Add(empty);
                return;
            }

            for (int i = 0; i < _data.AppShortcuts.Count; i++)
            {
                AppShortcutItem item = _data.AppShortcuts[i];
                _itemsPanel.Children.Add(CreateShortcutTile(item, i));
            }
        }

        private UIElement CreateShortcutTile(AppShortcutItem item, int index)
        {
            StackPanel tile = new StackPanel
            {
                Width = 58,
                Margin = new Thickness(3, 0, 3, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                AllowDrop = true
            };

            string tip = item.Name;
            if (!string.IsNullOrEmpty(item.Hotkey))
                tip += string.Format("  [{0}]", item.Hotkey);
            tip += "\n左鍵開啟 · 右鍵編輯 / 更換圖片 / 設定快捷鍵";
            tile.ToolTip = tip;

            Border iconBox = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(11),
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                BorderThickness = new Thickness(0),
                BorderBrush = Brushes.Transparent
            };
            ScaleTransform liftScale = new ScaleTransform(1.0, 1.0);
            iconBox.RenderTransform = liftScale;

            PopulateIconVisual(iconBox, item, 38);

            // Subtle corner hotkey badge
            Border hotkeyBadgeHost = null;
            if (!string.IsNullOrEmpty(item.Hotkey))
            {
                string shortKey = GetShortHotkeyTag(item.Hotkey);
                Border hkBadge = new Border
                {
                    Background = _palette.IosBlue,
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(3, 0, 3, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -3, -2),
                    Child = new TextBlock
                    {
                        Text = shortKey,
                        Foreground = Brushes.White,
                        FontFamily = ThemeManager.PrimaryFont,
                        FontSize = 8,
                        FontWeight = FontWeights.Bold
                    }
                };
                hotkeyBadgeHost = new Border
                {
                    Width = 38,
                    Height = 38,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid g = new Grid();
                g.Children.Add(iconBox);
                g.Children.Add(hkBadge);
                hotkeyBadgeHost.Child = g;
            }

            TextBlock nameLabel = new TextBlock
            {
                Text = string.IsNullOrEmpty(item.Name) ? "App" : item.Name,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 10,
                Foreground = _palette.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 56,
                Margin = new Thickness(0, 4, 0, 0)
            };

            tile.Children.Add(hotkeyBadgeHost != null ? (UIElement)hotkeyBadgeHost : iconBox);
            tile.Children.Add(nameLabel);

            tile.MouseEnter += delegate
            {
                liftScale.ScaleX = 1.10;
                liftScale.ScaleY = 1.10;
                nameLabel.Foreground = _palette.TextPrimary;
            };
            tile.MouseLeave += delegate
            {
                liftScale.ScaleX = 1.0;
                liftScale.ScaleY = 1.0;
                nameLabel.Foreground = _palette.TextSecondary;
            };

            AppShortcutItem captured = item;
            int capturedIndex = index;

            tile.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                LaunchShortcut(captured);
                if (_pulseCallback != null) _pulseCallback();
                e.Handled = true;
            };

            tile.DragOver += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            tile.Drop += delegate(object s, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                if (IsImageFile(files[0]))
                {
                    captured.CustomIconPath = files[0];
                    _saveCallback();
                    RefreshIcons();
                    e.Handled = true;
                }
            };

            ContextMenu menu = new ContextMenu();
            MenuItem openMi = new MenuItem { Header = "▶ 開啟" };
            openMi.Click += delegate { LaunchShortcut(captured); };

            MenuItem editMi = new MenuItem { Header = "✎ 編輯名稱 / 自訂圖片 / 快捷鍵..." };
            editMi.Click += delegate { ShowShortcutEditorDialog(captured); };

            MenuItem moveLeftMi = new MenuItem { Header = "⬅ 向左移動", IsEnabled = capturedIndex > 0 };
            moveLeftMi.Click += delegate
            {
                if (capturedIndex > 0 && capturedIndex < _data.AppShortcuts.Count)
                {
                    _data.AppShortcuts.RemoveAt(capturedIndex);
                    _data.AppShortcuts.Insert(capturedIndex - 1, captured);
                    _saveCallback();
                    if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                    RefreshIcons();
                }
            };

            MenuItem moveRightMi = new MenuItem { Header = "➡ 向右移動", IsEnabled = capturedIndex < _data.AppShortcuts.Count - 1 };
            moveRightMi.Click += delegate
            {
                if (capturedIndex >= 0 && capturedIndex < _data.AppShortcuts.Count - 1)
                {
                    _data.AppShortcuts.RemoveAt(capturedIndex);
                    _data.AppShortcuts.Insert(capturedIndex + 1, captured);
                    _saveCallback();
                    if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                    RefreshIcons();
                }
            };

            MenuItem delMi = new MenuItem { Header = "🗑 移除此捷徑" };
            delMi.Click += delegate
            {
                _data.AppShortcuts.Remove(captured);
                _saveCallback();
                if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                RefreshIcons();
            };

            menu.Items.Add(openMi);
            menu.Items.Add(editMi);
            menu.Items.Add(new Separator());
            menu.Items.Add(moveLeftMi);
            menu.Items.Add(moveRightMi);
            menu.Items.Add(new Separator());
            menu.Items.Add(delMi);
            tile.ContextMenu = menu;

            return tile;
        }

        private void PopulateIconVisual(Border iconBox, AppShortcutItem item, double boxSize)
        {
            iconBox.Child = null;
            iconBox.Background = Brushes.Transparent;

            BitmapSource bmp = ResolveIconBitmap(item);
            if (bmp != null)
            {
                if (!string.IsNullOrEmpty(item.CustomIconPath))
                {
                    ImageBrush ib = new ImageBrush(bmp);
                    ib.Stretch = Stretch.UniformToFill;
                    ib.Freeze();
                    iconBox.Background = ib;
                }
                else
                {
                    System.Windows.Controls.Image img = new System.Windows.Controls.Image
                    {
                        Source = bmp,
                        Width = boxSize,
                        Height = boxSize,
                        Stretch = Stretch.Uniform,
                        SnapsToDevicePixels = true
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    iconBox.Child = img;
                }
                return;
            }

            if (!string.IsNullOrEmpty(item.IconEmoji))
            {
                iconBox.Background = _palette != null ? _palette.PillBg : Brushes.Transparent;
                iconBox.Child = new TextBlock
                {
                    Text = item.IconEmoji,
                    FontSize = Math.Round(boxSize * 0.52),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                return;
            }

            string fallback = IsWebUrl(item.TargetPath)
                ? "🌐"
                : (!string.IsNullOrEmpty(item.Name) ? item.Name.Substring(0, 1).ToUpperInvariant() : "★");
            iconBox.Background = (_palette != null) ? _palette.CardSubBg : Brushes.SlateGray;
            iconBox.Child = new TextBlock
            {
                Text = fallback,
                FontFamily = ThemeManager.DisplayFont,
                FontSize = IsWebUrl(item.TargetPath) ? 18 : 16,
                FontWeight = FontWeights.Bold,
                Foreground = _palette != null ? _palette.TextPrimary : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private BitmapSource ResolveIconBitmap(AppShortcutItem item)
        {
            if (item == null) return null;

            if (!string.IsNullOrEmpty(item.CustomIconPath) && File.Exists(item.CustomIconPath))
            {
                string imgKey = "img:" + item.CustomIconPath;
                BitmapSource cachedImg;
                if (_iconCache.TryGetValue(imgKey, out cachedImg))
                    return cachedImg;

                try
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(item.CustomIconPath, UriKind.Absolute);
                    bi.DecodePixelWidth = 64;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    _iconCache[imgKey] = bi;
                    return bi;
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(item.IconEmoji))
                return null;

            if (!string.IsNullOrEmpty(item.TargetPath) && !IsWebUrl(item.TargetPath))
            {
                string exeKey = "exe:" + item.TargetPath;
                BitmapSource cachedExe;
                if (_iconCache.TryGetValue(exeKey, out cachedExe))
                    return cachedExe;

                BitmapSource extracted = Win32DesktopHelper.ExtractShellIcon(item.TargetPath);
                if (extracted != null)
                {
                    _iconCache[exeKey] = extracted;
                    return extracted;
                }
            }
            return null;
        }

        private static string GetShortHotkeyTag(string hotkey)
        {
            if (string.IsNullOrEmpty(hotkey)) return "";
            string[] parts = hotkey.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[parts.Length - 1].Trim().ToUpperInvariant() : "";
        }

        private void OnBarDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void OnBarDrop(object sender, DragEventArgs e)
        {
            if (e.Handled) return;
            bool added = false;

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null)
                {
                    for (int i = 0; i < paths.Length; i++)
                    {
                        string p = paths[i];
                        if (string.IsNullOrWhiteSpace(p) || IsImageFile(p)) continue;
                        string name = Directory.Exists(p)
                            ? Path.GetFileName(p.TrimEnd('\\', '/'))
                            : Path.GetFileNameWithoutExtension(p);
                        if (string.IsNullOrEmpty(name)) name = p;
                        _data.AppShortcuts.Add(new AppShortcutItem
                        {
                            Name = name,
                            TargetPath = p
                        });
                        added = true;
                    }
                }
            }
            else if (e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                string txt = (e.Data.GetData(DataFormats.UnicodeText) as string ?? "").Trim();
                if (IsWebUrl(txt))
                {
                    _data.AppShortcuts.Add(new AppShortcutItem
                    {
                        Name = GuessWebName(txt),
                        TargetPath = txt
                    });
                    added = true;
                }
            }

            if (added)
            {
                _saveCallback();
                if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                RefreshIcons();
                if (_pulseCallback != null) _pulseCallback();
                e.Handled = true;
            }
        }

        private static bool IsImageFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            for (int i = 0; i < ImageExtensions.Length; i++)
            {
                if (ImageExtensions[i] == ext) return true;
            }
            return false;
        }

        private static bool IsWebUrl(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string lower = path.Trim().ToLowerInvariant();
            return lower.StartsWith("http://") || lower.StartsWith("https://");
        }

        private static string GuessWebName(string url)
        {
            try
            {
                Uri u = new Uri(url);
                string host = u.Host;
                if (host.StartsWith("www.")) host = host.Substring(4);
                int dot = host.IndexOf('.');
                return dot > 0 ? host.Substring(0, dot) : host;
            }
            catch
            {
                return "網頁捷徑";
            }
        }

        public static void LaunchShortcut(AppShortcutItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.TargetPath)) return;
            try
            {
                string target = item.TargetPath.Trim();
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = target,
                    Arguments = item.Arguments ?? "",
                    UseShellExecute = true
                };
                if (!IsWebUrl(target) && File.Exists(target))
                {
                    string dir = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        psi.WorkingDirectory = dir;
                }
                Process.Start(psi);
            }
            catch { }
        }

        private void ShowShortcutEditorDialog(AppShortcutItem existing)
        {
            if (_palette == null) return;
            bool isNew = (existing == null);
            AppShortcutItem draft = new AppShortcutItem();
            if (!isNew)
            {
                draft.Id = existing.Id;
                draft.Name = existing.Name;
                draft.TargetPath = existing.TargetPath;
                draft.Arguments = existing.Arguments;
                draft.CustomIconPath = existing.CustomIconPath;
                draft.IconEmoji = existing.IconEmoji;
                draft.Hotkey = existing.Hotkey;
                draft.AutoAdded = existing.AutoAdded;
            }

            Brush dlgBg = ThemeManager.Freeze(_palette.IsDark ? Color.FromRgb(30, 33, 42) : Color.FromRgb(246, 247, 251));
            Brush boxBg = ThemeManager.Freeze(_palette.IsDark ? Color.FromRgb(46, 50, 64) : Colors.White);
            Brush boxBorder = _palette.IsDark ? _palette.InputBorder : _palette.Divider;

            Window dlg = new Window
            {
                Title = isNew ? "新增自訂應用程式 / 捷徑" : "編輯應用程式捷徑",
                Width = 430,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowStyle = WindowStyle.ToolWindow,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                Background = dlgBg
            };

            StackPanel sp = new StackPanel { Margin = new Thickness(18) };

            TextBox nameBox = CreateModalInput(draft.Name, boxBg, boxBorder, "顯示名稱，例如 Chrome、Discord、工作資料夾");
            TextBox targetBox = CreateModalInput(draft.TargetPath, boxBg, boxBorder, "程式路徑 (.exe/.lnk)、資料夾或網址 https://...");
            TextBox argsBox = CreateModalInput(draft.Arguments, boxBg, boxBorder, "選填參數，例如 --incognito");
            TextBox emojiBox = CreateModalInput(draft.IconEmoji, boxBg, boxBorder, "選填 Emoji（無自訂圖時使用）");
            emojiBox.Width = 76;
            emojiBox.TextAlignment = TextAlignment.Center;

            TextBox hotkeyBox = CreateModalInput(draft.Hotkey, boxBg, boxBorder, "點擊後按下快捷鍵（如 Ctrl+Alt+1）");
            hotkeyBox.IsReadOnly = true;

            Border previewBox = new Border
            {
                Width = 44,
                Height = 44,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(0),
                BorderBrush = Brushes.Transparent,
                Margin = new Thickness(0, 0, 10, 0)
            };

            Action refreshPreview = delegate
            {
                draft.Name = (nameBox.Text ?? "").Trim();
                draft.TargetPath = (targetBox.Text ?? "").Trim();
                draft.IconEmoji = (emojiBox.Text ?? "").Trim();
                PopulateIconVisual(previewBox, draft, 44);
            };

            sp.Children.Add(MakeModalLabel("顯示名稱"));
            sp.Children.Add(nameBox);

            sp.Children.Add(MakeModalLabel("目標程式 / 網址 / 資料夾"));
            sp.Children.Add(targetBox);

            StackPanel browseRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
            Button browseFileBtn = ThemeManager.CreateFlatButton("📂 選擇檔案 / 程式...", _palette.PillBg, _palette.TextPrimary, 11.5, new Thickness(10, 5, 10, 5), 8);
            browseFileBtn.Margin = new Thickness(0, 0, 6, 0);
            browseFileBtn.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "選擇程式或捷徑",
                    Filter = "程式與捷徑 (*.exe;*.lnk;*.bat;*.cmd;*.url)|*.exe;*.lnk;*.bat;*.cmd;*.url|所有檔案 (*.*)|*.*",
                    DereferenceLinks = false
                };
                if (ofd.ShowDialog() == true)
                {
                    targetBox.Text = ofd.FileName;
                    if (string.IsNullOrWhiteSpace(nameBox.Text))
                        nameBox.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
                    refreshPreview();
                }
            };

            Button browseDirBtn = ThemeManager.CreateFlatButton("📁 選擇資料夾...", _palette.PillBg, _palette.TextPrimary, 11.5, new Thickness(10, 5, 10, 5), 8);
            browseDirBtn.Click += delegate
            {
                using (Forms.FolderBrowserDialog fbd = new Forms.FolderBrowserDialog())
                {
                    fbd.Description = "選擇要快速開啟的資料夾";
                    if (fbd.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
                    {
                        targetBox.Text = fbd.SelectedPath;
                        if (string.IsNullOrWhiteSpace(nameBox.Text))
                            nameBox.Text = Path.GetFileName(fbd.SelectedPath.TrimEnd('\\', '/'));
                        refreshPreview();
                    }
                }
            };
            browseRow.Children.Add(browseFileBtn);
            browseRow.Children.Add(browseDirBtn);
            sp.Children.Add(browseRow);

            sp.Children.Add(MakeModalLabel("自訂圖片 / 圖示"));
            StackPanel iconRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
            Button pickImgBtn = ThemeManager.CreateFlatButton("🖼 選擇圖片...", _palette.IosBlue, Brushes.White, 11.5, new Thickness(10, 6, 10, 6), 8);
            pickImgBtn.Margin = new Thickness(0, 0, 6, 0);
            pickImgBtn.Click += delegate
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "選擇自訂圖示圖片",
                    Filter = "圖片檔案 (*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.webp|所有檔案 (*.*)|*.*"
                };
                if (ofd.ShowDialog() == true)
                {
                    draft.CustomIconPath = ofd.FileName;
                    refreshPreview();
                }
            };

            Button clearImgBtn = ThemeManager.CreateFlatButton("↺ 預設圖示", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(10, 6, 10, 6), 8);
            clearImgBtn.Margin = new Thickness(0, 0, 8, 0);
            clearImgBtn.Click += delegate
            {
                draft.CustomIconPath = "";
                emojiBox.Text = "";
                refreshPreview();
            };

            emojiBox.TextChanged += delegate { refreshPreview(); };
            targetBox.TextChanged += delegate { refreshPreview(); };

            iconRow.Children.Add(previewBox);
            iconRow.Children.Add(pickImgBtn);
            iconRow.Children.Add(clearImgBtn);
            iconRow.Children.Add(emojiBox);
            sp.Children.Add(iconRow);

            sp.Children.Add(MakeModalLabel("全域快速鍵（選填 · 點框直接按組合鍵，例如 Ctrl+Alt+1）"));
            Grid hkGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hkGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            hotkeyBox.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                Key k = (e.Key == Key.System) ? e.SystemKey : e.Key;
                if (k == Key.Back || k == Key.Delete || k == Key.Escape)
                {
                    if (Keyboard.Modifiers == ModifierKeys.None)
                    {
                        hotkeyBox.Text = "";
                        e.Handled = true;
                        return;
                    }
                }
                string combo = Win32DesktopHelper.FormatKeyCombo(Keyboard.Modifiers, k);
                if (!string.IsNullOrEmpty(combo))
                {
                    if (string.Equals(combo, "Ctrl+Alt+L", StringComparison.OrdinalIgnoreCase))
                        hotkeyBox.ToolTip = "Ctrl+Alt+L 為系統鎖定專用快捷鍵，請換一個組合";
                    else if (string.Equals(combo, "Ctrl+Alt+D", StringComparison.OrdinalIgnoreCase))
                        hotkeyBox.ToolTip = "Ctrl+Alt+D 為系統叫回桌面專用快捷鍵，請換一個組合";
                    else
                        hotkeyBox.Text = combo;
                }
                e.Handled = true;
            };
            Grid.SetColumn(hotkeyBox, 0);

            Button clearHkBtn = ThemeManager.CreateFlatButton("清除", _palette.PillBg, _palette.TextSecondary, 11.5, new Thickness(10, 5, 10, 5), 8);
            clearHkBtn.Margin = new Thickness(6, 0, 0, 0);
            clearHkBtn.Click += delegate { hotkeyBox.Text = ""; };
            Grid.SetColumn(clearHkBtn, 1);

            hkGrid.Children.Add(hotkeyBox);
            hkGrid.Children.Add(clearHkBtn);
            sp.Children.Add(hkGrid);

            sp.Children.Add(MakeModalLabel("啟動參數（選填）"));
            sp.Children.Add(argsBox);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            Button ok = ThemeManager.CreateFlatButton("確定儲存", _palette.IosBlue, Brushes.White, 12, new Thickness(14, 6, 14, 6), 8);
            Button cancel = ThemeManager.CreateFlatButton("取消", _palette.PillBg, _palette.TextPrimary, 12, new Thickness(14, 6, 14, 6), 8);
            cancel.Margin = new Thickness(8, 0, 0, 0);

            bool accepted = false;
            ok.Click += delegate
            {
                string tgt = (targetBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(tgt))
                {
                    MessageBox.Show("請輸入目標程式路徑、資料夾或網址。", "自訂捷徑", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                draft.TargetPath = tgt;
                string nm = (nameBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(nm))
                {
                    nm = IsWebUrl(tgt)
                        ? GuessWebName(tgt)
                        : (Directory.Exists(tgt) ? Path.GetFileName(tgt.TrimEnd('\\', '/')) : Path.GetFileNameWithoutExtension(tgt));
                    if (string.IsNullOrEmpty(nm)) nm = tgt;
                }
                draft.Name = nm;
                draft.Arguments = (argsBox.Text ?? "").Trim();
                draft.IconEmoji = (emojiBox.Text ?? "").Trim();
                draft.Hotkey = (hotkeyBox.Text ?? "").Trim();
                accepted = true;
                dlg.Close();
            };
            cancel.Click += delegate { dlg.Close(); };

            btns.Children.Add(ok);
            btns.Children.Add(cancel);
            sp.Children.Add(btns);
            dlg.Content = sp;

            refreshPreview();
            dlg.ShowDialog();

            if (!accepted) return;

            if (isNew)
            {
                _data.AppShortcuts.Add(draft);
            }
            else
            {
                existing.Name = draft.Name;
                existing.TargetPath = draft.TargetPath;
                existing.Arguments = draft.Arguments;
                existing.CustomIconPath = draft.CustomIconPath;
                existing.IconEmoji = draft.IconEmoji;
                existing.Hotkey = draft.Hotkey;
            }
            _saveCallback();
            if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
            RefreshIcons();
            if (_pulseCallback != null) _pulseCallback();
        }

        private void ShowAiAutoAddDialog()
        {
            if (_palette == null) return;
            Brush dlgBg = ThemeManager.Freeze(_palette.IsDark ? Color.FromRgb(30, 33, 42) : Color.FromRgb(246, 247, 251));
            Brush cardRowBg = ThemeManager.Freeze(_palette.IsDark ? Color.FromRgb(42, 46, 58) : Colors.White);
            Brush boxBorder = _palette.IsDark ? _palette.InputBorder : _palette.Divider;

            Window dlg = new Window
            {
                Title = "✨ AI 智慧掃描與自動新增程式",
                Width = 460,
                Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowStyle = WindowStyle.ToolWindow,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                Background = dlgBg
            };

            Grid root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel topBox = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            TextBlock hdrTitle = new TextBlock
            {
                Text = "已自動掃描工作列、桌面與常用程式",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _palette.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(hdrTitle, Dock.Left);

            Button autoTopBtn = ThemeManager.CreateFlatButton("✨ 一鍵加入推薦 (6)", _palette.IosBlue, Brushes.White, 11.5, new Thickness(10, 5, 10, 5), 8);
            DockPanel.SetDock(autoTopBtn, Dock.Right);
            headerRow.Children.Add(hdrTitle);
            headerRow.Children.Add(autoTopBtn);
            topBox.Children.Add(headerRow);

            TextBox filterBox = CreateModalInput("", cardRowBg, boxBorder, "輸入關鍵字或類別篩選（例如 Chrome、瀏覽器、code、聊天）");
            topBox.Children.Add(filterBox);
            Grid.SetRow(topBox, 0);

            TextBlock tipBar = new TextBlock
            {
                Text = "💡 也可直接把程式圖示拖曳到桌面下方程式列，或直接告訴 AI 想加入什麼程式 / 快捷鍵",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11,
                Foreground = _palette.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(tipBar, 1);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel listPanel = new StackPanel();
            sv.Content = listPanel;
            Grid.SetRow(sv, 2);

            List<DiscoveredApp> discovered = DiscoverRecommendedApps(_data.AppShortcuts);
            List<KeyValuePair<DiscoveredApp, CheckBox>> checkBindings = new List<KeyValuePair<DiscoveredApp, CheckBox>>();

            Action rebuildList = delegate
            {
                listPanel.Children.Clear();
                checkBindings.Clear();
                string q = (filterBox.Text ?? "").Trim().ToLowerInvariant();
                int autoCheckBudget = 5;

                for (int i = 0; i < discovered.Count; i++)
                {
                    DiscoveredApp app = discovered[i];
                    if (!string.IsNullOrEmpty(q))
                    {
                        bool match = (app.Name != null && app.Name.ToLowerInvariant().Contains(q))
                            || (app.CategoryTag != null && app.CategoryTag.ToLowerInvariant().Contains(q))
                            || (app.Keywords != null && app.Keywords.ToLowerInvariant().Contains(q));
                        if (!match) continue;
                    }

                    Border row = new Border
                    {
                        Background = cardRowBg,
                        BorderBrush = boxBorder,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(10, 7, 10, 7),
                        Margin = new Thickness(0, 0, 0, 6)
                    };

                    Grid rg = new Grid();
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    bool defaultCheck = !app.AlreadyAdded && autoCheckBudget > 0;
                    if (defaultCheck) autoCheckBudget--;

                    CheckBox cb = new CheckBox
                    {
                        IsChecked = defaultCheck,
                        IsEnabled = !app.AlreadyAdded,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    Grid.SetColumn(cb, 0);

                    Border iconImgBox = new Border
                    {
                        Width = 28,
                        Height = 28,
                        CornerRadius = new CornerRadius(7),
                        Margin = new Thickness(0, 0, 10, 0),
                        Background = Brushes.Transparent
                    };
                    BitmapSource ico = Win32DesktopHelper.ExtractShellIcon(app.TargetPath);
                    if (ico != null)
                    {
                        System.Windows.Controls.Image img = new System.Windows.Controls.Image
                        {
                            Source = ico,
                            Width = 28,
                            Height = 28,
                            Stretch = Stretch.Uniform,
                            SnapsToDevicePixels = true
                        };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        iconImgBox.Child = img;
                    }
                    else
                    {
                        iconImgBox.Background = _palette.PillBg;
                    }
                    Grid.SetColumn(iconImgBox, 1);

                    TextBlock appNameText = new TextBlock
                    {
                        Text = app.Name,
                        FontFamily = ThemeManager.PrimaryFont,
                        FontSize = 12.5,
                        FontWeight = FontWeights.Medium,
                        Foreground = app.AlreadyAdded ? _palette.TextMuted : _palette.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                    Grid.SetColumn(appNameText, 2);

                    Border tagPill = new Border
                    {
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(6, 2, 6, 2),
                        Background = app.AlreadyAdded ? _palette.PillBg : ThemeManager.Freeze(Color.FromArgb(35, 10, 132, 255)),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = app.AlreadyAdded ? "已加入" : app.CategoryTag,
                            FontFamily = ThemeManager.PrimaryFont,
                            FontSize = 10,
                            Foreground = app.AlreadyAdded ? _palette.TextMuted : _palette.IosBlue
                        }
                    };
                    Grid.SetColumn(tagPill, 3);

                    rg.Children.Add(cb);
                    rg.Children.Add(iconImgBox);
                    rg.Children.Add(appNameText);
                    rg.Children.Add(tagPill);
                    row.Child = rg;

                    if (!app.AlreadyAdded)
                    {
                        CheckBox capCb = cb;
                        row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                        {
                            if (e.OriginalSource is CheckBox) return;
                            capCb.IsChecked = !(capCb.IsChecked == true);
                        };
                    }

                    checkBindings.Add(new KeyValuePair<DiscoveredApp, CheckBox>(app, cb));
                    listPanel.Children.Add(row);
                }

                if (listPanel.Children.Count == 0)
                {
                    listPanel.Children.Add(new TextBlock
                    {
                        Text = "找不到符合的掃描項目，請點 ＋ 手動瀏覽選擇。",
                        FontFamily = ThemeManager.PrimaryFont,
                        FontSize = 12,
                        Foreground = _palette.TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 24, 0, 24)
                    });
                }
            };

            filterBox.TextChanged += delegate { rebuildList(); };
            rebuildList();

            autoTopBtn.Click += delegate
            {
                int added = AutoPopulateStarterApps(_data, 6);
                if (added > 0)
                {
                    _saveCallback();
                    if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                    RefreshIcons();
                    if (_pulseCallback != null) _pulseCallback();
                }
                dlg.Close();
            };

            StackPanel bottomBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            Button addSelectedBtn = ThemeManager.CreateFlatButton("加入已勾選", _palette.IosBlue, Brushes.White, 12, new Thickness(14, 6, 14, 6), 8);
            Button closeBtn = ThemeManager.CreateFlatButton("關閉", _palette.PillBg, _palette.TextPrimary, 12, new Thickness(14, 6, 14, 6), 8);
            closeBtn.Margin = new Thickness(8, 0, 0, 0);

            addSelectedBtn.Click += delegate
            {
                int count = 0;
                for (int i = 0; i < checkBindings.Count; i++)
                {
                    DiscoveredApp app = checkBindings[i].Key;
                    CheckBox cb = checkBindings[i].Value;
                    if (cb.IsEnabled && cb.IsChecked == true && !app.AlreadyAdded)
                    {
                        _data.AppShortcuts.Add(new AppShortcutItem
                        {
                            Name = app.Name,
                            TargetPath = app.TargetPath,
                            AutoAdded = true
                        });
                        count++;
                    }
                }
                if (count > 0)
                {
                    _data.Settings.AppBarAutoPopulated = true;
                    _saveCallback();
                    if (_hotkeysChangedCallback != null) _hotkeysChangedCallback();
                    RefreshIcons();
                    if (_pulseCallback != null) _pulseCallback();
                }
                dlg.Close();
            };
            closeBtn.Click += delegate { dlg.Close(); };

            bottomBtns.Children.Add(addSelectedBtn);
            bottomBtns.Children.Add(closeBtn);
            Grid.SetRow(bottomBtns, 3);

            root.Children.Add(topBox);
            root.Children.Add(tipBar);
            root.Children.Add(sv);
            root.Children.Add(bottomBtns);
            dlg.Content = root;
            dlg.ShowDialog();
        }

        private TextBlock MakeModalLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = _palette.TextSecondary,
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 11.5,
                Margin = new Thickness(0, 4, 0, 4)
            };
        }

        private TextBox CreateModalInput(string text, Brush bg, Brush border, string tooltip)
        {
            return new TextBox
            {
                Text = text ?? "",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 12.5,
                Foreground = _palette.TextPrimary,
                CaretBrush = _palette.TextPrimary,
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 4),
                ToolTip = tooltip
            };
        }

        public static List<DiscoveredApp> DiscoverRecommendedApps(List<AppShortcutItem> existing)
        {
            Dictionary<string, DiscoveredApp> byName = new Dictionary<string, DiscoveredApp>(StringComparer.OrdinalIgnoreCase);

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string taskbarDir = Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            ScanShortcutFolder(taskbarDir, 0, 100, "工作列常用", byName);

            ScanShortcutFolder(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), 0, 55, "桌面捷徑", byName);
            ScanShortcutFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), 0, 50, "桌面捷徑", byName);

            ScanShortcutFolder(Environment.GetFolderPath(Environment.SpecialFolder.Programs), 2, 20, "開始功能表", byName);
            ScanShortcutFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), 2, 18, "開始功能表", byName);

            // Built-in fallback if File Explorer isn't already discovered
            if (!byName.ContainsKey("File Explorer") && !byName.ContainsKey("檔案總管"))
            {
                string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string expPath = Path.Combine(winDir, "explorer.exe");
                if (File.Exists(expPath))
                {
                    byName["檔案總管"] = new DiscoveredApp
                    {
                        Name = "檔案總管",
                        TargetPath = expPath,
                        CategoryTag = "系統工具",
                        Keywords = "explorer file folder 檔案總管",
                        Score = 58
                    };
                }
            }

            List<DiscoveredApp> list = byName.Values.ToList();
            if (existing != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DiscoveredApp cand = list[i];
                    for (int j = 0; j < existing.Count; j++)
                    {
                        AppShortcutItem ex = existing[j];
                        if (string.Equals(ex.Name, cand.Name, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(ex.TargetPath, cand.TargetPath, StringComparison.OrdinalIgnoreCase))
                        {
                            cand.AlreadyAdded = true;
                            break;
                        }
                    }
                }
            }

            list.Sort(delegate(DiscoveredApp a, DiscoveredApp b)
            {
                int cmp = b.Score.CompareTo(a.Score);
                if (cmp != 0) return cmp;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public static int AutoPopulateStarterApps(AppData data, int maxCount)
        {
            if (data == null) return 0;
            if (data.AppShortcuts == null) data.AppShortcuts = new List<AppShortcutItem>();

            List<DiscoveredApp> discovered = DiscoverRecommendedApps(data.AppShortcuts);
            int added = 0;
            for (int i = 0; i < discovered.Count && added < maxCount; i++)
            {
                DiscoveredApp cand = discovered[i];
                if (cand.AlreadyAdded) continue;
                data.AppShortcuts.Add(new AppShortcutItem
                {
                    Name = cand.Name,
                    TargetPath = cand.TargetPath,
                    AutoAdded = true
                });
                added++;
            }
            if (data.Settings != null)
                data.Settings.AppBarAutoPopulated = true;
            return added;
        }

        private static void ScanShortcutFolder(
            string folder,
            int maxDepth,
            int baseScore,
            string defaultTag,
            Dictionary<string, DiscoveredApp> byName)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            try
            {
                string[] files = Directory.GetFiles(folder, "*.lnk");
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    string lower = name.ToLowerInvariant();
                    bool skip = false;
                    for (int w = 0; w < IgnoreShortcutWords.Length; w++)
                    {
                        if (lower.Contains(IgnoreShortcutWords[w]))
                        {
                            skip = true;
                            break;
                        }
                    }
                    if (skip) continue;

                    string tag = defaultTag;
                    string keywords = lower;
                    int score = baseScore;
                    for (int r = 0; r < CategoryRules.Length; r++)
                    {
                        AppCategoryRule rule = CategoryRules[r];
                        bool matched = false;
                        for (int t = 0; t < rule.Tokens.Length; t++)
                        {
                            if (lower.Contains(rule.Tokens[t]))
                            {
                                matched = true;
                                break;
                            }
                        }
                        if (matched)
                        {
                            score += rule.Bonus;
                            if (baseScore < 90) tag = rule.Tag;
                            keywords += " " + rule.Keywords;
                            break;
                        }
                    }

                    DiscoveredApp prev;
                    if (!byName.TryGetValue(name, out prev) || score > prev.Score)
                    {
                        byName[name] = new DiscoveredApp
                        {
                            Name = name,
                            TargetPath = file,
                            CategoryTag = tag,
                            Keywords = keywords,
                            Score = score
                        };
                    }
                }

                if (maxDepth > 0)
                {
                    string[] subDirs = Directory.GetDirectories(folder);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        ScanShortcutFolder(subDirs[i], maxDepth - 1, baseScore, defaultTag, byName);
                    }
                }
            }
            catch { }
        }
    }
}
