// SPDX-License-Identifier: 0BSD
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class ResolutionTray {
    enum StartupState { Missing, Current, OtherCopy, Conflict }

    // Both the tray menu and the optional standalone helper use one per-user link.
    static StartupState CheckShortcut(dynamic link, string path, string app) {
        if (!File.Exists(path)) return StartupState.Missing;
        string target = link.TargetPath;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
            !String.IsNullOrEmpty(link.Arguments) ||
            !String.Equals(Path.GetFileName(target), "ResolutionTray.exe", StringComparison.OrdinalIgnoreCase))
            return StartupState.Conflict;
        return String.Equals(target, app, StringComparison.OrdinalIgnoreCase)
            ? StartupState.Current : StartupState.OtherCopy;
    }

    static StartupState StartupShortcut(string folder, string app, StartupState? expected) {
        if (String.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            throw new IOException("Windows Startup folder is unavailable.");
        string path = Path.Combine(folder, "ResolutionTray.lnk");
        if (!expected.HasValue && !File.Exists(path)) return StartupState.Missing;

        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic link = null;
        try {
            link = shell.CreateShortcut(path);
            StartupState state = CheckShortcut((object)link, path, app);
            if (!expected.HasValue) return state;
            if (state != expected.Value || state == StartupState.Conflict)
                throw new IOException("Check the existing ResolutionTray.lnk in shell:startup before trying again.");

            if (state == StartupState.Current) {
                File.Delete(path);
                return StartupState.Missing;
            }
            if (!File.Exists(app) || !String.Equals(Path.GetFileName(app), "ResolutionTray.exe", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Keep the app named ResolutionTray.exe to use this option.");
            link.TargetPath = app;
            link.WorkingDirectory = Path.GetDirectoryName(app);
            link.Save();
            Marshal.FinalReleaseComObject(link);
            link = null;
            link = shell.CreateShortcut(path);
            if (CheckShortcut((object)link, path, app) != StartupState.Current)
                throw new IOException("Windows could not verify the saved startup shortcut.");
            return StartupState.Current;
        } finally {
            if (link != null) Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
    }

    static void AddStartupOption(ContextMenuStrip menu) {
        var item = new ToolStripMenuItem("Start with Windows");
        menu.Items.Add(item);
        try {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            string app = Application.ExecutablePath;
            StartupState state = StartupShortcut(folder, app, null);
            item.Checked = state == StartupState.Current;
            if (state == StartupState.OtherCopy) item.Text = "Start this copy with Windows...";
            item.Click += delegate {
                try {
                    if (state == StartupState.OtherCopy &&
                        MessageBox.Show("Replace the startup shortcut for another copy of ResolutionTray with this copy?",
                                        "ResolutionTray", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                    StartupShortcut(folder, app, state);
                } catch (Exception e) { Note(e.Message); }
            };
        } catch (Exception e) {
            item.Enabled = false;
            item.ToolTipText = e.Message;
        }
    }
}
