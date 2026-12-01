using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeskMemoWallpaper
{
    public class DeletedRecord
    {
        public string Id { get; set; }
        public string DeletedAt { get; set; }

        public DeletedRecord()
        {
            Id = "";
            DeletedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }
    }

    public class TodoItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public bool IsCompleted { get; set; }
        public bool IsImportant { get; set; }
        public string StartDate { get; set; } // "yyyy-MM-dd" or "" (optional range start)
        public string DueDate { get; set; } // "yyyy-MM-dd" or null/empty
        public string CreatedAt { get; set; }
        public string CompletedAt { get; set; }
        public string UpdatedAt { get; set; }

        public TodoItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            StartDate = "";
            DueDate = "";
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }

        public void Touch()
        {
            UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }

        public string GetEffectiveStartDate()
        {
            string s = (StartDate ?? "").Trim();
            string e = (DueDate ?? "").Trim();
            if (!string.IsNullOrEmpty(s)) return s;
            if (!string.IsNullOrEmpty(e)) return e;
            return "";
        }

        public string GetEffectiveEndDate()
        {
            string s = (StartDate ?? "").Trim();
            string e = (DueDate ?? "").Trim();
            if (!string.IsNullOrEmpty(e)) return e;
            if (!string.IsNullOrEmpty(s)) return s;
            return "";
        }

        public void NormalizeDateRange()
        {
            string s = (StartDate ?? "").Trim();
            string e = (DueDate ?? "").Trim();
            if (!string.IsNullOrEmpty(s) && string.IsNullOrEmpty(e))
            {
                DueDate = s;
                StartDate = "";
                return;
            }
            if (!string.IsNullOrEmpty(s) && !string.IsNullOrEmpty(e))
            {
                if (string.CompareOrdinal(s, e) > 0)
                {
                    StartDate = e;
                    DueDate = s;
                }
                else if (string.Equals(s, e, StringComparison.Ordinal))
                {
                    StartDate = "";
                    DueDate = e;
                }
                else
                {
                    StartDate = s;
                    DueDate = e;
                }
            }
            else
            {
                StartDate = "";
                DueDate = e;
            }
        }

        public bool HasDateRange()
        {
            string s = GetEffectiveStartDate();
            string e = GetEffectiveEndDate();
            return !string.IsNullOrEmpty(s) && !string.IsNullOrEmpty(e) && !string.Equals(s, e, StringComparison.Ordinal);
        }

        public bool CoversDate(string isoDate)
        {
            if (string.IsNullOrEmpty(isoDate)) return false;
            string s = GetEffectiveStartDate();
            string e = GetEffectiveEndDate();
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(e)) return false;
            if (string.CompareOrdinal(s, e) > 0)
            {
                string tmp = s;
                s = e;
                e = tmp;
            }
            return string.CompareOrdinal(isoDate, s) >= 0 && string.CompareOrdinal(isoDate, e) <= 0;
        }

        public string FormatDateBadge()
        {
            string s = GetEffectiveStartDate();
            string e = GetEffectiveEndDate();
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(e)) return "";

            if (string.Equals(s, e, StringComparison.Ordinal))
            {
                DateTime dt;
                if (TryParseIsoDate(e, out dt))
                {
                    DateTime today = DateTime.Today;
                    if (dt.Date == today) return "今天";
                    if (dt.Date == today.AddDays(1)) return "明天";
                    if (dt.Date == today.AddDays(-1)) return "昨天";
                    return dt.Year != today.Year
                        ? string.Format("{0}/{1}/{2}", dt.Year, dt.Month, dt.Day)
                        : string.Format("{0}/{1}", dt.Month, dt.Day);
                }
                return e;
            }

            if (string.CompareOrdinal(s, e) > 0)
            {
                string tmp = s;
                s = e;
                e = tmp;
            }

            DateTime ds;
            DateTime de;
            if (TryParseIsoDate(s, out ds) && TryParseIsoDate(e, out de))
            {
                bool showYear = (ds.Year != de.Year) || (ds.Year != DateTime.Today.Year);
                string sFmt = showYear
                    ? string.Format("{0}/{1}/{2}", ds.Year, ds.Month, ds.Day)
                    : string.Format("{0}/{1}", ds.Month, ds.Day);
                string eFmt = showYear
                    ? string.Format("{0}/{1}/{2}", de.Year, de.Month, de.Day)
                    : string.Format("{0}/{1}", de.Month, de.Day);
                return sFmt + " 至 " + eFmt;
            }
            return s + " 至 " + e;
        }

        public static bool TryParseIsoDate(string iso, out DateTime result)
        {
            result = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(iso)) return false;
            string trimmed = iso.Trim();
            if (DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                return true;
            return DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out result)
                || DateTime.TryParse(trimmed, out result);
        }

        public static bool TryParseFlexibleDate(string text, DateTime referenceDate, out DateTime result)
        {
            result = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim().Replace('/', '-').Replace('.', '-');
            string[] rawParts = cleaned.Split(new char[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (rawParts.Length < 1 || rawParts.Length > 3) return false;

            int year;
            int month;
            int day;

            if (rawParts.Length == 3)
            {
                if (!int.TryParse(rawParts[0].Trim(), out year)) return false;
                if (!int.TryParse(rawParts[1].Trim(), out month)) return false;
                if (!int.TryParse(rawParts[2].Trim(), out day)) return false;
                if (year >= 0 && year < 100) year += 2000;
            }
            else if (rawParts.Length == 2)
            {
                year = referenceDate.Year;
                if (!int.TryParse(rawParts[0].Trim(), out month)) return false;
                if (!int.TryParse(rawParts[1].Trim(), out day)) return false;
            }
            else
            {
                year = referenceDate.Year;
                month = referenceDate.Month;
                if (!int.TryParse(rawParts[0].Trim(), out day)) return false;
            }

            if (year < 1900 || year > 2100 || month < 1 || month > 12) return false;
            int maxDay = DateTime.DaysInMonth(year, month);
            if (day < 1 || day > maxDay) return false;

            result = new DateTime(year, month, day);
            return true;
        }
    }

    public class CalendarEvent
    {
        public string Id { get; set; }
        public string Date { get; set; } // "yyyy-MM-dd"
        public string Time { get; set; } // "HH:mm" or ""
        public string Title { get; set; }
        public string ColorKey { get; set; } // red, orange, blue, green, purple
        public bool IsDone { get; set; }
        public string UpdatedAt { get; set; }

        public CalendarEvent()
        {
            Id = Guid.NewGuid().ToString("N");
            Date = DateTime.Today.ToString("yyyy-MM-dd");
            Time = "";
            Title = "";
            ColorKey = "blue";
            UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }

        public void Touch()
        {
            UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }
    }

    public class NoteItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Content { get; set; }
        public string UpdatedAt { get; set; }
        public string SyncUpdatedAt { get; set; }

        public NoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "新記事";
            Content = "";
            UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SyncUpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }

        public void Touch()
        {
            UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            SyncUpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        }
    }

    public class AppSettings
    {
        public bool DarkMode { get; set; }
        public double CardOpacity { get; set; }
        public string WallpaperMode { get; set; }
        public string CustomWallpaperPath { get; set; }
        public double PanelWidth { get; set; }
        public bool ClickThroughLocked { get; set; }
        public bool FirstDayMonday { get; set; }
        public bool AlwaysStayOnDesktop { get; set; }
        public bool BorderlessStyle { get; set; }
        public string UiStyle { get; set; } // LiquidGlass, Borderless, ClassicCard
        public int StyleVersion { get; set; }
        public double NoteZoom { get; set; }

        // Bottom-Center App Bar
        public bool ShowAppBar { get; set; }
        public bool AppBarAutoPopulated { get; set; }

        // Multi-monitor
        public string MonitorDeviceName { get; set; }

        // Cloud Sync (GitHub Gist)
        public bool SyncEnabled { get; set; }
        public string GithubToken { get; set; }
        public string GistId { get; set; }
        public string PhoneAppUrl { get; set; }
        public string LastSyncAt { get; set; }

        public AppSettings()
        {
            DarkMode = false;
            CardOpacity = 0.82;
            WallpaperMode = "PhysicsToy";
            CustomWallpaperPath = "";
            PanelWidth = 375;
            ClickThroughLocked = false;
            FirstDayMonday = false;
            AlwaysStayOnDesktop = true;
            BorderlessStyle = false;
            UiStyle = "LiquidGlass";
            StyleVersion = 3;
            NoteZoom = 1.0;
            ShowAppBar = true;
            AppBarAutoPopulated = false;
            MonitorDeviceName = "";
            SyncEnabled = false;
            GithubToken = "";
            GistId = "";
            PhoneAppUrl = "";
            LastSyncAt = "";
        }
    }

    public class AppShortcutItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string TargetPath { get; set; }
        public string Arguments { get; set; }
        public string CustomIconPath { get; set; }
        public string IconEmoji { get; set; }
        public string Hotkey { get; set; }
        public bool AutoAdded { get; set; }

        public AppShortcutItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            TargetPath = "";
            Arguments = "";
            CustomIconPath = "";
            IconEmoji = "";
            Hotkey = "";
            AutoAdded = false;
        }
    }

    public class AppData
    {
        public List<TodoItem> Todos { get; set; }
        public List<CalendarEvent> Events { get; set; }
        public List<NoteItem> Notes { get; set; }
        public List<DeletedRecord> DeletedItems { get; set; }
        public List<AppShortcutItem> AppShortcuts { get; set; }
        public string ActiveNoteId { get; set; }
        public AppSettings Settings { get; set; }

        public AppData()
        {
            Todos = new List<TodoItem>();
            Events = new List<CalendarEvent>();
            Notes = new List<NoteItem>();
            DeletedItems = new List<DeletedRecord>();
            AppShortcuts = new List<AppShortcutItem>();
            Settings = new AppSettings();
        }
    }
}
