using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenshotDashboard
{
    // Windows.Media.Ocr is called through reflection: the in-box C# 5 compiler
    // cannot bind the split WinRT metadata in System32\WinMetadata statically.
    public sealed class OcrService
    {
        readonly object gate = new object();
        volatile bool initialized;
        object engine;            // engine of the Windows display language
        string engineTag;
        // Every installed OCR language: tag -> engine, plus display names in install order.
        readonly Dictionary<string, object> engines = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        readonly List<KeyValuePair<string, string>> languages = new List<KeyValuePair<string, string>>();
        volatile string mode = "auto";
        MethodInfo asTask;
        Type engineT, fileT, accessT, streamT, decoderT, bitmapT, resultT, lineT, wordT;
        int maxDim = 10000;

        public string Error { get; private set; }
        public bool IsAvailable { get { return initialized && engine != null; } }

        // "auto" picks the language per image (German or English text); otherwise a language tag such as "de-DE".
        public void SetMode(string value) { mode = string.IsNullOrWhiteSpace(value) ? "auto" : value; }

        public List<KeyValuePair<string, string>> Languages
        {
            get { lock (gate) { Init(); return new List<KeyValuePair<string, string>>(languages); } }
        }

        // Shown in the status bar and stored with each OCR result.
        public string Language
        {
            get
            {
                if (!initialized || engine == null) return null;
                string fixedName = languages.Where(l => l.Key.Equals(mode, StringComparison.OrdinalIgnoreCase)).Select(l => l.Value).FirstOrDefault();
                if (fixedName != null) return fixedName;
                return languages.Count > 1 ? string.Join(" + ", languages.Select(l => ShortName(l.Value))) : languages[0].Value;
            }
        }

        static string ShortName(string display)
        {
            int p = display.IndexOf(" (", StringComparison.Ordinal);
            return p > 0 ? display.Substring(0, p) : display;
        }

        static Type WinRt(string name, string contract)
        {
            return Type.GetType(name + ", " + contract + ", ContentType=WindowsRuntime", true);
        }

        public void Initialize()
        {
            lock (gate) Init();
        }

        void Init()
        {
            if (initialized) return;
            try
            {
                var ext = Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, " +
                    "Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", true);
                asTask = ext.GetMethods().First(m => m.Name == "AsTask" && m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1");

                engineT = WinRt("Windows.Media.Ocr.OcrEngine", "Windows.Foundation");
                resultT = WinRt("Windows.Media.Ocr.OcrResult", "Windows.Foundation");
                lineT = WinRt("Windows.Media.Ocr.OcrLine", "Windows.Foundation");
                wordT = WinRt("Windows.Media.Ocr.OcrWord", "Windows.Foundation");
                fileT = WinRt("Windows.Storage.StorageFile", "Windows.Storage");
                accessT = WinRt("Windows.Storage.FileAccessMode", "Windows.Storage");
                streamT = WinRt("Windows.Storage.Streams.IRandomAccessStream", "Windows.Storage.Streams");
                decoderT = WinRt("Windows.Graphics.Imaging.BitmapDecoder", "Windows.Graphics");
                bitmapT = WinRt("Windows.Graphics.Imaging.SoftwareBitmap", "Windows.Graphics");
                var languageT = WinRt("Windows.Globalization.Language", "Windows.Globalization");

                maxDim = Convert.ToInt32(engineT.GetProperty("MaxImageDimension").GetValue(null, null));
                engine = engineT.GetMethod("TryCreateFromUserProfileLanguages").Invoke(null, null);
                if (engine == null)
                {
                    Error = "In Windows ist keine Sprache für die Texterkennung installiert (Einstellungen > Zeit und Sprache > Sprache).";
                }
                else
                {
                    object lang = engineT.GetProperty("RecognizerLanguage").GetValue(engine, null);
                    engineTag = (string)languageT.GetProperty("LanguageTag").GetValue(lang, null);
                    engines[engineTag] = engine;
                    languages.Add(new KeyValuePair<string, string>(engineTag, (string)languageT.GetProperty("DisplayName").GetValue(lang, null)));

                    var installed = engineT.GetProperty("AvailableRecognizerLanguages").GetValue(null, null) as IEnumerable;
                    foreach (object l in installed ?? new object[0])
                    {
                        string tag = (string)languageT.GetProperty("LanguageTag").GetValue(l, null);
                        if (engines.ContainsKey(tag)) continue;
                        object e = engineT.GetMethod("TryCreateFromLanguage").Invoke(null, new[] { l });
                        if (e == null) continue;
                        engines[tag] = e;
                        languages.Add(new KeyValuePair<string, string>(tag, (string)languageT.GetProperty("DisplayName").GetValue(l, null)));
                    }
                }
            }
            catch (Exception ex)
            {
                Error = "Windows-Texterkennung nicht verfügbar: " + Errors.Message(ex);
                Errors.Log(ex, "OCR init");
            }
            initialized = true;
        }

        public string Recognize(string path)
        {
            return string.Join("\n", RecognizeLines(path).Select(l => l.Text));
        }

        // Lines with the position of every word, in pixels of the original image.
        public List<OcrLineBox> RecognizeLines(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("Bilddatei nicht gefunden", path);
            lock (gate)
            {
                Init();
                if (engine == null) throw new InvalidOperationException(Error ?? "Texterkennung nicht verfügbar");

                int w = 0, h = 0;
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var img = Image.FromStream(fs, false, false))
                    {
                        w = img.Width;
                        h = img.Height;
                    }
                }
                catch { }

                object chosen;
                if (mode != "auto" && engines.TryGetValue(mode, out chosen)) return Run(chosen, path, w, h);

                var lines = Run(engine, path, w, h);
                if (engines.Count < 2) return lines;
                // Second pass only when the text clearly reads as the other language.
                string other = GuessLanguage(string.Join(" ", lines.Select(l => l.Text)));
                if (other == null || engineTag.StartsWith(other, StringComparison.OrdinalIgnoreCase)) return lines;
                object alt = engines.Where(kv => kv.Key.StartsWith(other, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Value).FirstOrDefault();
                return alt == null ? lines : Run(alt, path, w, h);
            }
        }

        List<OcrLineBox> Run(object eng, string path, int w, int h)
        {
            return w <= maxDim && h <= maxDim ? RecognizeFile(eng, path, 1.0, 0) : RecognizeTiled(eng, path, w, h);
        }

        static readonly HashSet<string> EnglishWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "the", "and", "to", "of", "is", "you", "for", "with", "this", "that", "are", "on", "your", "be", "not", "can", "from", "have", "will", "all", "by", "or", "it", "settings", "file", "view", "new", "open", "save", "help" };
        static readonly HashSet<string> GermanWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "der", "die", "das", "und", "ist", "nicht", "mit", "für", "ein", "eine", "zu", "auf", "den", "sie", "von", "im", "bitte", "oder", "wird", "werden", "auch", "einstellungen", "datei", "ansicht", "neu", "öffnen", "speichern", "hilfe", "aus", "bei" };

        // "en", "de" or null when there is not enough text to tell.
        static string GuessLanguage(string text)
        {
            int en = 0, de = 0;
            foreach (string raw in text.Split(new[] { ' ', '\t', ',', '.', ':', ';', '(', ')', '"', '!', '?' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (EnglishWords.Contains(raw)) en++;
                if (GermanWords.Contains(raw)) de++;
                if (raw.IndexOfAny(new[] { 'ä', 'ö', 'ü', 'ß', 'Ä', 'Ö', 'Ü' }) >= 0) de++;
            }
            if (en >= 3 && en > de * 2) return "en";
            if (de >= 3 && de > en * 2) return "de";
            return null;
        }

        object Await(object operation, Type resultType)
        {
            var task = (Task)asTask.MakeGenericMethod(resultType).Invoke(null, new[] { operation });
            try { task.Wait(); }
            catch (AggregateException ae) { throw Errors.Unwrap(ae); }
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }

        // scale / offsetY map coordinates of a scaled band back to the original image.
        List<OcrLineBox> RecognizeFile(object eng, string path, double scale, int offsetY)
        {
            object file = Await(fileT.GetMethod("GetFileFromPathAsync").Invoke(null, new object[] { Path.GetFullPath(path) }), fileT);
            object stream = Await(fileT.GetMethod("OpenAsync", new[] { accessT }).Invoke(file, new[] { Enum.ToObject(accessT, 0) }), streamT);
            try
            {
                object decoder = Await(decoderT.GetMethod("CreateAsync", new[] { streamT }).Invoke(null, new[] { stream }), decoderT);
                object bitmap = Await(decoderT.GetMethod("GetSoftwareBitmapAsync", Type.EmptyTypes).Invoke(decoder, null), bitmapT);
                try
                {
                    object result = Await(engineT.GetMethod("RecognizeAsync").Invoke(eng, new[] { bitmap }), resultT);
                    var lines = new List<OcrLineBox>();
                    var all = resultT.GetProperty("Lines").GetValue(result, null) as IEnumerable;
                    if (all == null) return lines;
                    foreach (object line in all)
                    {
                        var box = new OcrLineBox { Text = (string)lineT.GetProperty("Text").GetValue(line, null) };
                        var words = lineT.GetProperty("Words").GetValue(line, null) as IEnumerable;
                        if (words != null)
                        {
                            foreach (object word in words)
                            {
                                object rect = wordT.GetProperty("BoundingRect").GetValue(word, null);
                                Type rt = rect.GetType();
                                box.Words.Add(new OcrWordBox
                                {
                                    Text = (string)wordT.GetProperty("Text").GetValue(word, null),
                                    X = Convert.ToDouble(rt.GetProperty("X").GetValue(rect, null)) / scale,
                                    Y = Convert.ToDouble(rt.GetProperty("Y").GetValue(rect, null)) / scale + offsetY,
                                    W = Convert.ToDouble(rt.GetProperty("Width").GetValue(rect, null)) / scale,
                                    H = Convert.ToDouble(rt.GetProperty("Height").GetValue(rect, null)) / scale
                                });
                            }
                        }
                        lines.Add(box);
                    }
                    return lines;
                }
                finally
                {
                    var bitmapDisposable = bitmap as IDisposable;
                    if (bitmapDisposable != null) bitmapDisposable.Dispose();
                }
            }
            finally
            {
                var streamDisposable = stream as IDisposable;
                if (streamDisposable != null) streamDisposable.Dispose();
            }
        }

        // Scrolling captures exceed the OCR size limit: recognize them in horizontal bands.
        List<OcrLineBox> RecognizeTiled(object eng, string path, int w, int h)
        {
            double scale = w > maxDim ? (maxDim - 1) / (double)w : 1.0;
            int band = Math.Max(1, (int)(4000 / scale));
            var parts = new List<OcrLineBox>();
            using (var src = Imaging.Load(path))
            {
                for (int y = 0; y < h; y += band)
                {
                    int bandH = Math.Min(band, h - y);
                    int dw = Math.Max(1, (int)(w * scale));
                    int dh = Math.Max(1, (int)(bandH * scale));
                    string tmp = Path.Combine(Path.GetTempPath(), "sd-ocr-" + Guid.NewGuid().ToString("N") + ".png");
                    try
                    {
                        using (var tile = new Bitmap(dw, dh, PixelFormat.Format24bppRgb))
                        {
                            using (var g = Graphics.FromImage(tile))
                            {
                                g.Clear(Color.White);
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(src, new Rectangle(0, 0, dw, dh), new Rectangle(0, y, w, bandH), GraphicsUnit.Pixel);
                            }
                            tile.Save(tmp, ImageFormat.Png);
                        }
                        parts.AddRange(RecognizeFile(eng, tmp, scale, y));
                    }
                    finally
                    {
                        try { File.Delete(tmp); } catch { }
                    }
                }
            }
            return parts;
        }
    }

    public sealed class OcrWordBox
    {
        public string Text;
        public double X, Y, W, H;
    }

    public sealed class OcrLineBox
    {
        public string Text;
        public List<OcrWordBox> Words = new List<OcrWordBox>();
    }

    public sealed class OcrIndex
    {
        readonly object sync = new object();
        readonly Dictionary<string, Dictionary<string, object>> entries = new Dictionary<string, Dictionary<string, object>>();
        readonly Timer saveTimer;
        int version;
        bool dirty;

        public OcrIndex()
        {
            saveTimer = new Timer(delegate { Flush(); }, null, Timeout.Infinite, Timeout.Infinite);
        }

        public int Version { get { return version; } }

        public void Load(string greenshotDir)
        {
            // First start: take over the index the earlier tools wrote next to the Greenshot database.
            string path = Paths.OcrIndex;
            if (!File.Exists(path)) path = Path.Combine(greenshotDir ?? "", "ocr-index.json");
            if (!File.Exists(path)) return;
            try
            {
                var root = Json.Parse(Json.ReadShared(path)) as Dictionary<string, object>;
                var src = Json.Get(root, "Entries") as Dictionary<string, object>;
                if (src == null) return;
                lock (sync)
                {
                    foreach (var kv in src)
                    {
                        var e = kv.Value as Dictionary<string, object>;
                        if (e != null) entries[kv.Key] = e;
                    }
                    if (path != Paths.OcrIndex) dirty = true;
                }
                Flush();
            }
            catch (Exception ex) { Errors.Log(ex, "Loading OCR index"); }
        }

        public void ReplaceWith(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            var src = Json.Get(root, "Entries") as Dictionary<string, object>;
            if (src == null) throw new InvalidDataException("Der OCR-Index im Backup ist nicht lesbar");
            lock (sync)
            {
                entries.Clear();
                foreach (var kv in src)
                {
                    var e = kv.Value as Dictionary<string, object>;
                    if (e != null) entries[kv.Key] = e;
                }
                version++;
                dirty = true;
            }
            Flush();
        }

        public bool Contains(string id) { lock (sync) return entries.ContainsKey(id); }

        public void Rename(string oldId, string newId)
        {
            lock (sync)
            {
                Dictionary<string, object> e;
                if (!entries.TryGetValue(oldId, out e)) return;
                entries.Remove(oldId);
                entries[newId] = e;
                version++;
                dirty = true;
            }
            saveTimer.Change(2000, Timeout.Infinite);
        }

        public void Remove(string id)
        {
            lock (sync)
            {
                if (!entries.Remove(id)) return;
                version++;
                dirty = true;
            }
            saveTimer.Change(2000, Timeout.Infinite);
        }

        public int Count { get { lock (sync) return entries.Count; } }

        public Dictionary<string, string> Snapshot()
        {
            lock (sync)
            {
                var d = new Dictionary<string, string>(entries.Count);
                foreach (var kv in entries) d[kv.Key] = Json.Str(kv.Value, "Text");
                return d;
            }
        }

        public void Set(string id, string text, string language)
        {
            lock (sync)
            {
                entries[id] = new Dictionary<string, object>
                {
                    { "Text", text ?? "" },
                    { "ProcessedAt", DateTime.Now.ToString("o") },
                    { "Language", language ?? "" }
                };
                version++;
                dirty = true;
            }
            saveTimer.Change(2000, Timeout.Infinite);
        }

        public void Flush()
        {
            string json;
            lock (sync)
            {
                if (!dirty) return;
                json = Json.Serialize(new Dictionary<string, object> { { "Version", 1 }, { "Entries", entries } });
                dirty = false;
            }
            try { Json.WriteAtomic(Paths.OcrIndex, json); } catch (Exception ex) { Errors.Log(ex, "Saving OCR index"); }
        }
    }

    public sealed class OcrWorker
    {
        readonly Library library;
        readonly OcrIndex index;
        readonly OcrService ocr;
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly HashSet<string> failed = new HashSet<string>();
        volatile bool exiting, runAll, stopRequested;

        public volatile bool AutoEnabled;
        public volatile bool Running;
        public volatile int Done, Total, Failures;
        public volatile string Current;

        public OcrWorker(Library library, OcrIndex index, OcrService ocr)
        {
            this.library = library;
            this.index = index;
            this.ocr = ocr;
        }

        public void Start()
        {
            var thread = new Thread(Loop) { IsBackground = true, Name = "OCR", Priority = ThreadPriority.BelowNormal };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Wake() { signal.Set(); }

        public void RunAll()
        {
            stopRequested = false;
            runAll = true;
            signal.Set();
        }

        public void StopRun()
        {
            runAll = false;
            stopRequested = true;
        }

        public void Stop()
        {
            exiting = true;
            stopRequested = true;
            signal.Set();
        }

        public void ForgetFailure(string id) { lock (failed) failed.Remove(id); }

        void Loop()
        {
            ocr.Initialize();
            signal.Set();
            while (!exiting)
            {
                signal.WaitOne(60000);
                if (exiting) break;
                if (!AutoEnabled && !runAll) continue;
                if (!ocr.IsAvailable) { runAll = false; continue; }

                List<Shot> todo;
                lock (failed)
                    todo = library.Snapshot()
                        .Where(s => !string.IsNullOrEmpty(s.FilePath) && !index.Contains(s.Id) && !failed.Contains(s.Id))
                        .OrderByDescending(s => s.CaptureTime)
                        .ToList();
                if (todo.Count == 0) { runAll = false; continue; }

                stopRequested = false;
                Done = 0;
                Failures = 0;
                Total = todo.Count;
                Running = true;
                foreach (var shot in todo)
                {
                    if (exiting || stopRequested || (!AutoEnabled && !runAll)) break;
                    if (!index.Contains(shot.Id))
                    {
                        Current = string.IsNullOrEmpty(shot.Title) ? Path.GetFileName(shot.FilePath) : shot.Title;
                        try
                        {
                            index.Set(shot.Id, ocr.Recognize(shot.FilePath), ocr.Language);
                        }
                        catch (Exception ex)
                        {
                            lock (failed) failed.Add(shot.Id);
                            Failures++;
                            Errors.Log(ex, "OCR " + shot.FilePath);
                        }
                    }
                    Done++;
                }
                Running = false;
                Current = null;
                runAll = false;
                stopRequested = false;
            }
        }
    }
}
