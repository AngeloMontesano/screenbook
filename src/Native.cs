using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Screenbook
{
    static class Native
    {
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        // Edge app windows (--app=) carry the page title as window text, without the " - Microsoft Edge" suffix.
        public static IntPtr FindAppWindow(string title)
        {
            IntPtr found = IntPtr.Zero;
            var sb = new StringBuilder(256);
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                sb.Length = 0;
                GetClassName(h, sb, sb.Capacity);
                if (sb.ToString() != "Chrome_WidgetWin_1") return true;
                sb.Length = 0;
                GetWindowText(h, sb, sb.Capacity);
                if (sb.ToString() != title) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        public static void Focus(IntPtr hWnd)
        {
            if (IsIconic(hWnd)) ShowWindow(hWnd, 9);
            SetForegroundWindow(hWnd);
        }

        public static void Close(IntPtr hWnd)
        {
            PostMessage(hWnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }
    }

    // The dashboard window belongs to msedge.exe, so Windows would group and pin it as Edge.
    // Giving the window its own AppUserModelID plus relaunch command and icon makes the taskbar
    // show it as a separate app, and pinning it starts Screenbook.exe with its own icon.
    static class TaskbarIdentity
    {
        // Windows shows this ID as the sender of a notification when no Start menu shortcut carries it.
        public const string AppId = "Screenbook";

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
            public PROPERTYKEY(uint pid) { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); this.pid = pid; }
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pointer;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PROPERTYKEY key);
            void GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            void SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            void Commit();
        }

        [DllImport("shell32.dll", PreserveSig = false)]
        static extern void SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SetCurrentProcessExplicitAppUserModelID(string appId);

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT value);

        const uint PID_RelaunchCommand = 2, PID_RelaunchIconResource = 3, PID_RelaunchDisplayName = 4, PID_ID = 5;

        // A Store package already has its own identity; overriding it would detach windows and pins from the
        // package tile and point the relaunch command at a versioned folder that disappears with the next update.
        public static void ForProcess()
        {
            if (Packaging.IsPackaged) return;
            try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { }
        }

        public static void Apply(IntPtr hwnd, string exePath, string displayName)
        {
            if (hwnd == IntPtr.Zero || Packaging.IsPackaged) return;
            IPropertyStore store = null;
            try
            {
                Guid iid = typeof(IPropertyStore).GUID;
                SHGetPropertyStoreForWindow(hwnd, ref iid, out store);
                // The relaunch values only count together with the ID, so the ID goes last.
                Set(store, PID_RelaunchCommand, "\"" + exePath + "\"");
                Set(store, PID_RelaunchDisplayName, displayName);
                Set(store, PID_RelaunchIconResource, exePath + ",0");
                Set(store, PID_ID, AppId);
                store.Commit();
            }
            catch (Exception ex) { Errors.Log(ex, "Taskbar identity"); }
            finally
            {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        static void Set(IPropertyStore store, uint pid, string value)
        {
            var key = new PROPERTYKEY(pid);
            var pv = new PROPVARIANT { vt = 31, pointer = Marshal.StringToCoTaskMemUni(value) }; // VT_LPWSTR
            try { store.SetValue(ref key, ref pv); }
            finally { PropVariantClear(ref pv); }
        }
    }

    // When the exe moves (for example Documents moved into OneDrive), Windows updates the target of pinned and
    // desktop shortcuts but keeps the old icon path, so the icon turns blank. Point such shortcuts at this exe again.
    static class ShortcutRepair
    {
        public static void Run(string exe)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                var roots = new[]
                {
                    System.IO.Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned"),
                    System.IO.Path.Combine(appData, @"Microsoft\Windows\Start Menu\Programs"),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                };
                string exeName = System.IO.Path.GetFileName(exe);
                foreach (string root in roots)
                {
                    if (!System.IO.Directory.Exists(root)) continue;
                    foreach (string lnk in System.IO.Directory.EnumerateFiles(root, "*.lnk", System.IO.SearchOption.AllDirectories))
                    {
                        try { RepairOne(shell, lnk, exe, exeName); }
                        catch (Exception ex) { Errors.Log(ex, "Repairing shortcut " + lnk); }
                    }
                }
                Marshal.ReleaseComObject(shell);
            }
            catch (Exception ex) { Errors.Log(ex, "Repairing shortcuts"); }
        }

        static void RepairOne(object shell, string lnk, string exe, string exeName)
        {
            var flags = System.Reflection.BindingFlags.InvokeMethod;
            object sc = shell.GetType().InvokeMember("CreateShortcut", flags, null, shell, new object[] { lnk });
            try
            {
                Type t = sc.GetType();
                var get = System.Reflection.BindingFlags.GetProperty;
                var set = System.Reflection.BindingFlags.SetProperty;
                string target = (string)t.InvokeMember("TargetPath", get, null, sc, null) ?? "";
                bool ours = string.Equals(target, exe, StringComparison.OrdinalIgnoreCase) ||
                    (!System.IO.File.Exists(target) && (string.Equals(System.IO.Path.GetFileName(target), exeName, StringComparison.OrdinalIgnoreCase) ||
                                                        string.Equals(System.IO.Path.GetFileName(target), Rename.OldExe, StringComparison.OrdinalIgnoreCase)));
                if (!ours) return;
                string icon = (string)t.InvokeMember("IconLocation", get, null, sc, null) ?? "";
                int comma = icon.LastIndexOf(',');
                string iconFile = comma >= 0 ? icon.Substring(0, comma) : icon;
                if (string.Equals(target, exe, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(iconFile, exe, StringComparison.OrdinalIgnoreCase)) return;
                t.InvokeMember("TargetPath", set, null, sc, new object[] { exe });
                t.InvokeMember("WorkingDirectory", set, null, sc, new object[] { System.IO.Path.GetDirectoryName(exe) });
                t.InvokeMember("IconLocation", set, null, sc, new object[] { exe + ",0" });
                t.InvokeMember("Save", flags, null, sc, null);
            }
            finally { Marshal.ReleaseComObject(sc); }
        }
    }

    // Modern Explorer-style folder picker (IFileOpenDialog with FOS_PICKFOLDERS).
    static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class FileOpenDialogCoClass { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr filterSpec);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr bindCtx, ref Guid handler, ref Guid riid, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr bindCtx, [In] ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        const uint FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800;
        const uint SIGDN_FILESYSPATH = 0x80058000;

        public static string Show(IntPtr owner, string initialFolder)
        {
            var dialog = (IFileOpenDialog)new FileOpenDialogCoClass();
            try
            {
                dialog.SetOptions(FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
                dialog.SetTitle("Choose a folder with screenshots");
                if (!string.IsNullOrEmpty(initialFolder) && System.IO.Directory.Exists(initialFolder))
                {
                    try
                    {
                        Guid iid = typeof(IShellItem).GUID;
                        IShellItem folder;
                        SHCreateItemFromParsingName(initialFolder, IntPtr.Zero, ref iid, out folder);
                        dialog.SetFolder(folder);
                    }
                    catch { }
                }
                if (dialog.Show(owner) != 0) return null;
                IShellItem result;
                dialog.GetResult(out result);
                string path;
                result.GetDisplayName(SIGDN_FILESYSPATH, out path);
                return path;
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
