using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace CapellixQuiet
{
    // The "Quiet" pump preset as iCUE stores it in cooling\configurations.
    class QuietPreset
    {
        public string Id, Name, Type;
        public int Percent;
        public int ValueIndex, ValueLength;   // position of the number inside <fixedPercents>…</fixedPercents>
    }

    class IcueState
    {
        public bool Installed;
        public string Version = "";
        public string InstallDir = "";
        public bool Running;
        public string DataDir = "";
        public string ConfigFile = "";
        public bool ConfigExists;
        public bool ReadOnly;
        public List<QuietPreset> Presets = new List<QuietPreset>();
        public HashSet<string> PumpTypes = new HashSet<string>();
        public int Factory = 75;              // iCUE's own value, taken from the copy inside the profiles
        public string ActiveProfile = "";
        public bool? PumpUsesQuiet;           // null = unknown
        public string Error = "";

        public bool PumpFound { get { return Presets.Count > 0; } }
        public int Percent { get { return Presets.Count > 0 ? Presets[0].Percent : -1; } }

        public string PumpName
        {
            get
            {
                if (PumpTypes.Contains("FetaPlus")) return "iCUE ELITE CAPELLIX";
                return PumpTypes.Count > 0 ? string.Join(", ", PumpTypes) : "";
            }
        }
    }

    // What the forum workaround does, done carefully:
    // 1. stop iCUE (otherwise it writes its old value back when it exits),
    // 2. lower <fixedPercents> of the "Quiet" pump preset in %APPDATA%\Corsair\CUE4\cooling\configurations,
    // 3. start iCUE again the way Windows starts it (minimized).
    static class Icue
    {
        static readonly Regex QuietRx = new Regex(
            @"<id>(?<id>\{[^<]+\})</id>\s*<name>(?<name>[^<]*Quiet)</name>\s*<predefined>true</predefined>(?:(?!</base>).)*?</base>\s*" +
            @"<type>(?<type>[^<]+)</type>\s*<pumpMode>0</pumpMode>\s*<fixedPercents>(?<pct>\d+)</fixedPercents>",
            RegexOptions.Singleline | RegexOptions.Compiled);

        // A pump channel in a profile: senstype<pump> … assignmentConfigId … (defaultConfig copy with its <type>)
        static readonly Regex PumpKeyRx = new Regex(
            @"senstype&lt;pump&gt;[^<]*</key>\s*<value>\s*<assignmentConfigId>(?<aid>[^<]*)</assignmentConfigId>(?<rest>(?:(?!</key>).)*)",
            RegexOptions.Singleline | RegexOptions.Compiled);

        static readonly Regex TypeRx = new Regex(@"<type>(?<type>[^<]+)</type>", RegexOptions.Compiled);
        static readonly Regex FactoryRx = new Regex(
            @"<name>[^<]*Quiet</name>\s*<predefined>true</predefined>(?:(?!</base>).)*?</base>\s*<type>[^<]+</type>\s*<pumpMode>0</pumpMode>\s*<fixedPercents>(?<pct>\d+)</fixedPercents>",
            RegexOptions.Singleline | RegexOptions.Compiled);
        static readonly Regex DefaultProfileRx = new Regex(@"<value name=""defaultProfile"">(?<id>\{[^<]+\})</value>", RegexOptions.Compiled);
        static readonly Regex ProfileNameRx = new Regex(@"<name>(?<n>[^<]*)</name>", RegexOptions.Compiled);

        public static IcueState Read()
        {
            var s = new IcueState();
            try
            {
                FindInstall(s);
                s.Running = IsRunning();

                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string cue5 = Path.Combine(roaming, @"Corsair\CUE5"), cue4 = Path.Combine(roaming, @"Corsair\CUE4");
                bool five = s.Version.StartsWith("5");
                s.DataDir = five && Directory.Exists(cue5) ? cue5 : Directory.Exists(cue4) ? cue4 : Directory.Exists(cue5) ? cue5 : cue4;
                s.ConfigFile = Path.Combine(s.DataDir, @"cooling\configurations");
                s.ConfigExists = File.Exists(s.ConfigFile);
                if (!s.ConfigExists) return s;
                s.ReadOnly = (File.GetAttributes(s.ConfigFile) & FileAttributes.ReadOnly) != 0;

                // Which device types have a pump, and iCUE's factory value, come from the profiles.
                string activeId = "";
                string cfg = Path.Combine(s.DataDir, "config.cuecfg");
                if (File.Exists(cfg))
                {
                    var m = DefaultProfileRx.Match(ReadText(cfg));
                    if (m.Success) activeId = m.Groups["id"].Value;
                }
                var assigned = new Dictionary<string, string>();   // profile file -> pump assignment id
                string profiles = Path.Combine(s.DataDir, "profiles");
                if (Directory.Exists(profiles))
                {
                    foreach (string file in Directory.GetFiles(profiles, "*.cueprofiledata"))
                    {
                        if (!file.EndsWith(".cueprofiledata", StringComparison.OrdinalIgnoreCase)) continue;
                        string text = ReadText(file);
                        bool isActive = activeId.Length > 0 && Path.GetFileNameWithoutExtension(file).Equals(activeId, StringComparison.OrdinalIgnoreCase);
                        if (isActive)
                        {
                            var n = ProfileNameRx.Match(text);
                            if (n.Success) s.ActiveProfile = n.Groups["n"].Value;
                        }
                        foreach (Match m in PumpKeyRx.Matches(text))
                        {
                            string rest = m.Groups["rest"].Value;
                            var t = TypeRx.Match(rest);
                            if (t.Success) s.PumpTypes.Add(t.Groups["type"].Value);
                            var f = FactoryRx.Match(rest);
                            int fp;
                            if (f.Success && int.TryParse(f.Groups["pct"].Value, out fp) && fp > 0) s.Factory = fp;
                            if (isActive) assigned[file] = m.Groups["aid"].Value;
                        }
                    }
                }

                string config = ReadText(s.ConfigFile);
                foreach (Match m in QuietRx.Matches(config))
                {
                    string type = m.Groups["type"].Value;
                    if (!s.PumpTypes.Contains(type)) continue;
                    var g = m.Groups["pct"];
                    s.Presets.Add(new QuietPreset
                    {
                        Id = m.Groups["id"].Value, Name = m.Groups["name"].Value, Type = type,
                        Percent = int.Parse(g.Value), ValueIndex = g.Index, ValueLength = g.Length
                    });
                }
                if (assigned.Count > 0 && s.Presets.Count > 0)
                    s.PumpUsesQuiet = assigned.Values.Any(a => s.Presets.Any(p => p.Id.Equals(a, StringComparison.OrdinalIgnoreCase)));
            }
            catch (Exception e)
            {
                s.Error = e.Message;
                Log.Write("Reading iCUE failed: " + e);
            }
            return s;
        }

        // The exe name of a running process, or null if there is none with this id.
        public static string ProcessName(int pid)
        {
            IntPtr snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snap == IntPtr.Zero || snap == (IntPtr)(-1)) return null;
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
                    if (e.th32ProcessID == (uint)pid) return e.szExeFile;
                return null;
            }
            finally { CloseHandle(snap); }
        }

        // Is iCUE.exe running? A process snapshot walked by name only: far less garbage than Process.GetProcessesByName,
        // which builds full process objects for every process and runs once a minute here.
        public static bool IsRunning()
        {
            IntPtr snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snap == IntPtr.Zero || snap == (IntPtr)(-1))
            {
                var list = Process.GetProcessesByName("iCUE");
                foreach (var p in list) p.Dispose();
                return list.Length > 0;
            }
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
                    if (string.Equals(e.szExeFile, "iCUE.exe", StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
            finally { CloseHandle(snap); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        // Cheap fingerprint of the files Read() parses (time and size only). The tray app reads them again only when it changes.
        public static string Stamp(IcueState s)
        {
            if (string.IsNullOrEmpty(s.DataDir)) return "";
            var sb = new StringBuilder();
            try
            {
                foreach (string f in new[] { s.ConfigFile, Path.Combine(s.DataDir, "config.cuecfg") })
                {
                    var i = new FileInfo(f);
                    if (i.Exists) sb.Append(i.LastWriteTimeUtc.Ticks).Append('|').Append(i.Length).Append(';');
                }
                var profiles = new DirectoryInfo(Path.Combine(s.DataDir, "profiles"));
                if (profiles.Exists)
                    foreach (var i in profiles.GetFiles("*.cueprofiledata"))
                        sb.Append(i.Name).Append('|').Append(i.LastWriteTimeUtc.Ticks).Append('|').Append(i.Length).Append(';');
            }
            catch { return ""; }
            return sb.ToString();
        }

        static void FindInstall(IcueState s)
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (var root = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (root == null) continue;
                    foreach (string name in root.GetSubKeyNames())
                    {
                        using (var k = root.OpenSubKey(name))
                        {
                            if (k == null) continue;
                            string dn = k.GetValue("DisplayName") as string ?? "";
                            if (!dn.StartsWith("CORSAIR iCUE", StringComparison.OrdinalIgnoreCase)) continue;
                            s.Installed = true;
                            s.Version = k.GetValue("DisplayVersion") as string ?? "";
                            s.InstallDir = k.GetValue("InstallLocation") as string ?? "";
                            return;
                        }
                    }
                }
            }
        }

        static string ReadText(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs, Encoding.UTF8, true))
                return r.ReadToEnd();
        }

        static string LauncherPath(IcueState s)
        {
            if (s.InstallDir.Length > 0)
            {
                string l = Path.Combine(s.InstallDir, "iCUE Launcher.exe");
                if (File.Exists(l)) return l;
                string e = Path.Combine(s.InstallDir, "iCUE.exe");
                if (File.Exists(e)) return e;
            }
            return null;
        }

        // Sets the Quiet pump preset to `percent`. Restarts iCUE only if it was running and the value really changes.
        // Returns the new state. `step` reports readable progress.
        public static IcueState Apply(int percent, string reason, Action<string> step)
        {
            if (step == null) step = delegate { };
            var s = Read();
            // Right after an iCUE restart the pump isn't in the file yet for a few seconds: wait up to 30 s.
            if ((!s.ConfigExists || !s.PumpFound) && IcueStartedWithin(TimeSpan.FromSeconds(90)))
            {
                step(Text.T("step_icue_wait"));
                var until = DateTime.UtcNow.AddSeconds(30);
                while ((!s.ConfigExists || !s.PumpFound) && DateTime.UtcNow < until)
                {
                    Thread.Sleep(1000);
                    s = Read();
                }
                Log.Write("Waited for iCUE start-up (" + reason + "): pump found " + s.PumpFound);
            }
            if (!s.ConfigExists) throw new InvalidOperationException(Text.T("err_no_config"));
            if (!s.PumpFound) throw new InvalidOperationException(Text.T("row_pump_missing"));
            if (s.Presets.All(p => p.Percent == percent))
            {
                Log.Write("Quiet preset already at " + percent + " % (" + reason + "), nothing to do.");
                return s;
            }

            bool wasRunning = s.Running;
            if (wasRunning)
            {
                step(Text.T("step_icue_stop"));
                StopIcue();
            }

            // Read again: iCUE may have written the file while it was closing.
            s = Read();
            Write(s, percent, reason);

            if (wasRunning)
            {
                step(Text.T("step_icue_start"));
                StartIcue(s);
            }
            var after = Read();
            Log.Write("Quiet preset now " + after.Percent + " % (target " + percent + " %), iCUE running: " + after.Running);
            return after;
        }

        static bool IcueStartedWithin(TimeSpan span)
        {
            foreach (var p in Process.GetProcessesByName("iCUE"))
            {
                try { if (DateTime.Now - p.StartTime < span) return true; }
                catch { }
                finally { p.Dispose(); }
            }
            return false;
        }

        static void Write(IcueState s, int percent, string reason)
        {
            string path = s.ConfigFile;
            byte[] raw = File.ReadAllBytes(path);
            bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
            string text = new UTF8Encoding(false).GetString(raw, bom ? 3 : 0, raw.Length - (bom ? 3 : 0));

            var presets = QuietRx.Matches(text).Cast<Match>()
                .Where(m => s.PumpTypes.Contains(m.Groups["type"].Value))
                .OrderByDescending(m => m.Groups["pct"].Index).ToList();
            if (presets.Count == 0) throw new InvalidOperationException(Text.T("row_pump_missing"));

            Backups.Save(path, "configurations");
            var sb = new StringBuilder(text);
            foreach (Match m in presets)
            {
                var g = m.Groups["pct"];
                Journal.Add("preset", path, m.Groups["id"].Value, "old=" + g.Value, "new=" + percent, reason);
                sb.Remove(g.Index, g.Length).Insert(g.Index, percent.ToString());
            }

            var attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
            string tmp = path + ".capellixquiet.tmp";
            var enc = new UTF8Encoding(bom);
            File.WriteAllText(tmp, sb.ToString(), enc);
            File.Copy(tmp, path, true);
            File.Delete(tmp);
            if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attrs);
            Log.Write("Wrote Quiet pump preset = " + percent + " % to " + path + " (" + presets.Count + " preset(s), " + reason + ")");
        }

        // Like "End task" in the forum guide: a normal close would make iCUE save its old value over ours.
        public static void StopIcue()
        {
            foreach (var p in Process.GetProcessesByName("iCUE"))
            {
                try { p.Kill(); p.WaitForExit(10000); }
                catch (Exception e) { Log.Write("Stopping iCUE failed: " + e.Message); }
            }
            for (int i = 0; i < 50 && Process.GetProcessesByName("iCUE").Length > 0; i++) Thread.Sleep(200);
            if (Process.GetProcessesByName("iCUE").Length > 0) throw new InvalidOperationException(Text.T("err_icue_stop"));
            Thread.Sleep(1000);
            Log.Write("iCUE stopped.");
        }

        public static void StartIcue(IcueState s)
        {
            string exe = LauncherPath(s);
            if (exe == null) { Log.Write("iCUE start skipped: no iCUE.exe found."); return; }
            var psi = new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            if (exe.EndsWith("Launcher.exe", StringComparison.OrdinalIgnoreCase)) psi.Arguments = "--autorun";
            Process.Start(psi);
            for (int i = 0; i < 150 && Process.GetProcessesByName("iCUE").Length == 0; i++) Thread.Sleep(200);
            Thread.Sleep(3000);
            Log.Write("iCUE started (" + Path.GetFileName(exe) + ").");
        }
    }
}
