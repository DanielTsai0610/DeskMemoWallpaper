using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace DeskMemoWallpaper
{
    public class ThemePalette
    {
        public bool IsDark { get; set; }
        public string UiStyle { get; set; }
        public bool Borderless { get; set; }
        public bool IsLiquidGlass { get; set; }
        public SolidColorBrush CardBg { get; set; }
        public SolidColorBrush CardSubBg { get; set; }
        public SolidColorBrush CardBorder { get; set; }
        public Brush GlassFill { get; set; }
        public Brush GlassSubFill { get; set; }
        public Brush GlassRimBrush { get; set; }
        public Brush GlassSubRimBrush { get; set; }
        public SolidColorBrush InputBg { get; set; }
        public SolidColorBrush InputBorder { get; set; }
        public SolidColorBrush TextPrimary { get; set; }
        public SolidColorBrush TextSecondary { get; set; }
        public SolidColorBrush TextMuted { get; set; }
        public SolidColorBrush Divider { get; set; }
        public SolidColorBrush Hairline { get; set; }
        public Brush EdgeScrimLeft { get; set; }
        public Brush EdgeScrimRight { get; set; }
        public SolidColorBrush PillBg { get; set; }
        public SolidColorBrush PillActiveBg { get; set; }
        public SolidColorBrush PillActiveText { get; set; }
        public SolidColorBrush HoverBg { get; set; }
        public SolidColorBrush IosRed { get; set; }
        public SolidColorBrush IosBlue { get; set; }
        public SolidColorBrush IosOrange { get; set; }
        public SolidColorBrush IosGreen { get; set; }
        public SolidColorBrush IosPurple { get; set; }
        public SolidColorBrush SelectedDayBg { get; set; }
    }

    public static class ThemeManager
    {
        public static readonly FontFamily PrimaryFont = new FontFamily("Segoe UI Variable Text, Microsoft JhengHei UI, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Microsoft JhengHei UI, Segoe UI");

        private static byte LerpByte(int a, int b, double t)
        {
            double clamped = Math.Max(0.0, Math.Min(1.0, t));
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(a + (b - a) * clamped)));
        }

        public static ThemePalette BuildPalette(bool dark, double opacity, string uiStyle = "LiquidGlass")
        {
            if (string.IsNullOrEmpty(uiStyle)) uiStyle = "LiquidGlass";
            bool borderless = string.Equals(uiStyle, "Borderless", StringComparison.OrdinalIgnoreCase);
            bool liquidGlass = string.Equals(uiStyle, "LiquidGlass", StringComparison.OrdinalIgnoreCase);

            double clampedOpacity = Math.Max(0.25, Math.Min(1.0, opacity));
            byte cardAlpha = (byte)Math.Max(60, Math.Min(255, (int)Math.Round(clampedOpacity * 255.0)));
            byte subAlpha = (byte)Math.Max(45, Math.Min(255, (int)Math.Round(clampedOpacity * 245.0)));
            double t = Math.Max(0.0, Math.Min(1.0, (clampedOpacity - 0.25) / 0.75));
            double curve = t * t * 0.35 + t * 0.65;

            ThemePalette p = new ThemePalette();
            p.IsDark = dark;
            p.UiStyle = uiStyle;
            p.Borderless = borderless;
            p.IsLiquidGlass = liquidGlass;

            if (dark)
            {
                p.CardBg = Freeze(Color.FromArgb(cardAlpha, 22, 24, 30));
                p.CardSubBg = Freeze(Color.FromArgb(subAlpha, 34, 37, 46));
                p.CardBorder = Freeze(Color.FromArgb(46, 255, 255, 255));
                p.InputBg = borderless
                    ? Freeze(Color.FromArgb(40, 255, 255, 255))
                    : (liquidGlass ? Freeze(Color.FromArgb(62, 255, 255, 255)) : Freeze(Color.FromArgb(145, 44, 47, 58)));
                p.InputBorder = Freeze(Color.FromArgb(58, 255, 255, 255));
                p.TextPrimary = Freeze(Color.FromRgb(245, 246, 248));
                p.TextSecondary = Freeze(Color.FromRgb(188, 192, 202));
                p.TextMuted = Freeze(Color.FromRgb(130, 136, 148));
                p.Divider = Freeze(Color.FromArgb(34, 255, 255, 255));
                p.Hairline = Freeze(Color.FromArgb(46, 255, 255, 255));
                p.PillBg = (borderless || liquidGlass) ? Freeze(Color.FromArgb(LerpByte(32, 62, curve), 255, 255, 255)) : Freeze(Color.FromArgb(95, 55, 59, 72));
                p.PillActiveBg = borderless ? Freeze(Color.FromRgb(242, 242, 240)) : Freeze(Color.FromRgb(10, 132, 255));
                p.PillActiveText = borderless ? Freeze(Color.FromRgb(20, 22, 26)) : Freeze(Color.FromRgb(255, 255, 255));
                p.HoverBg = Freeze(Color.FromArgb(32, 255, 255, 255));
                p.IosRed = Freeze(Color.FromRgb(255, 69, 58));
                p.IosBlue = Freeze(Color.FromRgb(10, 132, 255));
                p.IosOrange = Freeze(Color.FromRgb(255, 159, 10));
                p.IosGreen = Freeze(Color.FromRgb(48, 209, 88));
                p.IosPurple = Freeze(Color.FromRgb(191, 90, 242));
                p.SelectedDayBg = Freeze(Color.FromArgb(62, 10, 132, 255));

                byte scrimAlpha = LerpByte(75, 235, curve);
                p.EdgeScrimLeft = MakeSideFade(Color.FromArgb(scrimAlpha, 18, 20, 24), Color.FromArgb(0, 18, 20, 24), true);
                p.EdgeScrimRight = MakeSideFade(Color.FromArgb(scrimAlpha, 18, 20, 24), Color.FromArgb(0, 18, 20, 24), false);

                p.GlassFill = MakeMeniscusGradient(
                    Color.FromArgb(LerpByte(95, 255, curve), 56, 62, 78),
                    Color.FromArgb(LerpByte(42, 252, curve), 28, 32, 42),
                    Color.FromArgb(LerpByte(32, 250, curve), 18, 20, 28),
                    Color.FromArgb(LerpByte(45, 252, curve), 26, 30, 40),
                    Color.FromArgb(LerpByte(82, 255, curve), 48, 54, 68));
                p.GlassSubFill = MakeMeniscusGradient(
                    Color.FromArgb(LerpByte(48, 235, curve), 52, 57, 70),
                    Color.FromArgb(LerpByte(26, 224, curve), 36, 40, 50),
                    Color.FromArgb(LerpByte(20, 218, curve), 30, 33, 42),
                    Color.FromArgb(LerpByte(26, 224, curve), 36, 40, 50),
                    Color.FromArgb(LerpByte(42, 232, curve), 48, 52, 64));
                p.GlassRimBrush = MakeLiquidRimGradient(true);
                p.GlassSubRimBrush = MakeRimGradient(Color.FromArgb(95, 255, 255, 255), Color.FromArgb(22, 255, 255, 255), Color.FromArgb(72, 255, 255, 255));
            }
            else
            {
                p.CardBg = Freeze(Color.FromArgb(cardAlpha, 248, 247, 244));
                p.CardSubBg = Freeze(Color.FromArgb(subAlpha, 236, 233, 226));
                p.CardBorder = Freeze(Color.FromArgb(140, 255, 255, 255));
                p.InputBg = borderless
                    ? Freeze(Color.FromArgb(22, 0, 0, 0))
                    : (liquidGlass ? Freeze(Color.FromArgb(80, 255, 255, 255)) : Freeze(Color.FromArgb(200, 255, 255, 255)));
                p.InputBorder = borderless ? Freeze(Color.FromArgb(46, 0, 0, 0)) : Freeze(Color.FromArgb(165, 255, 255, 255));
                p.TextPrimary = Freeze(Color.FromRgb(24, 25, 28));
                p.TextSecondary = Freeze(Color.FromRgb(78, 82, 90));
                p.TextMuted = Freeze(Color.FromRgb(128, 132, 140));
                p.Divider = Freeze(Color.FromArgb(26, 0, 0, 0));
                p.Hairline = Freeze(Color.FromArgb(38, 0, 0, 0));
                p.PillBg = borderless
                    ? Freeze(Color.FromArgb(22, 0, 0, 0))
                    : (liquidGlass ? Freeze(Color.FromArgb(78, 255, 255, 255)) : Freeze(Color.FromArgb(140, 224, 228, 236)));
                p.PillActiveBg = borderless ? Freeze(Color.FromRgb(26, 28, 32)) : Freeze(Color.FromRgb(0, 122, 255));
                p.PillActiveText = Freeze(Color.FromRgb(255, 255, 255));
                p.HoverBg = Freeze(Color.FromArgb(20, 0, 0, 0));
                p.IosRed = Freeze(Color.FromRgb(255, 59, 48));
                p.IosBlue = Freeze(Color.FromRgb(0, 122, 255));
                p.IosOrange = Freeze(Color.FromRgb(255, 149, 0));
                p.IosGreen = Freeze(Color.FromRgb(52, 199, 89));
                p.IosPurple = Freeze(Color.FromRgb(175, 82, 222));
                p.SelectedDayBg = Freeze(Color.FromArgb(38, 0, 122, 255));

                byte scrimAlpha = LerpByte(80, 235, curve);
                p.EdgeScrimLeft = MakeSideFade(Color.FromArgb(scrimAlpha, 243, 240, 234), Color.FromArgb(0, 243, 240, 234), true);
                p.EdgeScrimRight = MakeSideFade(Color.FromArgb(scrimAlpha, 243, 240, 234), Color.FromArgb(0, 243, 240, 234), false);

                p.GlassFill = MakeMeniscusGradient(
                    Color.FromArgb(LerpByte(130, 255, curve), 255, 255, 255),
                    Color.FromArgb(LerpByte(48, 250, curve), 248, 247, 244),
                    Color.FromArgb(LerpByte(34, 248, curve), 244, 243, 240),
                    Color.FromArgb(LerpByte(50, 250, curve), 248, 247, 244),
                    Color.FromArgb(LerpByte(115, 255, curve), 255, 255, 255));
                p.GlassSubFill = MakeMeniscusGradient(
                    Color.FromArgb(LerpByte(95, 240, curve), 255, 255, 255),
                    Color.FromArgb(LerpByte(42, 228, curve), 252, 251, 249),
                    Color.FromArgb(LerpByte(30, 220, curve), 248, 247, 244),
                    Color.FromArgb(LerpByte(42, 228, curve), 252, 251, 249),
                    Color.FromArgb(LerpByte(82, 236, curve), 255, 255, 255));
                p.GlassRimBrush = MakeLiquidRimGradient(false);
                p.GlassSubRimBrush = MakeRimGradient(Color.FromArgb(220, 255, 255, 255), Color.FromArgb(75, 160, 165, 175), Color.FromArgb(175, 255, 255, 255));
            }
            return p;
        }

        private static Brush MakeMeniscusGradient(Color c0, Color c1, Color cMid, Color c3, Color c4)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            b.GradientStops.Add(new GradientStop(c0, 0.00));
            b.GradientStops.Add(new GradientStop(c1, 0.08));
            b.GradientStops.Add(new GradientStop(cMid, 0.50));
            b.GradientStops.Add(new GradientStop(c3, 0.92));
            b.GradientStops.Add(new GradientStop(c4, 1.00));
            b.Freeze();
            return b;
        }

        private static Brush MakeLiquidRimGradient(bool dark)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(1, 1);
            if (dark)
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(215, 255, 255, 255), 0.00));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(105, 255, 255, 255), 0.18));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(34, 255, 255, 255), 0.50));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(95, 255, 255, 255), 0.82));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(195, 255, 255, 255), 1.00));
            }
            else
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(250, 255, 255, 255), 0.00));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(165, 255, 255, 255), 0.18));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(72, 130, 136, 150), 0.50));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(155, 255, 255, 255), 0.82));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(240, 255, 255, 255), 1.00));
            }
            b.Freeze();
            return b;
        }

        private static Brush MakeDiagGradient(Color topLeft, Color bottomRight)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0.9, 1.0);
            b.GradientStops.Add(new GradientStop(topLeft, 0.0));
            b.GradientStops.Add(new GradientStop(bottomRight, 1.0));
            b.Freeze();
            return b;
        }

        private static Brush MakeRimGradient(Color tl, Color mid, Color br)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(1, 1);
            b.GradientStops.Add(new GradientStop(tl, 0.0));
            b.GradientStops.Add(new GradientStop(mid, 0.48));
            b.GradientStops.Add(new GradientStop(br, 1.0));
            b.Freeze();
            return b;
        }

        private static DropShadowEffect _glassShadowDark;
        private static DropShadowEffect _glassShadowLight;
        private static DropShadowEffect _cardShadow;
        private static readonly Dictionary<double, ControlTemplate> _flatButtonTemplates = new Dictionary<double, ControlTemplate>();

        private const string ScrollBarThemeXaml =
            "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
            "<Style x:Key=\"DeskScrollPageButtonStyle\" TargetType=\"{x:Type RepeatButton}\">" +
            "<Setter Property=\"OverridesDefaultStyle\" Value=\"True\" />" +
            "<Setter Property=\"Background\" Value=\"Transparent\" />" +
            "<Setter Property=\"Focusable\" Value=\"False\" />" +
            "<Setter Property=\"IsTabStop\" Value=\"False\" />" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type RepeatButton}\"><Border Background=\"Transparent\" /></ControlTemplate></Setter.Value></Setter>" +
            "</Style>" +
            "<Style x:Key=\"DeskScrollThumbStyle\" TargetType=\"{x:Type Thumb}\">" +
            "<Setter Property=\"OverridesDefaultStyle\" Value=\"True\" />" +
            "<Setter Property=\"IsTabStop\" Value=\"False\" />" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type Thumb}\">" +
            "<Border x:Name=\"ThumbPill\" CornerRadius=\"3\" BorderThickness=\"0.75\" Background=\"{DynamicResource DeskScrollThumbIdle}\" BorderBrush=\"{DynamicResource DeskScrollThumbBorder}\" SnapsToDevicePixels=\"True\" />" +
            "<ControlTemplate.Triggers>" +
            "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"ThumbPill\" Property=\"Background\" Value=\"{DynamicResource DeskScrollThumbHover}\" /><Setter TargetName=\"ThumbPill\" Property=\"BorderBrush\" Value=\"{DynamicResource DeskScrollThumbHoverBorder}\" /></Trigger>" +
            "<Trigger Property=\"IsDragging\" Value=\"True\"><Setter TargetName=\"ThumbPill\" Property=\"Background\" Value=\"{DynamicResource DeskScrollThumbDrag}\" /><Setter TargetName=\"ThumbPill\" Property=\"BorderBrush\" Value=\"{DynamicResource DeskScrollThumbHoverBorder}\" /></Trigger>" +
            "</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>" +
            "</Style>" +
            "<ControlTemplate x:Key=\"DeskVerticalScrollBar\" TargetType=\"{x:Type ScrollBar}\">" +
            "<Grid x:Name=\"Root\" Background=\"Transparent\" SnapsToDevicePixels=\"True\">" +
            "<Border x:Name=\"TrackBg\" Margin=\"1,3,1,3\" CornerRadius=\"4\" Background=\"Transparent\" />" +
            "<Track x:Name=\"PART_Track\" IsDirectionReversed=\"True\" Margin=\"2,4,2,4\">" +
            "<Track.DecreaseRepeatButton><RepeatButton Style=\"{StaticResource DeskScrollPageButtonStyle}\" Command=\"ScrollBar.PageUpCommand\" /></Track.DecreaseRepeatButton>" +
            "<Track.Thumb><Thumb Style=\"{StaticResource DeskScrollThumbStyle}\" MinHeight=\"28\" /></Track.Thumb>" +
            "<Track.IncreaseRepeatButton><RepeatButton Style=\"{StaticResource DeskScrollPageButtonStyle}\" Command=\"ScrollBar.PageDownCommand\" /></Track.IncreaseRepeatButton>" +
            "</Track></Grid>" +
            "<ControlTemplate.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"TrackBg\" Property=\"Background\" Value=\"{DynamicResource DeskScrollTrackHover}\" /></Trigger></ControlTemplate.Triggers>" +
            "</ControlTemplate>" +
            "<ControlTemplate x:Key=\"DeskHorizontalScrollBar\" TargetType=\"{x:Type ScrollBar}\">" +
            "<Grid x:Name=\"Root\" Background=\"Transparent\" SnapsToDevicePixels=\"True\">" +
            "<Border x:Name=\"TrackBg\" Margin=\"3,1,3,1\" CornerRadius=\"4\" Background=\"Transparent\" />" +
            "<Track x:Name=\"PART_Track\" IsDirectionReversed=\"False\" Margin=\"4,2,4,2\">" +
            "<Track.DecreaseRepeatButton><RepeatButton Style=\"{StaticResource DeskScrollPageButtonStyle}\" Command=\"ScrollBar.PageLeftCommand\" /></Track.DecreaseRepeatButton>" +
            "<Track.Thumb><Thumb Style=\"{StaticResource DeskScrollThumbStyle}\" MinWidth=\"28\" /></Track.Thumb>" +
            "<Track.IncreaseRepeatButton><RepeatButton Style=\"{StaticResource DeskScrollPageButtonStyle}\" Command=\"ScrollBar.PageRightCommand\" /></Track.IncreaseRepeatButton>" +
            "</Track></Grid>" +
            "<ControlTemplate.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"TrackBg\" Property=\"Background\" Value=\"{DynamicResource DeskScrollTrackHover}\" /></Trigger></ControlTemplate.Triggers>" +
            "</ControlTemplate>" +
            "<Style TargetType=\"{x:Type ScrollBar}\">" +
            "<Setter Property=\"OverridesDefaultStyle\" Value=\"True\" />" +
            "<Setter Property=\"Stylus.IsFlicksEnabled\" Value=\"False\" />" +
            "<Setter Property=\"Background\" Value=\"Transparent\" />" +
            "<Setter Property=\"Width\" Value=\"10\" />" +
            "<Setter Property=\"MinWidth\" Value=\"10\" />" +
            "<Setter Property=\"Template\" Value=\"{StaticResource DeskVerticalScrollBar}\" />" +
            "<Style.Triggers><Trigger Property=\"Orientation\" Value=\"Horizontal\">" +
            "<Setter Property=\"Width\" Value=\"Auto\" /><Setter Property=\"MinWidth\" Value=\"0\" />" +
            "<Setter Property=\"Height\" Value=\"10\" /><Setter Property=\"MinHeight\" Value=\"10\" />" +
            "<Setter Property=\"Template\" Value=\"{StaticResource DeskHorizontalScrollBar}\" />" +
            "</Trigger></Style.Triggers></Style>" +
            "<Style TargetType=\"{x:Type ScrollViewer}\">" +
            "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"{x:Type ScrollViewer}\">" +
            "<Grid x:Name=\"Grid\" Background=\"{TemplateBinding Background}\">" +
            "<Grid.ColumnDefinitions><ColumnDefinition Width=\"*\" /><ColumnDefinition Width=\"Auto\" /></Grid.ColumnDefinitions>" +
            "<Grid.RowDefinitions><RowDefinition Height=\"*\" /><RowDefinition Height=\"Auto\" /></Grid.RowDefinitions>" +
            "<ScrollContentPresenter x:Name=\"PART_ScrollContentPresenter\" Grid.Row=\"0\" Grid.Column=\"0\" Margin=\"{TemplateBinding Padding}\" CanContentScroll=\"{TemplateBinding CanContentScroll}\" CanHorizontallyScroll=\"False\" CanVerticallyScroll=\"False\" Content=\"{TemplateBinding Content}\" ContentTemplate=\"{TemplateBinding ContentTemplate}\" />" +
            "<ScrollBar x:Name=\"PART_VerticalScrollBar\" Grid.Row=\"0\" Grid.Column=\"1\" Cursor=\"Arrow\" Maximum=\"{TemplateBinding ScrollableHeight}\" Minimum=\"0\" Visibility=\"{TemplateBinding ComputedVerticalScrollBarVisibility}\" Value=\"{Binding VerticalOffset, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}\" ViewportSize=\"{TemplateBinding ViewportHeight}\" />" +
            "<ScrollBar x:Name=\"PART_HorizontalScrollBar\" Grid.Row=\"1\" Grid.Column=\"0\" Orientation=\"Horizontal\" Cursor=\"Arrow\" Maximum=\"{TemplateBinding ScrollableWidth}\" Minimum=\"0\" Visibility=\"{TemplateBinding ComputedHorizontalScrollBarVisibility}\" Value=\"{Binding HorizontalOffset, Mode=OneWay, RelativeSource={RelativeSource TemplatedParent}}\" ViewportSize=\"{TemplateBinding ViewportWidth}\" />" +
            "</Grid></ControlTemplate></Setter.Value></Setter></Style>" +
            "</ResourceDictionary>";

        public static void ApplyScrollBarTheme(ResourceDictionary resources, ThemePalette p)
        {
            if (resources == null || p == null) return;
            if (!resources.Contains("DeskScrollThemeInstalled"))
            {
                ResourceDictionary dict = (ResourceDictionary)XamlReader.Parse(ScrollBarThemeXaml);
                resources.MergedDictionaries.Add(dict);
                resources["DeskScrollThemeInstalled"] = true;
            }

            if (p.IsDark)
            {
                resources["DeskScrollThumbIdle"] = Freeze(Color.FromArgb(p.Borderless ? (byte)70 : (byte)92, 255, 255, 255));
                resources["DeskScrollThumbHover"] = Freeze(Color.FromArgb(156, 255, 255, 255));
                resources["DeskScrollThumbDrag"] = Freeze(Color.FromArgb(212, 255, 255, 255));
                resources["DeskScrollThumbBorder"] = Freeze(Color.FromArgb(p.IsLiquidGlass ? (byte)58 : (byte)24, 255, 255, 255));
                resources["DeskScrollThumbHoverBorder"] = Freeze(Color.FromArgb(p.IsLiquidGlass ? (byte)115 : (byte)48, 255, 255, 255));
                resources["DeskScrollTrackHover"] = Freeze(Color.FromArgb(20, 255, 255, 255));
            }
            else
            {
                resources["DeskScrollThumbIdle"] = Freeze(Color.FromArgb(p.Borderless ? (byte)60 : (byte)78, 28, 32, 42));
                resources["DeskScrollThumbHover"] = Freeze(Color.FromArgb(132, 28, 32, 42));
                resources["DeskScrollThumbDrag"] = Freeze(Color.FromArgb(182, 28, 32, 42));
                resources["DeskScrollThumbBorder"] = Freeze(Color.FromArgb(p.IsLiquidGlass ? (byte)72 : (byte)24, 255, 255, 255));
                resources["DeskScrollThumbHoverBorder"] = Freeze(Color.FromArgb(p.IsLiquidGlass ? (byte)120 : (byte)45, 255, 255, 255));
                resources["DeskScrollTrackHover"] = Freeze(Color.FromArgb(16, 20, 24, 34));
            }
        }

        public static DropShadowEffect CreateGlassShadow(bool isDark)
        {
            if (isDark)
            {
                if (_glassShadowDark == null)
                {
                    DropShadowEffect s = new DropShadowEffect();
                    s.BlurRadius = 28;
                    s.ShadowDepth = 8;
                    s.Direction = 270;
                    s.Opacity = 0.38;
                    s.Color = Colors.Black;
                    s.Freeze();
                    _glassShadowDark = s;
                }
                return _glassShadowDark;
            }
            if (_glassShadowLight == null)
            {
                DropShadowEffect s = new DropShadowEffect();
                s.BlurRadius = 28;
                s.ShadowDepth = 8;
                s.Direction = 270;
                s.Opacity = 0.16;
                s.Color = Colors.Black;
                s.Freeze();
                _glassShadowLight = s;
            }
            return _glassShadowLight;
        }

        public static void ApplyLiquidGlass(Border border, ThemePalette p, double cornerRadius, Thickness padding, bool isSubBlock)
        {
            if (border == null || p == null) return;
            border.CornerRadius = new CornerRadius(cornerRadius);
            border.Padding = padding;
            border.BorderThickness = new Thickness(isSubBlock ? 1.15 : 1.75);
            border.Background = isSubBlock ? p.GlassSubFill : p.GlassFill;
            border.BorderBrush = isSubBlock ? p.GlassSubRimBrush : p.GlassRimBrush;
            border.Effect = isSubBlock ? null : CreateGlassShadow(p.IsDark);

            if (!isSubBlock)
                EnsureInnerGlassBevel(border, p, cornerRadius, padding, true);
        }

        public static void ClearInnerGlassBevel(Border border)
        {
            if (border == null) return;
            Grid host = border.Child as Grid;
            if (host != null && (host.Tag as string) == "GlassBevelHost" && host.Children.Count > 1)
            {
                Border bevel = host.Children[1] as Border;
                if (bevel != null) bevel.Visibility = Visibility.Collapsed;
            }
        }

        private static void EnsureInnerGlassBevel(Border border, ThemePalette p, double cornerRadius, Thickness padding, bool show)
        {
            if (border.Child == null) return;
            Grid host = border.Child as Grid;
            Border bevel = null;
            if (host != null && (host.Tag as string) == "GlassBevelHost" && host.Children.Count > 1)
            {
                bevel = host.Children[1] as Border;
            }
            else
            {
                UIElement inner = border.Child;
                border.Child = null;
                host = new Grid { Tag = "GlassBevelHost" };
                bevel = new Border { IsHitTestVisible = false };
                host.Children.Add(inner);
                host.Children.Add(bevel);
                border.Child = host;
            }

            if (bevel != null)
            {
                bevel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                bevel.CornerRadius = new CornerRadius(Math.Max(2, cornerRadius - 1.5));
                bevel.Margin = new Thickness(-padding.Left, -padding.Top, -padding.Right, -padding.Bottom);
                bevel.BorderThickness = new Thickness(2.2);
                bevel.BorderBrush = MakeRimGradient(
                    Color.FromArgb(p.IsDark ? (byte)52 : (byte)95, 255, 255, 255),
                    Color.FromArgb(p.IsDark ? (byte)28 : (byte)28, 0, 0, 0),
                    Color.FromArgb(p.IsDark ? (byte)42 : (byte)75, 255, 255, 255));
            }
        }

        private static Brush MakeSideFade(Color strong, Color clear, bool leftToRight)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(leftToRight ? 0 : 1, 0.5);
            b.EndPoint = new Point(leftToRight ? 1 : 0, 0.5);
            b.GradientStops.Add(new GradientStop(strong, 0.0));
            b.GradientStops.Add(new GradientStop(strong, 0.72));
            b.GradientStops.Add(new GradientStop(clear, 1.0));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush GetTagBrush(ThemePalette p, string colorKey)
        {
            switch (colorKey)
            {
                case "red": return p.IosRed;
                case "orange": return p.IosOrange;
                case "green": return p.IosGreen;
                case "purple": return p.IosPurple;
                default: return p.IosBlue;
            }
        }

        public static Brush BuildWallpaperBrush(AppSettings settings)
        {
            if (settings == null
                || string.Equals(settings.WallpaperMode, "Transparent", StringComparison.OrdinalIgnoreCase)
                || string.Equals(settings.WallpaperMode, "ContourOverlay", StringComparison.OrdinalIgnoreCase)
                || string.Equals(settings.WallpaperMode, "PhysicsOverlay", StringComparison.OrdinalIgnoreCase))
                return Brushes.Transparent;

            if (string.Equals(settings.WallpaperMode, "ContourWaves", StringComparison.OrdinalIgnoreCase)
                || string.Equals(settings.WallpaperMode, "PhysicsToy", StringComparison.OrdinalIgnoreCase))
            {
                RadialGradientBrush r = new RadialGradientBrush();
                r.GradientOrigin = new Point(0.5, 0.45);
                r.Center = new Point(0.5, 0.48);
                r.RadiusX = 0.78;
                r.RadiusY = 0.78;
                if (settings.DarkMode)
                {
                    r.GradientStops.Add(new GradientStop(Color.FromRgb(29, 32, 41), 0.0));
                    r.GradientStops.Add(new GradientStop(Color.FromRgb(18, 20, 25), 1.0));
                }
                else
                {
                    r.GradientStops.Add(new GradientStop(Color.FromRgb(244, 241, 234), 0.0));
                    r.GradientStops.Add(new GradientStop(Color.FromRgb(229, 224, 214), 1.0));
                }
                r.Freeze();
                return r;
            }

            if (string.Equals(settings.WallpaperMode, "CustomImage", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(settings.CustomWallpaperPath)
                && File.Exists(settings.CustomWallpaperPath))
            {
                try
                {
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(settings.CustomWallpaperPath, UriKind.Absolute);
                    bmp.DecodePixelWidth = Math.Min(2560, Math.Max(1280, System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width));
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    ImageBrush ib = new ImageBrush(bmp);
                    ib.Stretch = Stretch.UniformToFill;
                    ib.Freeze();
                    return ib;
                }
                catch { }
            }

            LinearGradientBrush grad = new LinearGradientBrush();
            grad.StartPoint = new Point(0, 0);
            grad.EndPoint = new Point(1, 1);

            if (string.Equals(settings.WallpaperMode, "Sunset", StringComparison.OrdinalIgnoreCase))
            {
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(36, 23, 56), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(138, 52, 88), 0.52));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(236, 134, 92), 1.0));
            }
            else if (string.Equals(settings.WallpaperMode, "Ocean", StringComparison.OrdinalIgnoreCase))
            {
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(10, 25, 47), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(17, 68, 98), 0.55));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(32, 128, 148), 1.0));
            }
            else if (string.Equals(settings.WallpaperMode, "Paper", StringComparison.OrdinalIgnoreCase))
            {
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(236, 233, 226), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(220, 224, 232), 1.0));
            }
            else // Midnight
            {
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(13, 17, 28), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(26, 34, 56), 0.5));
                grad.GradientStops.Add(new GradientStop(Color.FromRgb(16, 48, 66), 1.0));
            }

            grad.Freeze();
            return grad;
        }

        public static DropShadowEffect CreateCardShadow()
        {
            if (_cardShadow == null)
            {
                DropShadowEffect shadow = new DropShadowEffect();
                shadow.BlurRadius = 28;
                shadow.ShadowDepth = 6;
                shadow.Opacity = 0.28;
                shadow.Color = Colors.Black;
                shadow.Freeze();
                _cardShadow = shadow;
            }
            return _cardShadow;
        }

        private static ControlTemplate GetOrCreateFlatButtonTemplate(double radius)
        {
            ControlTemplate tpl;
            if (_flatButtonTemplates.TryGetValue(radius, out tpl))
                return tpl;

            tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            tpl.VisualTree = border;
            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.84));
            tpl.Triggers.Add(hover);
            tpl.Seal();

            _flatButtonTemplates[radius] = tpl;
            return tpl;
        }

        public static Button CreateFlatButton(string text, Brush bg, Brush fg, double fontSize, Thickness padding, double radius)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Background = bg;
            btn.Foreground = fg;
            btn.FontFamily = PrimaryFont;
            btn.FontSize = fontSize;
            btn.Padding = padding;
            btn.BorderThickness = new Thickness(0);
            btn.Cursor = System.Windows.Input.Cursors.Hand;
            btn.Focusable = false;
            btn.Template = GetOrCreateFlatButtonTemplate(radius);
            return btn;
        }

        public static SolidColorBrush Freeze(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
