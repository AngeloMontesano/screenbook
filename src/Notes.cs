using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenshotDashboard
{
    // Per-screenshot information the user adds: memo text, favourite star and tags. One small JSON file.
    public sealed class NoteStore
    {
        sealed class Info
        {
            public string Text = "";
            public bool Fav;
            public List<string> Tags = new List<string>();
            public bool IsEmpty { get { return Text.Length == 0 && !Fav && Tags.Count == 0; } }
        }

        readonly object sync = new object();
        Dictionary<string, Info> items = new Dictionary<string, Info>();

        public static string FilePath { get { return Path.Combine(Paths.Roaming, "notes.json"); } }

        public void Load()
        {
            try
            {
                if (File.Exists(FilePath)) LoadJson(Json.ReadShared(FilePath));
            }
            catch (Exception ex) { Errors.Log(ex, "Loading notes"); }
        }

        public void LoadJson(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            var fresh = new Dictionary<string, Info>();
            if (root != null)
            {
                foreach (var kv in root)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d == null) continue;
                    var info = new Info { Text = Json.Str(d, "text"), Fav = Json.Str(d, "fav") == "True" };
                    var tags = Json.Get(d, "tags") as IEnumerable;
                    if (tags != null && !(tags is string))
                        foreach (object t in tags) AddTagTo(info, Convert.ToString(t));
                    if (!info.IsEmpty) fresh[kv.Key] = info;
                }
            }
            lock (sync) items = fresh;
        }

        Info Find(string id)
        {
            Info info;
            return items.TryGetValue(id, out info) ? info : null;
        }

        public string Get(string id) { lock (sync) { var i = Find(id); return i == null ? "" : i.Text; } }
        public bool IsFavorite(string id) { lock (sync) { var i = Find(id); return i != null && i.Fav; } }
        public List<string> Tags(string id) { lock (sync) { var i = Find(id); return i == null ? new List<string>() : new List<string>(i.Tags); } }

        public void Set(string id, string text)
        {
            Update(new[] { id }, info => info.Text = (text ?? "").Trim());
        }

        public void SetFavorite(IEnumerable<string> ids, bool fav)
        {
            Update(ids, info => info.Fav = fav);
        }

        public void SetTags(string id, IEnumerable<string> tags)
        {
            Update(new[] { id }, info =>
            {
                info.Tags.Clear();
                foreach (string t in tags) AddTagTo(info, t);
            });
        }

        public void AddTag(IEnumerable<string> ids, string tag)
        {
            Update(ids, info => AddTagTo(info, tag));
        }

        // Moving a file changes its id; carry the user's information over.
        public void Rename(string oldId, string newId)
        {
            Update(new string[0], null, () =>
            {
                Info info = Find(oldId);
                if (info == null) return;
                items.Remove(oldId);
                items[newId] = info;
            });
        }

        static void AddTagTo(Info info, string tag)
        {
            tag = (tag ?? "").Trim();
            if (tag.Length == 0 || tag.Length > 40) return;
            if (!info.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase))) info.Tags.Add(tag);
        }

        // A deleted screenshot takes its memo, star and tags with it.
        public void Remove(IEnumerable<string> ids)
        {
            Update(new string[0], null, () => { foreach (string id in ids) items.Remove(id); });
        }

        // Written under the lock: a slower writer with an older snapshot must not overwrite a newer file.
        void Update(IEnumerable<string> ids, Action<Info> change, Action extra = null)
        {
            lock (sync)
            {
                foreach (string id in ids)
                {
                    Info info = Find(id) ?? new Info();
                    change(info);
                    if (info.IsEmpty) items.Remove(id);
                    else items[id] = info;
                }
                if (extra != null) extra();
                string json = Json.Serialize(items.ToDictionary(kv => kv.Key, kv => (object)new Dictionary<string, object>
                {
                    { "text", kv.Value.Text }, { "fav", kv.Value.Fav }, { "tags", kv.Value.Tags }
                }));
                Json.WriteAtomic(FilePath, json);
            }
        }
    }
}
