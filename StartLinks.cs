using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// Each shortcut belongs to the executable that created it. Leave an existing
// shortcut alone if another copy of the app is using the same name.
internal static class StartLinks {
    public static string For(string title) {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), title + ".lnk");
    }
    public static void Write(string path, string args, string description, bool create) {
        if (!create && !File.Exists(path)) return;
        string exe = Application.ExecutablePath;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try {
            dynamic shortcut = shell.CreateShortcut(path);
            try {
                if (File.Exists(path) && !String.Equals((string)shortcut.TargetPath, exe, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("This shortcut belongs to another copy of the app. Use that copy to manage it.");
                if (create) {
                    shortcut.TargetPath = exe;
                    shortcut.Arguments = args;
                    shortcut.WorkingDirectory = Path.GetDirectoryName(exe);
                    shortcut.IconLocation = exe + ",0";
                    shortcut.Description = description;
                    shortcut.Save();
                } else File.Delete(path);
            } finally { Marshal.ReleaseComObject(shortcut); }
        } finally { Marshal.ReleaseComObject(shell); }
    }
    public static string Label(string title) {
        return File.Exists(For(title)) ? "Remove from Start menu" : "Add to Start menu";
    }
    public static void Toggle(string title, string description) {
        try {
            string path = For(title);
            Write(path, "", description, !File.Exists(path));
        } catch (Exception e) { MessageBox.Show(e.Message, title); }
    }
}
