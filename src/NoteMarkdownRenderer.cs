using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskMemoWallpaper
{
    public class NoteGuideEntry
    {
        public string Syntax { get; set; }
        public string PreviewSample { get; set; }
        public string InsertTemplate { get; set; }

        public NoteGuideEntry(string syntax, string previewSample, string insertTemplate)
        {
            Syntax = syntax;
            PreviewSample = previewSample;
            InsertTemplate = insertTemplate;
        }
    }

    public static class NoteMarkdownRenderer
    {
        private static readonly FontFamily MonoFont = new FontFamily("Consolas, Cascadia Mono, Courier New");

        public static List<NoteGuideEntry> GetGuideEntries()
        {
            List<NoteGuideEntry> list = new List<NoteGuideEntry>();
            list.Add(new NoteGuideEntry("# 大標題", "# 大標題", "# 大標題"));
            list.Add(new NoteGuideEntry("## 副標題", "## 副標題", "## 副標題"));
            list.Add(new NoteGuideEntry("### 小標", "### 小標", "### 小標"));
            list.Add(new NoteGuideEntry("**粗體**", "**重要提醒**", "**重要文字**"));
            list.Add(new NoteGuideEntry("==螢光==", "==重點高亮==", "==重點標記=="));
            list.Add(new NoteGuideEntry("!!紅字!!", "!!緊急事項!!", "!!緊急提醒!!"));
            list.Add(new NoteGuideEntry("*斜體*", "*備註說明*", "*斜體備註*"));
            list.Add(new NoteGuideEntry("~~刪除~~", "~~已完成項目~~", "~~劃掉內容~~"));
            list.Add(new NoteGuideEntry("`標籤`", "`Ctrl+Alt+L`", "`標籤`"));
            list.Add(new NoteGuideEntry("> 引言", "> 今日重點筆記", "> 重點引言"));
            list.Add(new NoteGuideEntry("- [ ] 勾選", "- [ ] 可直接點擊打勾", "- [ ] 待辦項目"));
            list.Add(new NoteGuideEntry("- 清單", "- 清單項目", "- 項目內容"));
            list.Add(new NoteGuideEntry("---", "---", "---"));
            return list;
        }

        public static void RenderInto(
            StackPanel container,
            string markdown,
            ThemePalette palette,
            Action<int> onToggleCheckbox)
        {
            if (container == null || palette == null) return;
            container.Children.Clear();

            string normalized = (markdown ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            if (string.IsNullOrEmpty(normalized))
                return;

            string[] lines = normalized.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                UIElement block = BuildBlockElement(lines[i], i, palette, onToggleCheckbox, false);
                if (block != null)
                    container.Children.Add(block);
            }
        }

        public static string ToggleCheckboxAtLine(string markdown, int lineIndex)
        {
            if (markdown == null || lineIndex < 0) return markdown ?? "";
            string[] lines = markdown.Split('\n');
            if (lineIndex >= lines.Length) return markdown;

            string rawLine = lines[lineIndex];
            bool hasCr = rawLine.EndsWith("\r");
            string core = hasCr ? rawLine.Substring(0, rawLine.Length - 1) : rawLine;

            int indent = 0;
            while (indent < core.Length && core[indent] == ' ')
                indent++;

            if (indent + 5 > core.Length) return markdown;
            char bullet = core[indent];
            if ((bullet != '-' && bullet != '*') || core[indent + 1] != ' ' || core[indent + 2] != '[' || core[indent + 4] != ']')
                return markdown;

            if (indent + 5 < core.Length && !char.IsWhiteSpace(core[indent + 5]))
                return markdown;

            char stateChar = core[indent + 3];
            char nextChar;
            if (stateChar == ' ')
                nextChar = 'x';
            else if (stateChar == 'x' || stateChar == 'X')
                nextChar = ' ';
            else
                return markdown;

            string updatedCore = core.Substring(0, indent + 3) + nextChar + core.Substring(indent + 4);
            lines[lineIndex] = hasCr ? (updatedCore + "\r") : updatedCore;
            return string.Join("\n", lines);
        }

        public static UIElement BuildGuidePanel(
            ThemePalette palette,
            Action<string> onInsertTemplate,
            Action onClose)
        {
            StackPanel root = new StackPanel();

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            TextBlock title = new TextBlock
            {
                Text = "✨ 特殊文字語法指南",
                FontFamily = ThemeManager.DisplayFont,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = palette.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);

            Button closeBtn = ThemeManager.CreateFlatButton(
                "✕ 關閉", palette.PillBg, palette.TextSecondary, 10.5, new Thickness(8, 2, 8, 2), 8);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Click += delegate
            {
                if (onClose != null) onClose();
            };
            DockPanel.SetDock(closeBtn, Dock.Right);

            header.Children.Add(title);
            header.Children.Add(closeBtn);
            root.Children.Add(header);

            root.Children.Add(new TextBlock
            {
                Text = "點任一列可插入範例 · Ctrl+滾輪縮放 · 按住中鍵拖曳平移",
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = 10.5,
                Foreground = palette.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            List<NoteGuideEntry> entries = GetGuideEntries();
            Brush rowHover = palette.HoverBg;
            Brush rowIdle = palette.IsDark
                ? ThemeManager.Freeze(Color.FromArgb(24, 255, 255, 255))
                : ThemeManager.Freeze(Color.FromArgb(14, 0, 0, 0));
            Brush badgeBg = palette.IsDark
                ? ThemeManager.Freeze(Color.FromArgb(46, 255, 255, 255))
                : ThemeManager.Freeze(Color.FromArgb(26, 0, 0, 0));

            for (int i = 0; i < entries.Count; i++)
            {
                NoteGuideEntry captured = entries[i];
                Border row = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = rowIdle,
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = "點擊插入「" + captured.InsertTemplate + "」到記事"
                };
                row.MouseEnter += delegate { row.Background = rowHover; };
                row.MouseLeave += delegate { row.Background = rowIdle; };
                row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (onInsertTemplate != null) onInsertTemplate(captured.InsertTemplate);
                };

                Grid cols = new Grid();
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
                cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Border syntaxBadge = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = badgeBg,
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 0, 8, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                };
                syntaxBadge.Child = new TextBlock
                {
                    Text = captured.Syntax,
                    FontFamily = MonoFont,
                    FontSize = 10.5,
                    Foreground = palette.IosBlue
                };
                Grid.SetColumn(syntaxBadge, 0);

                UIElement previewEl = BuildBlockElement(captured.PreviewSample, 0, palette, null, true);
                FrameworkElement previewFe = previewEl as FrameworkElement;
                if (previewFe != null)
                {
                    previewFe.VerticalAlignment = VerticalAlignment.Center;
                    previewFe.Margin = new Thickness(0);
                }
                Grid.SetColumn(previewEl, 1);

                cols.Children.Add(syntaxBadge);
                cols.Children.Add(previewEl);
                row.Child = cols;
                root.Children.Add(row);
            }

            return root;
        }

        private static UIElement BuildBlockElement(
            string line,
            int lineIndex,
            ThemePalette palette,
            Action<int> onToggleCheckbox,
            bool compactGuideMode)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return new Border { Height = 6 };
            }

            string trimmed = line.Trim();

            // Horizontal divider (---, ***, ___)
            if (IsHorizontalRule(trimmed))
            {
                return new Border
                {
                    Height = 1,
                    Background = palette.Divider,
                    Margin = new Thickness(0, compactGuideMode ? 2 : 6, 0, compactGuideMode ? 2 : 6)
                };
            }

            // Headings (# / ## / ###)
            int headingLevel;
            string headingText;
            if (TryMatchHeading(line, out headingLevel, out headingText))
            {
                double fontSize = headingLevel == 1
                    ? (compactGuideMode ? 16 : 20)
                    : (headingLevel == 2 ? (compactGuideMode ? 14 : 16.5) : (compactGuideMode ? 13 : 14.5));
                FontWeight weight = headingLevel <= 2 ? FontWeights.Bold : FontWeights.SemiBold;
                Brush fg = headingLevel == 3 ? palette.IosBlue : palette.TextPrimary;
                Thickness margin = compactGuideMode
                    ? new Thickness(0)
                    : new Thickness(0, 2, 0, headingLevel == 1 ? 5 : (headingLevel == 2 ? 4 : 3));

                TextBlock hTb = new TextBlock
                {
                    FontFamily = headingLevel <= 2 ? ThemeManager.DisplayFont : ThemeManager.PrimaryFont,
                    FontSize = fontSize,
                    FontWeight = weight,
                    Foreground = fg,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = margin
                };
                PopulateInlines(hTb.Inlines, headingText, palette, fontSize, fg, false);
                return hTb;
            }

            // Blockquote (> text)
            string leadingTrimmed = line.TrimStart(' ');
            if (leadingTrimmed.StartsWith("> ", StringComparison.Ordinal) || leadingTrimmed == ">")
            {
                string quoteText = leadingTrimmed.Length > 1 ? leadingTrimmed.Substring(1).TrimStart(' ') : "";
                Brush qBg = palette.IsDark
                    ? ThemeManager.Freeze(Color.FromArgb(36, 255, 255, 255))
                    : ThemeManager.Freeze(Color.FromArgb(24, 0, 0, 0));

                Border qBorder = new Border
                {
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    BorderBrush = palette.IosBlue,
                    Background = qBg,
                    CornerRadius = new CornerRadius(0, 6, 6, 0),
                    Padding = new Thickness(8, compactGuideMode ? 3 : 4, 8, compactGuideMode ? 3 : 4),
                    Margin = compactGuideMode ? new Thickness(0) : new Thickness(0, 2, 0, 4)
                };
                TextBlock qTb = new TextBlock
                {
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = compactGuideMode ? 12 : 13,
                    Foreground = palette.TextSecondary,
                    TextWrapping = TextWrapping.Wrap
                };
                PopulateInlines(qTb.Inlines, quoteText, palette, qTb.FontSize, palette.TextSecondary, false);
                qBorder.Child = qTb;
                return qBorder;
            }

            // Interactive Checklist (- [ ] text / - [x] text)
            bool isChecked;
            string checkText;
            if (TryMatchChecklist(leadingTrimmed, out isChecked, out checkText))
            {
                Grid g = new Grid { Margin = compactGuideMode ? new Thickness(0) : new Thickness(0, 1, 0, 3) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Brush uncheckedBg = palette.IsDark
                    ? ThemeManager.Freeze(Color.FromArgb(24, 255, 255, 255))
                    : ThemeManager.Freeze(Color.FromArgb(14, 0, 0, 0));

                Border box = new Border
                {
                    Width = 16,
                    Height = 16,
                    CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(isChecked ? 0 : 1.5),
                    BorderBrush = palette.TextMuted,
                    Background = isChecked ? palette.IosGreen : uncheckedBg,
                    Margin = new Thickness(0, 2, 8, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                    Cursor = onToggleCheckbox != null ? Cursors.Hand : Cursors.Arrow
                };
                if (isChecked)
                {
                    box.Child = new TextBlock
                    {
                        Text = "✓",
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, -1, 0, 0)
                    };
                }

                if (onToggleCheckbox != null)
                {
                    int capturedIdx = lineIndex;
                    box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        onToggleCheckbox(capturedIdx);
                    };
                }

                Brush bodyFg = isChecked ? palette.TextMuted : palette.TextPrimary;
                double bodySize = compactGuideMode ? 12 : 13.5;
                TextBlock bodyTb = new TextBlock
                {
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = bodySize,
                    LineHeight = compactGuideMode ? 17 : 20,
                    Foreground = bodyFg,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (isChecked)
                    bodyTb.TextDecorations = TextDecorations.Strikethrough;

                PopulateInlines(bodyTb.Inlines, checkText, palette, bodySize, bodyFg, isChecked);

                Grid.SetColumn(box, 0);
                Grid.SetColumn(bodyTb, 1);
                g.Children.Add(box);
                g.Children.Add(bodyTb);
                return g;
            }

            // Unordered Bullet (- text / * text)
            if ((leadingTrimmed.StartsWith("- ", StringComparison.Ordinal) || leadingTrimmed.StartsWith("* ", StringComparison.Ordinal))
                && leadingTrimmed.Length > 2)
            {
                string itemText = leadingTrimmed.Substring(2);
                Grid g = new Grid { Margin = compactGuideMode ? new Thickness(0) : new Thickness(0, 1, 0, 2) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                TextBlock dot = new TextBlock
                {
                    Text = "•",
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = compactGuideMode ? 13 : 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = palette.IosBlue,
                    Margin = new Thickness(2, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Top
                };

                double bodySize = compactGuideMode ? 12 : 13.5;
                TextBlock itemTb = new TextBlock
                {
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = bodySize,
                    LineHeight = compactGuideMode ? 17 : 20,
                    Foreground = palette.TextPrimary,
                    TextWrapping = TextWrapping.Wrap
                };
                PopulateInlines(itemTb.Inlines, itemText, palette, bodySize, palette.TextPrimary, false);

                Grid.SetColumn(dot, 0);
                Grid.SetColumn(itemTb, 1);
                g.Children.Add(dot);
                g.Children.Add(itemTb);
                return g;
            }

            // Ordered list (1. text)
            string orderPrefix;
            string orderBody;
            if (TryMatchOrderedList(leadingTrimmed, out orderPrefix, out orderBody))
            {
                Grid g = new Grid { Margin = compactGuideMode ? new Thickness(0) : new Thickness(0, 1, 0, 2) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                TextBlock numTb = new TextBlock
                {
                    Text = orderPrefix,
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = compactGuideMode ? 12 : 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = palette.IosBlue,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Top
                };

                double bodySize = compactGuideMode ? 12 : 13.5;
                TextBlock bodyTb = new TextBlock
                {
                    FontFamily = ThemeManager.PrimaryFont,
                    FontSize = bodySize,
                    LineHeight = compactGuideMode ? 17 : 20,
                    Foreground = palette.TextPrimary,
                    TextWrapping = TextWrapping.Wrap
                };
                PopulateInlines(bodyTb.Inlines, orderBody, palette, bodySize, palette.TextPrimary, false);

                Grid.SetColumn(numTb, 0);
                Grid.SetColumn(bodyTb, 1);
                g.Children.Add(numTb);
                g.Children.Add(bodyTb);
                return g;
            }

            // Normal Paragraph
            double pSize = compactGuideMode ? 12 : 13.5;
            TextBlock pTb = new TextBlock
            {
                FontFamily = ThemeManager.PrimaryFont,
                FontSize = pSize,
                LineHeight = compactGuideMode ? 17 : 20,
                Foreground = palette.TextPrimary,
                TextWrapping = TextWrapping.Wrap,
                Margin = compactGuideMode ? new Thickness(0) : new Thickness(0, 0, 0, 2)
            };
            PopulateInlines(pTb.Inlines, line, palette, pSize, palette.TextPrimary, false);
            return pTb;
        }

        private static bool IsHorizontalRule(string trimmed)
        {
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length < 3) return false;
            char ch = trimmed[0];
            if (ch != '-' && ch != '*' && ch != '_') return false;
            for (int i = 1; i < trimmed.Length; i++)
            {
                if (trimmed[i] != ch) return false;
            }
            return true;
        }

        private static bool TryMatchHeading(string line, out int level, out string text)
        {
            level = 0;
            text = "";
            if (string.IsNullOrEmpty(line)) return false;

            string s = line.TrimStart(' ');
            int count = 0;
            while (count < s.Length && count < 4 && s[count] == '#')
                count++;

            if (count < 1 || count > 3) return false;
            if (count >= s.Length) return false;

            char after = s[count];
            if (after == '#' || char.IsDigit(after)) return false;
            if (!char.IsWhiteSpace(after) && after <= 127 && !char.IsLetter(after)) return false;

            level = count;
            text = s.Substring(count).Trim();
            return true;
        }

        private static bool TryMatchChecklist(string leadingTrimmed, out bool isChecked, out string text)
        {
            isChecked = false;
            text = "";
            if (string.IsNullOrEmpty(leadingTrimmed) || leadingTrimmed.Length < 5) return false;

            char bullet = leadingTrimmed[0];
            if (bullet != '-' && bullet != '*') return false;
            if (leadingTrimmed[1] != ' ' || leadingTrimmed[2] != '[' || leadingTrimmed[4] != ']') return false;
            if (leadingTrimmed.Length > 5 && !char.IsWhiteSpace(leadingTrimmed[5])) return false;

            char mark = leadingTrimmed[3];
            if (mark == ' ') isChecked = false;
            else if (mark == 'x' || mark == 'X') isChecked = true;
            else return false;

            text = leadingTrimmed.Length > 5 ? leadingTrimmed.Substring(5).TrimStart(' ') : "";
            return true;
        }

        private static bool TryMatchOrderedList(string leadingTrimmed, out string prefix, out string body)
        {
            prefix = "";
            body = "";
            if (string.IsNullOrEmpty(leadingTrimmed)) return false;

            int i = 0;
            while (i < leadingTrimmed.Length && i < 4 && char.IsDigit(leadingTrimmed[i]))
                i++;

            if (i == 0 || i + 1 >= leadingTrimmed.Length) return false;
            if (leadingTrimmed[i] != '.' || leadingTrimmed[i + 1] != ' ') return false;

            prefix = leadingTrimmed.Substring(0, i + 1);
            body = leadingTrimmed.Substring(i + 2);
            return true;
        }

        public static void PopulateInlines(
            InlineCollection inlines,
            string text,
            ThemePalette palette,
            double baseFontSize,
            Brush baseForeground,
            bool strikeAll)
        {
            if (inlines == null || string.IsNullOrEmpty(text) || palette == null) return;
            PopulateInlinesInternal(inlines, text, palette, baseFontSize, baseForeground, false, false, strikeAll, false, false, 0);
        }

        private static void PopulateInlinesInternal(
            InlineCollection inlines,
            string text,
            ThemePalette p,
            double baseFontSize,
            Brush baseForeground,
            bool bold,
            bool italic,
            bool strike,
            bool highlight,
            bool alert,
            int depth)
        {
            if (string.IsNullOrEmpty(text)) return;

            StringBuilder literal = new StringBuilder();
            int i = 0;
            int len = text.Length;

            while (i < len)
            {
                if (depth < 3)
                {
                    if (MatchesAt(text, i, "**"))
                    {
                        int close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                        if (close > i + 2)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            PopulateInlinesInternal(inlines, text.Substring(i + 2, close - (i + 2)), p, baseFontSize, baseForeground, true, italic, strike, highlight, alert, depth + 1);
                            i = close + 2;
                            continue;
                        }
                    }

                    if (MatchesAt(text, i, "~~"))
                    {
                        int close = text.IndexOf("~~", i + 2, StringComparison.Ordinal);
                        if (close > i + 2)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            PopulateInlinesInternal(inlines, text.Substring(i + 2, close - (i + 2)), p, baseFontSize, baseForeground, bold, italic, true, highlight, alert, depth + 1);
                            i = close + 2;
                            continue;
                        }
                    }

                    if (MatchesAt(text, i, "=="))
                    {
                        int close = text.IndexOf("==", i + 2, StringComparison.Ordinal);
                        if (close > i + 2)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            PopulateInlinesInternal(inlines, text.Substring(i + 2, close - (i + 2)), p, baseFontSize, baseForeground, true, italic, strike, true, alert, depth + 1);
                            i = close + 2;
                            continue;
                        }
                    }

                    if (MatchesAt(text, i, "!!"))
                    {
                        int close = text.IndexOf("!!", i + 2, StringComparison.Ordinal);
                        if (close > i + 2)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            PopulateInlinesInternal(inlines, text.Substring(i + 2, close - (i + 2)), p, baseFontSize, baseForeground, true, italic, strike, highlight, true, depth + 1);
                            i = close + 2;
                            continue;
                        }
                    }

                    if (text[i] == '`')
                    {
                        int close = text.IndexOf('`', i + 1);
                        if (close > i + 1)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            Run codeRun = new Run(text.Substring(i + 1, close - (i + 1)));
                            codeRun.FontFamily = MonoFont;
                            codeRun.FontSize = Math.Max(11, baseFontSize - 1);
                            codeRun.Foreground = strike ? p.TextMuted : p.IosBlue;
                            codeRun.Background = p.IsDark
                                ? ThemeManager.Freeze(Color.FromArgb(55, 255, 255, 255))
                                : ThemeManager.Freeze(Color.FromArgb(28, 0, 0, 0));
                            if (strike) codeRun.TextDecorations = TextDecorations.Strikethrough;
                            inlines.Add(codeRun);
                            i = close + 1;
                            continue;
                        }
                    }

                    if (text[i] == '*' && i + 1 < len && text[i + 1] != '*')
                    {
                        int close = FindSingleClosingAsterisk(text, i + 1);
                        if (close > i + 1)
                        {
                            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
                            PopulateInlinesInternal(inlines, text.Substring(i + 1, close - (i + 1)), p, baseFontSize, baseForeground, bold, true, strike, highlight, alert, depth + 1);
                            i = close + 1;
                            continue;
                        }
                    }
                }

                literal.Append(text[i]);
                i++;
            }

            FlushLiteralRun(inlines, literal, p, bold, italic, strike, highlight, alert);
        }

        private static bool MatchesAt(string text, int index, string token)
        {
            if (index + token.Length > text.Length) return false;
            return string.Compare(text, index, token, 0, token.Length, StringComparison.Ordinal) == 0;
        }

        private static int FindSingleClosingAsterisk(string text, int start)
        {
            int len = text.Length;
            for (int k = start; k < len; k++)
            {
                if (text[k] == '*')
                {
                    bool prevStar = k > 0 && text[k - 1] == '*';
                    bool nextStar = k + 1 < len && text[k + 1] == '*';
                    if (!prevStar && !nextStar)
                        return k;
                }
            }
            return -1;
        }

        private static void FlushLiteralRun(
            InlineCollection inlines,
            StringBuilder sb,
            ThemePalette p,
            bool bold,
            bool italic,
            bool strike,
            bool highlight,
            bool alert)
        {
            if (sb.Length == 0) return;
            Run run = new Run(sb.ToString());
            sb.Clear();

            if (bold || alert)
                run.FontWeight = FontWeights.Bold;
            if (italic)
                run.FontStyle = FontStyles.Italic;
            if (strike)
                run.TextDecorations = TextDecorations.Strikethrough;

            if (alert && !strike)
            {
                run.Foreground = p.IosRed;
            }
            else if (highlight)
            {
                run.Background = p.IsDark
                    ? ThemeManager.Freeze(Color.FromArgb(105, 255, 214, 10))
                    : ThemeManager.Freeze(Color.FromArgb(155, 255, 232, 102));
                run.Foreground = p.IsDark
                    ? ThemeManager.Freeze(Color.FromRgb(255, 248, 215))
                    : ThemeManager.Freeze(Color.FromRgb(42, 32, 0));
            }
            else if (strike)
            {
                run.Foreground = p.TextMuted;
            }

            inlines.Add(run);
        }
    }
}
