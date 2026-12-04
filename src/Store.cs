using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CapellixQuiet
{
    // settings.ini: key = value, one per line. Broken lines are skipped one by one and named in the log.
    class Settings
    {
        public bool Enabled = true;
        public int Percent = 60;
        public string Lang = "";

        public const int MinPercent = 50, MaxPercent = 70;
        public static readonly int[] Levels = { 50, 55, 60, 65, 70 };

        public static Settings Load()
        {
            var s = new Settings();
            if (!File.Exists(Paths.SettingsFile)) return s;
            string[] lines;
            try { lines = File.ReadAllLines(Paths.SettingsFile, Encoding.UTF8); }
            catch (Exception e) { Log.Write("settings.ini could not be read: " + e.Message); return s; }
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { Log.Write("settings.ini line " + (i + 1) + " skipped (no '='): " + line); continue; }
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string value = line.Substring(eq + 1).Trim();
                int hash = value.IndexOf('#');
                if (hash >= 0) value = value.Substring(0, hash).Trim();
                bool ok = true;
                switch (key)
                {
                    case "enabled":
                        if (value == "true" || value == "1") s.Enabled = true;
                        else if (value == "false" || value == "0") s.Enabled = false;
                        else ok = false;
                        break;
                    case "percent":
                        int p;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out p) && p >= MinPercent && p <= MaxPercent) s.Percent = p;
                        else ok = false;
                        break;
                    case "language":
                        if (value == "de" || value == "en" || value == "") s.Lang = value; else ok = false;
                        break;
                    default:
                        ok = false;
                        break;
                }
                if (!ok) Log.Write("settings.ini line " + (i + 1) + " skipped: " + line);
            }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Paths.DataDir);
            var sb = new StringBuilder();
            sb.AppendLine("# CapellixQuiet settings. Change them in the app; broken lines are skipped and named in capellixquiet.log.");
            sb.AppendLine("enabled = " + (Enabled ? "true" : "false"));
            sb.AppendLine("percent = " + Percent.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("language = " + Lang);
            File.WriteAllText(Paths.SettingsFile, sb.ToString(), new UTF8Encoding(false));
        }
    }

    static class Log
    {
        static readonly object gate = new object();
        const long MaxBytes = 512 * 1024;

        public static void Write(string message)
        {
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Paths.DataDir);
                    var fi = new FileInfo(Paths.LogFile);
                    if (fi.Exists && fi.Length > MaxBytes)
                    {
                        // Keep the newer half.
                        string[] all = File.ReadAllLines(Paths.LogFile);
                        File.WriteAllLines(Paths.LogFile, all.Skip(all.Length / 2).ToArray());
                    }
                    File.AppendAllText(Paths.LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
                catch { }
            }
        }

        // Last lines with the user name replaced, for "Report a problem".
        public static string Tail(int count)
        {
            try
            {
                if (!File.Exists(Paths.LogFile)) return "";
                string[] all = File.ReadAllLines(Paths.LogFile);
                return Clean(string.Join("\n", all.Skip(Math.Max(0, all.Length - count))));
            }
            catch { return ""; }
        }

        public static string Clean(string text)
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile)) text = text.Replace(profile, "%USERPROFILE%");
            return text.Replace(Environment.UserName, "<user>");
        }
    }

    // Every change outside our own folders, with place and old value. "Remove" works through it backwards.
    static class Journal
    {
        public static void Add(params string[] fields)
        {
            try
            {
                Directory.CreateDirectory(Paths.DataDir);
                File.AppendAllText(Paths.JournalFile,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + string.Join(" | ", fields) + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (Exception e) { Log.Write("journal write failed: " + e.Message); }
        }

        // Entries without the time stamp, oldest first.
        public static List<string[]> Read()
        {
            var list = new List<string[]>();
            try
            {
                if (!File.Exists(Paths.JournalFile)) return list;
                foreach (string line in File.ReadAllLines(Paths.JournalFile, Encoding.UTF8))
                {
                    string[] f = line.Split(new[] { " | " }, StringSplitOptions.None);
                    if (f.Length >= 2) list.Add(f.Skip(1).ToArray());
                }
            }
            catch { }
            return list;
        }

        // Value of the Quiet preset before CapellixQuiet first touched it (per file), or -1.
        public static int OriginalPercent(string configFile)
        {
            foreach (string[] f in Read())
            {
                int p;
                if (f.Length >= 5 && f[0] == "preset" && string.Equals(f[1], configFile, StringComparison.OrdinalIgnoreCase)
                    && f[3].StartsWith("old=") && int.TryParse(f[3].Substring(4), out p))
                    return p;
            }
            return -1;
        }
    }

    static class Backups
    {
        public const int Keep = 5;

        // Copies the file next to the others and checks the copy. Keeps the newest five per kind.
        public static string Save(string file, string kind)
        {
            if (!File.Exists(file)) return null;
            Directory.CreateDirectory(Paths.BackupDir);
            string target = Path.Combine(Paths.BackupDir, kind + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".bak");
            File.Copy(file, target, true);
            if (!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(target)))
                throw new IOException("Backup of " + Path.GetFileName(file) + " could not be verified.");
            Prune(kind);
            return target;
        }

        static void Prune(string kind)
        {
            var old = new DirectoryInfo(Paths.BackupDir).GetFiles(kind + "-*.bak")
                .OrderByDescending(f => f.Name).Skip(Keep).ToList();
            foreach (var f in old)
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f.FullName,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }
                catch { }
            }
            if (old.Count > 0) Log.Write("Backups: kept the newest " + Keep + " of '" + kind + "', " + old.Count + " moved to the recycle bin.");
        }
    }
}
