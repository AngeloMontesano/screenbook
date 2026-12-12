using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenshotDashboard
{
    // Global hotkeys via RegisterHotKey on a hidden window owned by the UI thread.
    sealed class HotkeyManager : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        const int WM_HOTKEY = 0x0312;
        const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

        readonly Dictionary<int, string> actions = new Dictionary<int, string>();
        int nextId = 1;

        public event Action<string> Pressed;

        public HotkeyManager()
        {
            CreateHandle(new CreateParams());
        }

        // Returns action -> error message for hotkeys that could not be registered.
        public Dictionary<string, string> Register(Dictionary<string, string> hotkeys)
        {
            UnregisterAll();
            var errors = new Dictionary<string, string>();
            foreach (var kv in hotkeys)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) continue;
                uint mods, vk;
                if (!TryParse(kv.Value, out mods, out vk))
                {
                    errors[kv.Key] = L.T("Ungültige Tastenkombination");
                    continue;
                }
                int id = nextId++;
                if (RegisterHotKey(Handle, id, mods | MOD_NOREPEAT, vk)) actions[id] = kv.Key;
                else errors[kv.Key] = L.T("Von anderem Programm belegt");
            }
            return errors;
        }

        void UnregisterAll()
        {
            foreach (int id in actions.Keys) UnregisterHotKey(Handle, id);
            actions.Clear();
        }

        public static bool TryParse(string text, out uint mods, out uint vk)
        {
            mods = 0;
            vk = 0;
            foreach (string raw in text.Split('+'))
            {
                string part = raw.Trim();
                switch (part.ToLowerInvariant())
                {
                    case "ctrl": case "control": mods |= MOD_CONTROL; continue;
                    case "alt": mods |= MOD_ALT; continue;
                    case "shift": mods |= MOD_SHIFT; continue;
                    case "win": case "windows": case "meta": mods |= MOD_WIN; continue;
                    case "print": case "prtsc": case "prtscn": part = "PrintScreen"; break;
                }
                if (part.Length == 1 && char.IsDigit(part[0])) part = "D" + part;
                Keys key;
                if (!Enum.TryParse(part, true, out key) || vk != 0) return false;
                vk = (uint)key;
            }
            return vk != 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                string action;
                if (actions.TryGetValue(m.WParam.ToInt32(), out action))
                {
                    var handler = Pressed;
                    if (handler != null) handler(action);
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            UnregisterAll();
            DestroyHandle();
        }
    }
}
