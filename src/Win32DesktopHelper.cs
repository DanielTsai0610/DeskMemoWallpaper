using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DeskMemoWallpaper
{
    public static class Win32DesktopHelper
    {
        public static readonly IntPtr HWND_TOP = new IntPtr(0);
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_SYSCOMMAND = 0x0112;
        public const int WM_DPICHANGED = 0x02E0;
        public const int WM_HOTKEY = 0x0312;
        public const int SC_MINIMIZE = 0xF020;

        public const uint MONITOR_DEFAULTTONEAREST = 2;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_D = 0x44;
        public const uint VK_L = 0x4C;
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;

        public const uint GW_HWNDPREV = 3;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int DWMWA_EXCLUDED_FROM_PEEK = 12;

        private const string StartupRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupAppName = "DeskMemoWallpaper";
        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DeskMemoWallpaper";

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, out SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint PrivateExtractIcons(
            string lpszFile,
            int nIconIndex,
            int cxIcon,
            int cyIcon,
            IntPtr[] phicon,
            uint[] piconid,
            uint nIcons,
            uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        public static void ResolveShortcutIconSource(string lnkPath, out string iconFile, out int iconIndex, out string targetExe)
        {
            iconFile = "";
            iconIndex = 0;
            targetExe = "";
            if (string.IsNullOrWhiteSpace(lnkPath) || !System.IO.File.Exists(lnkPath))
                return;

            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { lnkPath });
                if (shortcut == null) return;

                Type scType = shortcut.GetType();
                string rawIcon = scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;
                string rawTarget = scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;

                if (!string.IsNullOrWhiteSpace(rawTarget))
                {
                    targetExe = Environment.ExpandEnvironmentVariables(rawTarget.Trim().Trim('"'));
                }

                if (!string.IsNullOrWhiteSpace(rawIcon))
                {
                    string loc = rawIcon.Trim();
                    int commaIdx = loc.LastIndexOf(',');
                    string filePart = commaIdx >= 0 ? loc.Substring(0, commaIdx) : loc;
                    string idxPart = commaIdx >= 0 ? loc.Substring(commaIdx + 1) : "0";
                    filePart = filePart.Trim().Trim('"');
                    if (!string.IsNullOrEmpty(filePart))
                        iconFile = Environment.ExpandEnvironmentVariables(filePart);
                    int parsedIdx;
                    if (int.TryParse(idxPart.Trim(), out parsedIdx))
                        iconIndex = parsedIdx;
                }
            }
            catch
            {
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                {
                    try { Marshal.ReleaseComObject(shortcut); } catch { }
                }
                if (shell != null && Marshal.IsComObject(shell))
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }
        }

        private static BitmapSource TryExtractCleanIconFromFile(string filePath, int iconIndex, int preferredSize)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
                return null;

            int[] sizes = new int[] { preferredSize, 48, 32 };
            for (int i = 0; i < sizes.Length; i++)
            {
                int sz = sizes[i];
                IntPtr[] hIcons = new IntPtr[1];
                uint[] iconIds = new uint[1];
                try
                {
                    uint extracted = PrivateExtractIcons(filePath, iconIndex, sz, sz, hIcons, iconIds, 1, 0);
                    if (extracted > 0 && hIcons[0] != IntPtr.Zero)
                    {
                        try
                        {
                            BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                                hIcons[0],
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            return src;
                        }
                        finally
                        {
                            DestroyIcon(hIcons[0]);
                        }
                    }
                }
                catch
                {
                }
            }

            if (!filePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    SHFILEINFO shinfo;
                    SHGetFileInfo(filePath, 0, out shinfo, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_LARGEICON);
                    if (shinfo.hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                                shinfo.hIcon,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            return src;
                        }
                        finally
                        {
                            DestroyIcon(shinfo.hIcon);
                        }
                    }
                }
                catch
                {
                }
            }
            return null;
        }

        public static BitmapSource ExtractShellIcon(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
                if (expanded.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    string iconFile;
                    int iconIndex;
                    string targetExe;
                    ResolveShortcutIconSource(expanded, out iconFile, out iconIndex, out targetExe);

                    BitmapSource clean = TryExtractCleanIconFromFile(iconFile, iconIndex, 64);
                    if (clean != null) return clean;

                    clean = TryExtractCleanIconFromFile(targetExe, 0, 64);
                    if (clean != null) return clean;
                }
                else
                {
                    BitmapSource clean = TryExtractCleanIconFromFile(expanded, 0, 64);
                    if (clean != null) return clean;
                }

                SHFILEINFO shinfo;
                SHGetFileInfo(expanded, 0, out shinfo, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_ICON | SHGFI_LARGEICON);
                if (shinfo.hIcon == IntPtr.Zero) return null;
                try
                {
                    BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                        shinfo.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally
                {
                    DestroyIcon(shinfo.hIcon);
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool TryParseHotkey(string hotkeyText, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(hotkeyText)) return false;

            string[] parts = hotkeyText.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;

            string keyToken = null;
            for (int i = 0; i < parts.Length; i++)
            {
                string tok = parts[i].Trim().ToUpperInvariant();
                if (tok == "CTRL" || tok == "CONTROL") modifiers |= MOD_CONTROL;
                else if (tok == "ALT") modifiers |= MOD_ALT;
                else if (tok == "SHIFT") modifiers |= MOD_SHIFT;
                else if (tok == "WIN" || tok == "WINDOWS") modifiers |= MOD_WIN;
                else keyToken = tok;
            }

            if (modifiers == 0 || string.IsNullOrEmpty(keyToken)) return false;

            if (keyToken.Length == 1)
            {
                char ch = keyToken[0];
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                {
                    vk = (uint)ch;
                    return true;
                }
            }
            if (keyToken.StartsWith("F") && keyToken.Length <= 3)
            {
                int fNum;
                if (int.TryParse(keyToken.Substring(1), out fNum) && fNum >= 1 && fNum <= 12)
                {
                    vk = (uint)(0x70 + (fNum - 1));
                    return true;
                }
            }
            if (keyToken == "SPACE") { vk = 0x20; return true; }
            if (keyToken == "TAB") { vk = 0x09; return true; }
            return false;
        }

        public static string FormatKeyCombo(ModifierKeys mods, Key key)
        {
            if (mods == ModifierKeys.None) return "";
            if (key == Key.LeftCtrl || key == Key.RightCtrl
                || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift
                || key == Key.LWin || key == Key.RWin
                || key == Key.System || key == Key.None)
                return "";

            string keyName = "";
            if (key >= Key.A && key <= Key.Z)
                keyName = key.ToString().ToUpperInvariant();
            else if (key >= Key.D0 && key <= Key.D9)
                keyName = ((char)('0' + (key - Key.D0))).ToString();
            else if (key >= Key.NumPad0 && key <= Key.NumPad9)
                keyName = ((char)('0' + (key - Key.NumPad0))).ToString();
            else if (key >= Key.F1 && key <= Key.F12)
                keyName = "F" + ((int)(key - Key.F1) + 1).ToString();
            else if (key == Key.Space)
                keyName = "Space";
            else if (key == Key.Tab)
                keyName = "Tab";
            else
                return "";

            List<string> parts = new List<string>();
            if ((mods & ModifierKeys.Control) != 0) parts.Add("Ctrl");
            if ((mods & ModifierKeys.Alt) != 0) parts.Add("Alt");
            if ((mods & ModifierKeys.Shift) != 0) parts.Add("Shift");
            if ((mods & ModifierKeys.Windows) != 0) parts.Add("Win");
            if (parts.Count == 0) return "";
            parts.Add(keyName);
            return string.Join("+", parts.ToArray());
        }

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }

        public static double GetMonitorDpiScale(System.Windows.Forms.Screen screen)
        {
            if (screen == null) return 1.0;
            return GetMonitorDpiScale(screen.Bounds);
        }

        public static double GetMonitorDpiScale(System.Drawing.Rectangle bounds)
        {
            try
            {
                POINT pt = new POINT
                {
                    X = bounds.Left + bounds.Width / 2,
                    Y = bounds.Top + bounds.Height / 2
                };
                IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    uint dpiX = 96;
                    uint dpiY = 96;
                    if (GetDpiForMonitor(hMon, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
                    {
                        double scale = dpiX / 96.0;
                        if (scale < 1.0) scale = 1.0;
                        if (scale > 3.0) scale = 3.0;
                        return scale;
                    }
                }
            }
            catch { }
            return 1.0;
        }

        public static void ConfigureDesktopToolWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);

            int excludePeek = 1;
            try
            {
                DwmSetWindowAttribute(hwnd, DWMWA_EXCLUDED_FROM_PEEK, ref excludePeek, sizeof(int));
            }
            catch { }
        }

        public static void SetClickThrough(IntPtr hwnd, bool clickThrough)
        {
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            if (clickThrough)
                exStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW;
            else
                exStyle = (exStyle & ~WS_EX_TRANSPARENT) | WS_EX_TOOLWINDOW;
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static void SendToBottom(IntPtr hwnd)
        {
            PlaceOnDesktopLayer(hwnd, IntPtr.Zero);
        }

        public static void BringAboveDesktop(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        public static void PlaceWindowBelow(IntPtr hwnd, IntPtr upperHwnd)
        {
            if (hwnd == IntPtr.Zero || upperHwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, upperHwnd, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        private static bool IsDesktopLayerWindow(IntPtr h, StringBuilder clsBuf, int minW, int minH)
        {
            if (h == IntPtr.Zero || !IsWindowVisible(h)) return false;
            clsBuf.Length = 0;
            GetClassName(h, clsBuf, clsBuf.Capacity);
            string cls = clsBuf.ToString();
            if (cls == "Progman") return true;
            if (cls == "WorkerW")
            {
                if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    return true;
                RECT r;
                if (GetWindowRect(h, out r))
                {
                    int w = r.Right - r.Left;
                    int hPx = r.Bottom - r.Top;
                    if (w >= minW && hPx >= minH)
                        return true;
                }
            }
            return false;
        }

        private static void GetMinDesktopLayerSize(out int minW, out int minH)
        {
            minW = 400;
            minH = 300;
            try
            {
                System.Drawing.Rectangle b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                minW = Math.Max(200, b.Width / 2);
                minH = Math.Max(150, b.Height / 2);
            }
            catch { }
        }

        public static IntPtr FindTopmostDesktopLayerWindow()
        {
            IntPtr found = IntPtr.Zero;
            int minW;
            int minH;
            GetMinDesktopLayerSize(out minW, out minH);
            StringBuilder clsBuf = new StringBuilder(128);
            try
            {
                EnumWindows(delegate(IntPtr h, IntPtr lParam)
                {
                    if (IsDesktopLayerWindow(h, clsBuf, minW, minH))
                    {
                        found = h;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return found;
        }

        public static IntPtr GetInsertAfterOnDesktopLayer(IntPtr selfHwnd, IntPtr ignoreHwnd)
        {
            IntPtr hDesktop = FindTopmostDesktopLayerWindow();
            if (hDesktop == IntPtr.Zero) return IntPtr.Zero;

            int minW;
            int minH;
            GetMinDesktopLayerSize(out minW, out minH);
            StringBuilder clsBuf = new StringBuilder(128);

            IntPtr prev = GetWindow(hDesktop, GW_HWNDPREV);
            int guard = 0;
            while (prev != IntPtr.Zero && guard < 300)
            {
                guard++;
                if (prev != selfHwnd && prev != ignoreHwnd && IsWindowVisible(prev))
                {
                    if (!IsDesktopLayerWindow(prev, clsBuf, minW, minH))
                    {
                        int ex = GetWindowLong(prev, GWL_EXSTYLE);
                        if ((ex & WS_EX_TOPMOST) == 0)
                        {
                            RECT r;
                            if (GetWindowRect(prev, out r) && (r.Right - r.Left) > 0 && (r.Bottom - r.Top) > 0)
                                return prev;
                        }
                    }
                }
                prev = GetWindow(prev, GW_HWNDPREV);
            }
            return IntPtr.Zero;
        }

        public static bool IsDirectlyAboveDesktopLayer(IntPtr selfHwnd, IntPtr ignoreHwnd)
        {
            if (selfHwnd == IntPtr.Zero) return false;
            IntPtr hDesktop = FindTopmostDesktopLayerWindow();
            if (hDesktop == IntPtr.Zero) return true;

            int minW;
            int minH;
            GetMinDesktopLayerSize(out minW, out minH);
            StringBuilder clsBuf = new StringBuilder(128);

            IntPtr prev = GetWindow(hDesktop, GW_HWNDPREV);
            int guard = 0;
            while (prev != IntPtr.Zero && guard < 300)
            {
                guard++;
                if (prev == selfHwnd) return true;
                if (prev != ignoreHwnd && IsWindowVisible(prev))
                {
                    if (!IsDesktopLayerWindow(prev, clsBuf, minW, minH))
                    {
                        int ex = GetWindowLong(prev, GWL_EXSTYLE);
                        if ((ex & WS_EX_TOPMOST) == 0)
                        {
                            RECT r;
                            if (GetWindowRect(prev, out r) && (r.Right - r.Left) > 0 && (r.Bottom - r.Top) > 0)
                                return false;
                        }
                    }
                }
                prev = GetWindow(prev, GW_HWNDPREV);
            }
            return false;
        }

        public static void PlaceOnDesktopLayer(IntPtr selfHwnd, IntPtr ignoreHwnd)
        {
            if (selfHwnd == IntPtr.Zero) return;
            if (IsDirectlyAboveDesktopLayer(selfHwnd, ignoreHwnd)) return;

            IntPtr targetAfter = GetInsertAfterOnDesktopLayer(selfHwnd, ignoreHwnd);
            SetWindowPos(
                selfHwnd,
                targetAfter != IntPtr.Zero ? targetAfter : HWND_TOP,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        public static string GetWindowClassName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(128);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static bool IsDesktopForeground()
        {
            IntPtr fg = GetForegroundWindow();
            string cls = GetWindowClassName(fg);
            return cls == "Progman" || cls == "WorkerW";
        }

        public static bool IsDesktopLayerAboveWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            int minW;
            int minH;
            GetMinDesktopLayerSize(out minW, out minH);
            IntPtr prev = GetWindow(hwnd, GW_HWNDPREV);
            StringBuilder sb = new StringBuilder(128);
            int guard = 0;
            while (prev != IntPtr.Zero && guard < 200)
            {
                if (IsDesktopLayerWindow(prev, sb, minW, minH))
                    return true;
                prev = GetWindow(prev, GW_HWNDPREV);
                guard++;
            }
            return false;
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupAppName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartupEnabled(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRunKey, true))
                {
                    if (key == null) return;
                    if (enable)
                        key.SetValue(StartupAppName, "\"" + exePath + "\"");
                    else if (key.GetValue(StartupAppName) != null)
                        key.DeleteValue(StartupAppName, false);
                }
            }
            catch { }
        }

        public static bool CreateWindowsShortcut(string lnkPath, string targetExePath, string description)
        {
            if (string.IsNullOrWhiteSpace(lnkPath) || string.IsNullOrWhiteSpace(targetExePath))
                return false;

            object shell = null;
            object shortcut = null;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(lnkPath);
                if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { lnkPath });
                if (shortcut == null) return false;

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExePath });
                string workDir = System.IO.Path.GetDirectoryName(targetExePath) ?? "";
                scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetExePath + ",0" });
                scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { description ?? "" });
                scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
                return System.IO.File.Exists(lnkPath);
            }
            catch
            {
                return false;
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                {
                    try { Marshal.ReleaseComObject(shortcut); } catch { }
                }
                if (shell != null && Marshal.IsComObject(shell))
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }
        }

        public static bool InstallDesktopAndStartMenuShortcuts(string targetExePath)
        {
            if (string.IsNullOrWhiteSpace(targetExePath) || !System.IO.File.Exists(targetExePath))
                return false;

            string desc = "DeskMemoWallpaper - 叫回桌面記事桌布 (Ctrl+Alt+D)";
            string desktopLnk = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "DeskMemoWallpaper.lnk");
            string programsLnk = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "DeskMemoWallpaper.lnk");

            bool desktopOk = CreateWindowsShortcut(desktopLnk, targetExePath, desc);
            CreateWindowsShortcut(programsLnk, targetExePath, desc);
            return desktopOk && System.IO.File.Exists(desktopLnk);
        }

        public static void RemoveDesktopAndStartMenuShortcuts()
        {
            string[] paths = new string[]
            {
                System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "DeskMemoWallpaper.lnk"),
                System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DeskMemoWallpaper.lnk")
            };
            for (int i = 0; i < paths.Length; i++)
            {
                try
                {
                    if (System.IO.File.Exists(paths[i]))
                        System.IO.File.Delete(paths[i]);
                }
                catch { }
            }
        }

        public static void RegisterUninstallEntry(string installDir, string exePath, string version)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "DeskMemoWallpaper");
                    key.SetValue("DisplayVersion", string.IsNullOrEmpty(version) ? "1.0.0" : version);
                    key.SetValue("Publisher", "DanielTsai0610");
                    key.SetValue("DisplayIcon", exePath + ",0");
                    key.SetValue("InstallLocation", installDir ?? "");
                    key.SetValue("UninstallString", "\"" + exePath + "\" --uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static void UnregisterUninstallEntry()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false);
            }
            catch { }
        }
    }
}
