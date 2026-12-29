using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Screenbook
{
    // What the library window remembers by itself: view, tile size, last used editor values. The browser's own
    // storage belongs to an address, and the port in it changes with every start.
    public sealed class UiPrefs
    {
        // Keys used by web\main.js and web\editor.js; anything else is ignored.
        static readonly string[] Keys = { "view-mode", "card-size", "guide-format", "combine-options", "editor-defaults", "editor-tools-wide" };
        const int MaxLength = 8192;

        readonly object sync = new object();
        Dictionary<string, string> values = new Dictionary<string, string>();

        public static string FilePath { get { return Path.Combine(Paths.Roaming, "ui.json"); } }

        public void Load()
        {
            try
            {
                if (File.Exists(FilePath)) LoadJson(Json.ReadShared(FilePath));
            }
            catch (Exception ex) { Errors.Log(ex, "Loading view settings"); }
        }

        public void LoadJson(string json)
        {
            var fresh = Accepted(Json.Parse(json) as Dictionary<string, object>);
            lock (sync) values = fresh;
        }

        public Dictionary<string, string> Snapshot()
        {
            lock (sync) return new Dictionary<string, string>(values);
        }

        // Only the given keys change.
        public void Merge(Dictionary<string, object> changes)
        {
            lock (sync)
            {
                foreach (var kv in Accepted(changes)) values[kv.Key] = kv.Value;
                Json.WriteAtomic(FilePath, Json.Serialize(values));
            }
        }

        static Dictionary<string, string> Accepted(Dictionary<string, object> source)
        {
            var result = new Dictionary<string, string>();
            if (source == null) return result;
            foreach (var kv in source)
            {
                string text = kv.Value as string;
                if (text != null && text.Length <= MaxLength && Keys.Contains(kv.Key)) result[kv.Key] = text;
            }
            return result;
        }
    }
}
