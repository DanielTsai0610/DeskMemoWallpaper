using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace DeskMemoWallpaper
{
    public class SyncPayload
    {
        public List<TodoItem> Todos { get; set; }
        public List<CalendarEvent> Events { get; set; }
        public List<NoteItem> Notes { get; set; }
        public List<DeletedRecord> DeletedItems { get; set; }
        public string ActiveNoteId { get; set; }
        public string SyncedAt { get; set; }
    }

    public static class GistSyncService
    {
        private const string GistFileName = "deskmemo-data.json";
        private static int _syncInProgress = 0;

        static GistSyncService()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public static void CreatePrivateGistAsync(string token, AppData localData, Action<bool, string, string> callback)
        {
            string trimmedToken = (token ?? "").Trim();
            SyncPayload localSnapshot = SnapshotPayload(localData);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(trimmedToken))
                    {
                        if (callback != null) callback(false, "", "請先輸入 GitHub Token");
                        return;
                    }

                    JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    string contentJson = js.Serialize(localSnapshot);

                    Dictionary<string, object> filesObj = new Dictionary<string, object>();
                    Dictionary<string, object> fileEntry = new Dictionary<string, object>();
                    fileEntry["content"] = contentJson;
                    filesObj[GistFileName] = fileEntry;

                    Dictionary<string, object> bodyObj = new Dictionary<string, object>();
                    bodyObj["description"] = "DeskMemoWallpaper Cloud Sync Data";
                    bodyObj["public"] = false;
                    bodyObj["files"] = filesObj;

                    string reqJson = js.Serialize(bodyObj);
                    string respJson = HttpRequest("POST", "https://api.github.com/gists", trimmedToken, reqJson);

                    Dictionary<string, object> resp = js.Deserialize<Dictionary<string, object>>(respJson);
                    string gistId = resp != null && resp.ContainsKey("id") ? (resp["id"] as string) : "";
                    if (string.IsNullOrEmpty(gistId))
                    {
                        if (callback != null) callback(false, "", "建立 Gist 失敗：未取得 Gist ID");
                        return;
                    }
                    if (callback != null) callback(true, gistId, "已建立私密雲端同步 Gist");
                }
                catch (Exception ex)
                {
                    if (callback != null) callback(false, "", "建立失敗：" + ExtractHttpError(ex));
                }
            });
        }

        public static void SyncNowAsync(AppData localData, Action<bool, bool, SyncPayload, string> callback)
        {
            if (localData == null || localData.Settings == null) return;
            string token = (localData.Settings.GithubToken ?? "").Trim();
            string gistId = (localData.Settings.GistId ?? "").Trim();
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(gistId))
            {
                if (callback != null) callback(false, false, null, "未設定 Token 或 Gist ID");
                return;
            }

            if (Interlocked.CompareExchange(ref _syncInProgress, 1, 0) != 0)
                return;

            SyncPayload localSnapshot = SnapshotPayload(localData);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    string getJson = HttpRequest("GET", "https://api.github.com/gists/" + gistId, token, null);
                    Dictionary<string, object> gistResp = js.Deserialize<Dictionary<string, object>>(getJson);

                    SyncPayload remote = null;
                    if (gistResp != null && gistResp.ContainsKey("files"))
                    {
                        Dictionary<string, object> files = gistResp["files"] as Dictionary<string, object>;
                        if (files != null && files.ContainsKey(GistFileName))
                        {
                            Dictionary<string, object> fileObj = files[GistFileName] as Dictionary<string, object>;
                            string rawContent = fileObj != null && fileObj.ContainsKey("content") ? (fileObj["content"] as string) : null;
                            if (!string.IsNullOrWhiteSpace(rawContent))
                            {
                                remote = js.Deserialize<SyncPayload>(rawContent);
                            }
                        }
                    }

                    bool localChanged = false;
                    bool pushNeeded = false;
                    SyncPayload mergedPayload;
                    if (remote != null)
                    {
                        mergedPayload = MergePayloads(localSnapshot, remote, out localChanged, out pushNeeded);
                    }
                    else
                    {
                        mergedPayload = localSnapshot;
                        mergedPayload.SyncedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                        pushNeeded = true;
                    }

                    if (pushNeeded)
                    {
                        mergedPayload.SyncedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                        string contentJson = js.Serialize(mergedPayload);

                        Dictionary<string, object> filesObj = new Dictionary<string, object>();
                        Dictionary<string, object> fileEntry = new Dictionary<string, object>();
                        fileEntry["content"] = contentJson;
                        filesObj[GistFileName] = fileEntry;

                        Dictionary<string, object> bodyObj = new Dictionary<string, object>();
                        bodyObj["files"] = filesObj;

                        HttpRequest("PATCH", "https://api.github.com/gists/" + gistId, token, js.Serialize(bodyObj));
                    }

                    string timeStr = DateTime.Now.ToString("HH:mm:ss");
                    if (callback != null) callback(true, localChanged, mergedPayload, "已同步 " + timeStr);
                }
                catch (Exception ex)
                {
                    if (callback != null) callback(false, false, null, "同步失敗：" + ExtractHttpError(ex));
                }
                finally
                {
                    Interlocked.Exchange(ref _syncInProgress, 0);
                }
            });
        }

        public static SyncPayload SnapshotPayload(AppData data)
        {
            SyncPayload raw = BuildPayload(data);
            JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            return js.Deserialize<SyncPayload>(js.Serialize(raw));
        }

        private static SyncPayload BuildPayload(AppData data)
        {
            return new SyncPayload
            {
                Todos = data != null && data.Todos != null ? data.Todos : new List<TodoItem>(),
                Events = data != null && data.Events != null ? data.Events : new List<CalendarEvent>(),
                Notes = data != null && data.Notes != null ? data.Notes : new List<NoteItem>(),
                DeletedItems = data != null && data.DeletedItems != null ? data.DeletedItems : new List<DeletedRecord>(),
                ActiveNoteId = data != null ? (data.ActiveNoteId ?? "") : "",
                SyncedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
            };
        }

        public static bool ApplyMergedPayloadToLocal(AppData local, SyncPayload mergedFromSync, out bool needsRePush)
        {
            SyncPayload currentSnap = BuildPayload(local);
            bool localChanged;
            SyncPayload finalMerged = MergePayloads(currentSnap, mergedFromSync, out localChanged, out needsRePush);
            local.Todos = finalMerged.Todos;
            local.Events = finalMerged.Events;
            local.Notes = finalMerged.Notes;
            local.DeletedItems = finalMerged.DeletedItems;
            local.ActiveNoteId = finalMerged.ActiveNoteId;
            DataStore.Normalize(local);
            return localChanged;
        }

        public static SyncPayload MergePayloads(SyncPayload local, SyncPayload remote, out bool localChanged, out bool pushNeeded)
        {
            localChanged = false;
            pushNeeded = false;

            // 1. Merge DeletedItems tombstones
            Dictionary<string, string> localDelMap = new Dictionary<string, string>();
            Dictionary<string, string> remoteDelMap = new Dictionary<string, string>();
            Dictionary<string, string> deletedMap = new Dictionary<string, string>();

            if (local != null && local.DeletedItems != null)
            {
                foreach (DeletedRecord d in local.DeletedItems)
                {
                    if (!string.IsNullOrEmpty(d.Id))
                    {
                        localDelMap[d.Id] = d.DeletedAt ?? "";
                        deletedMap[d.Id] = d.DeletedAt ?? "";
                    }
                }
            }
            if (remote != null && remote.DeletedItems != null)
            {
                foreach (DeletedRecord d in remote.DeletedItems)
                {
                    if (string.IsNullOrEmpty(d.Id)) continue;
                    string ts = d.DeletedAt ?? "";
                    string prevRemote;
                    if (!remoteDelMap.TryGetValue(d.Id, out prevRemote) || CompareIso(ts, prevRemote) > 0)
                        remoteDelMap[d.Id] = ts;

                    string existing;
                    if (!deletedMap.TryGetValue(d.Id, out existing) || CompareIso(ts, existing) > 0)
                    {
                        deletedMap[d.Id] = ts;
                        localChanged = true;
                    }
                }
            }
            foreach (KeyValuePair<string, string> kv in localDelMap)
            {
                string rTs;
                if (!remoteDelMap.TryGetValue(kv.Key, out rTs) || CompareIso(kv.Value, rTs) > 0)
                    pushNeeded = true;
            }

            List<DeletedRecord> mergedDeleted = new List<DeletedRecord>();
            foreach (KeyValuePair<string, string> kv in deletedMap)
                mergedDeleted.Add(new DeletedRecord { Id = kv.Key, DeletedAt = kv.Value });
            mergedDeleted.Sort(delegate(DeletedRecord a, DeletedRecord b)
            {
                return CompareIso(b.DeletedAt, a.DeletedAt);
            });
            if (mergedDeleted.Count > 600)
                mergedDeleted.RemoveRange(600, mergedDeleted.Count - 600);

            // 2. Merge Todos
            Dictionary<string, TodoItem> remoteTodoMap = new Dictionary<string, TodoItem>();
            if (remote != null && remote.Todos != null)
            {
                foreach (TodoItem rt in remote.Todos)
                {
                    if (rt != null && !string.IsNullOrEmpty(rt.Id))
                        remoteTodoMap[rt.Id] = rt;
                }
            }
            Dictionary<string, TodoItem> todoMap = new Dictionary<string, TodoItem>();
            if (local != null && local.Todos != null)
            {
                foreach (TodoItem t in local.Todos)
                {
                    if (t == null || string.IsNullOrEmpty(t.Id)) continue;
                    if (IsDeletedAfter(t.Id, t.UpdatedAt, deletedMap))
                    {
                        localChanged = true;
                        continue;
                    }
                    todoMap[t.Id] = t;
                    if (!remoteTodoMap.ContainsKey(t.Id))
                        pushNeeded = true;
                }
            }
            if (remote != null && remote.Todos != null)
            {
                foreach (TodoItem rt in remote.Todos)
                {
                    if (rt == null || string.IsNullOrEmpty(rt.Id)) continue;
                    if (IsDeletedAfter(rt.Id, rt.UpdatedAt, deletedMap))
                    {
                        pushNeeded = true;
                        continue;
                    }
                    TodoItem lt;
                    if (!todoMap.TryGetValue(rt.Id, out lt))
                    {
                        todoMap[rt.Id] = rt;
                        localChanged = true;
                    }
                    else
                    {
                        int cmp = CompareIso(rt.UpdatedAt, lt.UpdatedAt);
                        if (cmp > 0)
                        {
                            todoMap[rt.Id] = rt;
                            localChanged = true;
                        }
                        else if (cmp < 0)
                        {
                            pushNeeded = true;
                        }
                    }
                }
            }

            // 3. Merge Events
            Dictionary<string, CalendarEvent> remoteEvMap = new Dictionary<string, CalendarEvent>();
            if (remote != null && remote.Events != null)
            {
                foreach (CalendarEvent re in remote.Events)
                {
                    if (re != null && !string.IsNullOrEmpty(re.Id))
                        remoteEvMap[re.Id] = re;
                }
            }
            Dictionary<string, CalendarEvent> evMap = new Dictionary<string, CalendarEvent>();
            if (local != null && local.Events != null)
            {
                foreach (CalendarEvent ev in local.Events)
                {
                    if (ev == null || string.IsNullOrEmpty(ev.Id)) continue;
                    if (IsDeletedAfter(ev.Id, ev.UpdatedAt, deletedMap))
                    {
                        localChanged = true;
                        continue;
                    }
                    evMap[ev.Id] = ev;
                    if (!remoteEvMap.ContainsKey(ev.Id))
                        pushNeeded = true;
                }
            }
            if (remote != null && remote.Events != null)
            {
                foreach (CalendarEvent re in remote.Events)
                {
                    if (re == null || string.IsNullOrEmpty(re.Id)) continue;
                    if (IsDeletedAfter(re.Id, re.UpdatedAt, deletedMap))
                    {
                        pushNeeded = true;
                        continue;
                    }
                    CalendarEvent le;
                    if (!evMap.TryGetValue(re.Id, out le))
                    {
                        evMap[re.Id] = re;
                        localChanged = true;
                    }
                    else
                    {
                        int cmp = CompareIso(re.UpdatedAt, le.UpdatedAt);
                        if (cmp > 0)
                        {
                            evMap[re.Id] = re;
                            localChanged = true;
                        }
                        else if (cmp < 0)
                        {
                            pushNeeded = true;
                        }
                    }
                }
            }

            // 4. Merge Notes
            Dictionary<string, NoteItem> remoteNoteMap = new Dictionary<string, NoteItem>();
            if (remote != null && remote.Notes != null)
            {
                foreach (NoteItem rn in remote.Notes)
                {
                    if (rn != null && !string.IsNullOrEmpty(rn.Id))
                        remoteNoteMap[rn.Id] = rn;
                }
            }
            Dictionary<string, NoteItem> noteMap = new Dictionary<string, NoteItem>();
            if (local != null && local.Notes != null)
            {
                foreach (NoteItem n in local.Notes)
                {
                    if (n == null || string.IsNullOrEmpty(n.Id)) continue;
                    if (IsDeletedAfter(n.Id, n.SyncUpdatedAt, deletedMap))
                    {
                        localChanged = true;
                        continue;
                    }
                    noteMap[n.Id] = n;
                    if (!remoteNoteMap.ContainsKey(n.Id))
                        pushNeeded = true;
                }
            }
            if (remote != null && remote.Notes != null)
            {
                foreach (NoteItem rn in remote.Notes)
                {
                    if (rn == null || string.IsNullOrEmpty(rn.Id)) continue;
                    if (IsDeletedAfter(rn.Id, rn.SyncUpdatedAt, deletedMap))
                    {
                        pushNeeded = true;
                        continue;
                    }
                    NoteItem ln;
                    if (!noteMap.TryGetValue(rn.Id, out ln))
                    {
                        noteMap[rn.Id] = rn;
                        localChanged = true;
                    }
                    else
                    {
                        int cmp = CompareIso(rn.SyncUpdatedAt, ln.SyncUpdatedAt);
                        if (cmp > 0)
                        {
                            noteMap[rn.Id] = rn;
                            localChanged = true;
                        }
                        else if (cmp < 0)
                        {
                            pushNeeded = true;
                        }
                    }
                }
            }

            List<NoteItem> mergedNotes = new List<NoteItem>(noteMap.Values);
            if (mergedNotes.Count == 0)
            {
                mergedNotes.Add(new NoteItem { Title = "📌 隨手記事", Content = "" });
                localChanged = true;
                pushNeeded = true;
            }

            string localActive = local != null ? (local.ActiveNoteId ?? "") : "";
            string remoteActive = remote != null ? (remote.ActiveNoteId ?? "") : "";
            string activeNoteId = !string.IsNullOrEmpty(localActive) ? localActive : remoteActive;
            bool activeExists = false;
            for (int i = 0; i < mergedNotes.Count; i++)
            {
                if (mergedNotes[i].Id == activeNoteId)
                {
                    activeExists = true;
                    break;
                }
            }
            if (!activeExists)
                activeNoteId = mergedNotes[0].Id;

            if (!string.Equals(localActive, activeNoteId, StringComparison.Ordinal))
                localChanged = true;

            return new SyncPayload
            {
                Todos = new List<TodoItem>(todoMap.Values),
                Events = new List<CalendarEvent>(evMap.Values),
                Notes = mergedNotes,
                DeletedItems = mergedDeleted,
                ActiveNoteId = activeNoteId,
                SyncedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
            };
        }

        private static bool IsDeletedAfter(string id, string itemUpdatedAt, Dictionary<string, string> deletedMap)
        {
            string delAt;
            if (!deletedMap.TryGetValue(id, out delAt)) return false;
            return CompareIso(delAt, itemUpdatedAt) >= 0;
        }

        private static int CompareIso(string a, string b)
        {
            string sa = a ?? "";
            string sb = b ?? "";
            return string.CompareOrdinal(sa, sb);
        }

        private static string HttpRequest(string method, string url, string token, string jsonBody)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = "DeskMemoWallpaper/1.0";
            req.Accept = "application/vnd.github+json";
            req.Headers["Authorization"] = "Bearer " + token;
            req.Headers["X-GitHub-Api-Version"] = "2022-11-28";
            req.Timeout = 15000;

            if (jsonBody != null)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(jsonBody);
                req.ContentType = "application/json; charset=utf-8";
                req.ContentLength = bytes.Length;
                using (Stream s = req.GetRequestStream())
                {
                    s.Write(bytes, 0, bytes.Length);
                }
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static string ExtractHttpError(Exception ex)
        {
            WebException wex = ex as WebException;
            if (wex != null && wex.Response != null)
            {
                try
                {
                    using (WebResponse errResp = wex.Response)
                    using (Stream respStream = errResp.GetResponseStream())
                    using (StreamReader sr = new StreamReader(respStream, Encoding.UTF8))
                    {
                        string body = sr.ReadToEnd();
                        if (body.Length > 140) body = body.Substring(0, 140);
                        return ((HttpWebResponse)errResp).StatusCode + " " + body;
                    }
                }
                catch { }
            }
            return ex.Message;
        }
    }
}
