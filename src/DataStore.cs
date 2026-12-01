using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DeskMemoWallpaper
{
    public static class DataStore
    {
        private static readonly object SyncRoot = new object();
        internal static bool SuppressWrites = false;
        internal static string FilePathOverride = null;

        public static string DataDirectory
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localAppData, "DeskMemoWallpaper");
            }
        }

        public static string DataFilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(FilePathOverride)) return FilePathOverride;
                return Path.Combine(DataDirectory, "data.json");
            }
        }

        public static AppData Load()
        {
            lock (SyncRoot)
            {
                string targetPath = DataFilePath;
                string targetDir = Path.GetDirectoryName(targetPath);
                try
                {
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    if (File.Exists(targetPath))
                    {
                        AppData loaded = TryDeserialize(targetPath);
                        if (loaded != null)
                            return Normalize(loaded);
                    }

                    string bak = targetPath + ".bak";
                    if (File.Exists(bak))
                    {
                        AppData recovered = TryDeserialize(bak);
                        if (recovered != null)
                            return Normalize(recovered);
                    }
                }
                catch
                {
                    // Fall back to default data if disk is corrupted
                }

                AppData fresh = CreateDefaultData();
                if (!SuppressWrites)
                    Save(fresh);
                return fresh;
            }
        }

        public static void Save(AppData data)
        {
            if (data == null || SuppressWrites) return;
            lock (SyncRoot)
            {
                string targetPath = DataFilePath;
                string targetDir = Path.GetDirectoryName(targetPath);
                if (string.IsNullOrEmpty(targetDir)) return;

                try
                {
                    if (!Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    serializer.MaxJsonLength = int.MaxValue;
                    string json = serializer.Serialize(data);

                    string tmpPath = targetPath + ".tmp";
                    string bakPath = targetPath + ".bak";

                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        try
                        {
                            File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
                            if (File.Exists(targetPath))
                            {
                                try { File.Copy(targetPath, bakPath, true); } catch { }
                                File.Delete(targetPath);
                            }
                            File.Move(tmpPath, targetPath);
                            break;
                        }
                        catch
                        {
                            if (attempt < 2)
                                System.Threading.Thread.Sleep(25);
                        }
                    }
                }
                catch
                {
                    // Ignore transient I/O errors during rapid typing
                }
            }
        }

        private static AppData TryDeserialize(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return null;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer.Deserialize<AppData>(json);
        }

        public static void RecordDeletion(AppData data, string id)
        {
            if (data == null || string.IsNullOrEmpty(id)) return;
            if (data.DeletedItems == null) data.DeletedItems = new System.Collections.Generic.List<DeletedRecord>();
            data.DeletedItems.RemoveAll(delegate(DeletedRecord d) { return d.Id == id; });
            data.DeletedItems.Add(new DeletedRecord { Id = id });
            if (data.DeletedItems.Count > 600)
                data.DeletedItems.RemoveRange(0, data.DeletedItems.Count - 600);
        }

        public static AppData Normalize(AppData data)
        {
            if (data.Todos == null) data.Todos = new System.Collections.Generic.List<TodoItem>();
            if (data.Events == null) data.Events = new System.Collections.Generic.List<CalendarEvent>();
            if (data.Notes == null) data.Notes = new System.Collections.Generic.List<NoteItem>();
            if (data.DeletedItems == null) data.DeletedItems = new System.Collections.Generic.List<DeletedRecord>();
            if (data.AppShortcuts == null) data.AppShortcuts = new System.Collections.Generic.List<AppShortcutItem>();
            if (data.Settings == null) data.Settings = new AppSettings();
            if (data.Settings.StyleVersion < 3)
            {
                data.Settings.UiStyle = "LiquidGlass";
                data.Settings.BorderlessStyle = false;
                data.Settings.WallpaperMode = "PhysicsToy";
                data.Settings.StyleVersion = 3;
            }
            if (string.IsNullOrEmpty(data.Settings.UiStyle))
                data.Settings.UiStyle = data.Settings.BorderlessStyle ? "Borderless" : "LiquidGlass";
            if (data.Settings.CardOpacity < 0.25 || data.Settings.CardOpacity > 1.0)
                data.Settings.CardOpacity = 0.82;
            if (data.Settings.PanelWidth < 300 || data.Settings.PanelWidth > 540)
                data.Settings.PanelWidth = 375;
            if (double.IsNaN(data.Settings.NoteZoom) || data.Settings.NoteZoom < 0.70 || data.Settings.NoteZoom > 2.50)
                data.Settings.NoteZoom = 1.0;
            if (string.IsNullOrEmpty(data.Settings.WallpaperMode))
                data.Settings.WallpaperMode = "PhysicsToy";
            if (data.Notes.Count == 0)
            {
                NoteItem note = new NoteItem { Title = "📌 隨手記事", Content = "" };
                data.Notes.Add(note);
                data.ActiveNoteId = note.Id;
            }
            if (string.IsNullOrEmpty(data.ActiveNoteId))
                data.ActiveNoteId = data.Notes[0].Id;

            string fallbackTs = "2026-12-01T00:00:00.000Z";
            foreach (TodoItem t in data.Todos)
            {
                t.NormalizeDateRange();
                if (string.IsNullOrEmpty(t.UpdatedAt)) t.UpdatedAt = fallbackTs;
            }
            foreach (CalendarEvent ev in data.Events)
                if (string.IsNullOrEmpty(ev.UpdatedAt)) ev.UpdatedAt = fallbackTs;
            foreach (NoteItem n in data.Notes)
                if (string.IsNullOrEmpty(n.SyncUpdatedAt)) n.SyncUpdatedAt = fallbackTs;
            foreach (AppShortcutItem sc in data.AppShortcuts)
            {
                if (string.IsNullOrEmpty(sc.Id)) sc.Id = Guid.NewGuid().ToString("N");
                if (sc.Name == null) sc.Name = "";
                if (sc.TargetPath == null) sc.TargetPath = "";
                if (sc.Arguments == null) sc.Arguments = "";
                if (sc.CustomIconPath == null) sc.CustomIconPath = "";
                if (sc.IconEmoji == null) sc.IconEmoji = "";
                if (sc.Hotkey == null) sc.Hotkey = "";
            }

            return data;
        }

        internal static AppData CreateDefaultData()
        {
            string today = DateTime.Today.ToString("yyyy-MM-dd");
            string tomorrow = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
            string rangeEnd = DateTime.Today.AddDays(4).ToString("yyyy-MM-dd");

            AppData data = new AppData();

            data.Todos.Add(new TodoItem
            {
                Title = "本週專案衝刺（支援 12-1 至 12-6 跨日區間）",
                IsImportant = true,
                StartDate = today,
                DueDate = rangeEnd
            });
            data.Todos.Add(new TodoItem
            {
                Title = "整理今日工作重點與優先順序",
                IsImportant = false,
                DueDate = today
            });
            data.Todos.Add(new TodoItem
            {
                Title = "點兩下文字即可編輯，右側按鈕可調整日期區間",
                IsCompleted = true,
                DueDate = today,
                CompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });

            data.Events.Add(new CalendarEvent
            {
                Date = today,
                Time = "10:00-11:30",
                Title = "設計同步會議 · 會議室 A",
                ColorKey = "blue"
            });
            data.Events.Add(new CalendarEvent
            {
                Date = today,
                Time = "14:00",
                Title = "查看今日進度與筆記",
                ColorKey = "red"
            });
            data.Events.Add(new CalendarEvent
            {
                Date = tomorrow,
                Time = "09:30",
                Title = "明日計畫安排",
                ColorKey = "green"
            });

            NoteItem pinNote = new NoteItem
            {
                Title = "📌 歡迎指南",
                Content = "# 歡迎使用 DeskMemoWallpaper\n**隨時記下重點** · ==螢光標記== · !!重要提醒!!\n\n- [ ] 直接點擊方框打勾（點文字即可編輯）\n- [x] 點右上方 `?` 查看所有特殊文字語法\n> 快捷鍵：`Ctrl+Alt+D` 叫回桌面 · `Ctrl+Alt+L` 鎖定解鎖"
            };
            NoteItem ideaNote = new NoteItem
            {
                Title = "💡 靈感備忘",
                Content = "在這裡記錄臨時想法、會議筆記或待查資料..."
            };
            data.Notes.Add(pinNote);
            data.Notes.Add(ideaNote);
            data.ActiveNoteId = pinNote.Id;

            return data;
        }
    }
}
