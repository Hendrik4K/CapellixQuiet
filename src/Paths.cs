using System;
using System.IO;
using System.Reflection;

namespace CapellixQuiet
{
    // Every place the app touches, in one spot. Nothing here needs admin rights.
    static class Paths
    {
        public const string AppName = "CapellixQuiet";
        public const string Repo = "Hendrik4K/CapellixQuiet";
        public const string MutexName = "Hendrik4K.CapellixQuiet";
        public const string ShowEventName = "Hendrik4K.CapellixQuiet.Show";
        public const string ExitEventName = "Hendrik4K.CapellixQuiet.Exit";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CapellixQuiet";

        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }

        public static string InstallDir { get { return Path.Combine(Local, "Programs", AppName); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, AppName + ".exe"); } }
        public static string DataDir { get { return Path.Combine(Local, AppName); } }
        public static string BackupDir { get { return Path.Combine(DataDir, "backups"); } }
        public static string SettingsFile { get { return Path.Combine(DataDir, "settings.ini"); } }
        public static string LogFile { get { return Path.Combine(DataDir, "capellixquiet.log"); } }
        public static string JournalFile { get { return Path.Combine(DataDir, "journal.log"); } }
        public static string StartMenuLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); }
        }
        // The user's own desktop (not the public one), so they can delete the icon without an admin prompt.
        public static string DesktopLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); }
        }

        public static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

        public static bool IsInstalledCopy
        {
            get
            {
                try { return string.Equals(Path.GetFullPath(Self), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            }
        }

        public static Version Version { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        public static string VersionText { get { return Format(Version); } }

        // 26.12.4.0 -> "26.12.04", 26.12.4.2 -> "26.12.04.2"
        public static string Format(Version v)
        {
            if (v == null) return "?";
            string s = v.Major + "." + v.Minor.ToString("00") + "." + Math.Max(0, v.Build).ToString("00");
            if (v.Revision > 0) s += "." + v.Revision;
            return s;
        }

        // Accepts "v26.12.04", "26.12.04" and "26.12.04.2" (three or four numbers).
        public static Version Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            text = text.Trim().TrimStart('v', 'V');
            string[] parts = text.Split('.');
            if (parts.Length < 3 || parts.Length > 4) return null;
            int[] n = new int[4];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], out n[i])) return null;
            return new Version(n[0], n[1], n[2], n[3]);
        }
    }
}
