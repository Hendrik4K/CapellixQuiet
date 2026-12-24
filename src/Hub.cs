using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CapellixQuiet
{
    // One device the bridge found at its last start.
    class AuraDevice
    {
        public bool Gpu;
        public string Name = "";
        public int Leds;
    }

    // What IcueAuraBridge looks like on this PC. Read only: registry and bridge.log, no admin rights.
    class AuraState
    {
        public bool Installed;
        public string Version = "", SetupExe = "";
        public bool Loaded;                 // bridge.log names a running iCUE process that created the bridge
        public DateTime LoadedSince;
        public readonly List<AuraDevice> Devices = new List<AuraDevice>();
    }

    // "RGB & Kühlung": when IcueAuraBridge is installed too, this app becomes the shared home of both.
    // Two repos and two setups stay; the app only changes its face (puzzle icon, Aura card, one desktop icon).
    static class Hub
    {
        public const string AuraName = "IcueAuraBridge";
        public const string AuraRepo = "Hendrik4K/IcueAuraBridge";
        public const string EventName = "Hendrik4K.CapellixQuiet.Hub";   // Aura's setup sets it after installing or removing
        const string AuraUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AuraName;
        static readonly string[] Names = { "RGB & Kühlung", "RGB & Cooling" };   // desktop icon in either language

        static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        public static string AuraDesktopLink { get { return Path.Combine(Desktop, AuraName + ".lnk"); } }
        public static string HubIconFile { get { return Path.Combine(Paths.InstallDir, "hub.ico"); } }

        // The shared desktop icon if there is one, in whichever language it was made.
        public static string HubLink
        {
            get
            {
                foreach (string n in Names)
                {
                    string p = Path.Combine(Desktop, n + ".lnk");
                    if (File.Exists(p)) return p;
                }
                return null;
            }
        }

        static string NewHubLink { get { return Path.Combine(Desktop, Text.T("hub_title") + ".lnk"); } }

        // ---- reading Aura ----

        static readonly Regex Created_ = new Regex(@"AuraSdk created in process (\d+)");
        static readonly Regex Device_ = new Regex(@"Device: (Mainboard|GPU) '(.*)', (\d+) LEDs");

        public static AuraState ReadAura()
        {
            var a = new AuraState();
            try
            {
                using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(AuraUninstallKey))
                {
                    if (k == null) return a;
                    string dir = (k.GetValue("InstallLocation") as string) ??
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AuraName);
                    a.SetupExe = Path.Combine(dir, AuraName + "-Setup.exe");
                    a.Version = (k.GetValue("DisplayVersion") as string) ?? "";
                    a.Installed = File.Exists(Path.Combine(dir, AuraName + ".dll"));
                }
            }
            catch (Exception e) { Log.Write("Reading IcueAuraBridge failed: " + e.Message); }
            if (a.Installed) ReadBridgeLog(a);
            return a;
        }

        // Finds the bridge's last start in bridge.log: who created it and which devices it found.
        // The first look reads the end of the file (or, if the start lies further back, the whole file and bridge.log.old,
        // where the bridge moves it at 1 MB). After that only the new lines are read, so a minute costs a few hundred bytes.
        static readonly object logLock = new object();
        static long logOffset = -1;          // bytes of bridge.log already read (-1: not read yet)
        static int logPid;
        static DateTime logSince;
        static readonly List<AuraDevice> logDevices = new List<AuraDevice>();
        static readonly HashSet<string> logSeen = new HashSet<string>();

        static string LogFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AuraName, "bridge.log"); } }

        static void ReadBridgeLog(AuraState a)
        {
            lock (logLock)
            {
                try { UpdateFromLog(); }
                catch (Exception e) { Log.Write("Reading bridge.log failed: " + e.Message); logOffset = -1; }
                if (logPid == 0) return;
                a.LoadedSince = logSince;
                a.Devices.AddRange(logDevices);
                // The process list walk needs no rights on iCUE and leaves no handle behind
                // (Process.GetProcessById builds objects for every process and its handle waits for the finalizer).
                string name = Icue.ProcessName(logPid);
                a.Loaded = name != null && name.StartsWith("iCUE", StringComparison.OrdinalIgnoreCase);
            }
        }

        static void UpdateFromLog()
        {
            string log = LogFile;
            long size = File.Exists(log) ? new FileInfo(log).Length : 0;
            if (logOffset < 0)
            {
                // First look: the end of the file is usually enough.
                logPid = 0;
                long from = Math.Max(0, size - 256 * 1024);
                Feed(log, from, from > 0);
                if (logPid == 0)
                {
                    Feed(log + ".old", 0, false);
                    Feed(log, 0, false);
                }
                return;
            }
            if (size < logOffset) logOffset = 0;   // the bridge started a new file; what we know stays valid
            if (size > logOffset) Feed(log, logOffset, false);
        }

        // Reads complete lines from 'from' on and keeps the newest bridge start with its devices. For bridge.log it
        // remembers where it stopped; a half-written last line is read next time.
        static void Feed(string path, long from, bool skipFirst)
        {
            if (!File.Exists(path)) return;
            bool main = !path.EndsWith(".old", StringComparison.OrdinalIgnoreCase);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long size = fs.Length;
                if (from > size) from = 0;
                fs.Seek(from, SeekOrigin.Begin);
                var buf = new byte[size - from];
                int got = 0, n;
                while (got < buf.Length && (n = fs.Read(buf, got, buf.Length - got)) > 0) got += n;
                int end = Array.LastIndexOf(buf, (byte)'\n', Math.Max(0, got - 1));
                if (got == 0 || end < 0) { if (main) logOffset = from; return; }
                if (main) logOffset = from + end + 1;
                var lines = Encoding.UTF8.GetString(buf, 0, end + 1).Split('\n');
                for (int i = skipFirst ? 1 : 0; i < lines.Length; i++)   // after a jump the first line may be cut
                {
                    string line = lines[i].TrimEnd('\r');
                    var m = Created_.Match(line);
                    if (m.Success)
                    {
                        logPid = int.Parse(m.Groups[1].Value);
                        DateTime t;
                        logSince = line.Length > 23 && DateTime.TryParseExact(line.Substring(0, 23), "yyyy-MM-dd HH:mm:ss.fff",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTime.MinValue;
                        logDevices.Clear();
                        logSeen.Clear();
                        continue;
                    }
                    var d = Device_.Match(line);
                    if (logPid == 0 || !d.Success || !logSeen.Add(d.Groups[1].Value + d.Groups[2].Value)) continue;
                    logDevices.Add(new AuraDevice { Gpu = d.Groups[1].Value == "GPU", Name = d.Groups[2].Value, Leds = int.Parse(d.Groups[3].Value) });
                }
            }
        }

        // ---- the desktop ----

        // One puzzle icon instead of two while both are installed, back to the own icon when Aura is gone.
        // Only swaps icons that are there: an icon the user deleted doesn't come back.
        public static void SyncDesktop(AuraState a)
        {
            if (!File.Exists(Paths.InstalledExe)) return;
            try
            {
                string hub = HubLink;
                if (a.Installed)
                {
                    if (hub == null && File.Exists(Paths.DesktopLink))
                    {
                        hub = NewHubLink;
                        WriteHubIcon();
                        MakeLink(hub, Paths.InstalledExe, Paths.InstallDir, Text.T("hub_tagline"), HubIconFile);
                        Journal.Add("link", hub);
                        File.Delete(Paths.DesktopLink);
                        Log.Write("Desktop: both apps installed, one icon \"" + Path.GetFileNameWithoutExtension(hub) + "\" instead of two.");
                    }
                    if (hub != null && File.Exists(Paths.DesktopLink)) File.Delete(Paths.DesktopLink);   // made again by Repair
                    if (hub != null && File.Exists(AuraDesktopLink))
                    {
                        File.Delete(AuraDesktopLink);
                        Journal.Add("hub_aura_link", AuraDesktopLink, a.SetupExe);
                        Log.Write("Desktop: IcueAuraBridge icon folded into the shared one.");
                    }
                }
                else if (hub != null)
                {
                    if (!File.Exists(Paths.DesktopLink))
                        MakeLink(Paths.DesktopLink, Paths.InstalledExe, Paths.InstallDir, Text.T("tagline"), Paths.InstalledExe);
                    File.Delete(hub);
                    Log.Write("Desktop: IcueAuraBridge is gone, back to the own icon.");
                }
            }
            catch (Exception e) { Log.Write("Desktop icons: " + e.Message); }
        }

        // Gives IcueAuraBridge its desktop icon back if this app folded it in (removing this app, or turning its icon off).
        public static void RestoreAuraLink()
        {
            try
            {
                var entry = Journal.Read().LastOrDefault(e => e[0] == "hub_aura_link" && e.Length >= 3);
                if (entry == null || File.Exists(entry[1]) || !File.Exists(entry[2])) return;
                MakeLink(entry[1], entry[2], Path.GetDirectoryName(entry[2]), AuraName, entry[2]);
                Log.Write("Desktop: IcueAuraBridge icon is back.");
            }
            catch (Exception e) { Log.Write("Restoring the IcueAuraBridge icon: " + e.Message); }
        }

        public static void RemoveHubLink()
        {
            string hub;
            while ((hub = HubLink) != null) File.Delete(hub);
        }

        static void WriteHubIcon()
        {
            using (var s = typeof(Hub).Assembly.GetManifestResourceStream(Art.HubLogo))
            using (var f = File.Create(HubIconFile))
                s.CopyTo(f);
        }

        public static void MakeLink(string link, string target, string dir, string description, string icon)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { dir });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { description });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { icon + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        // Opens IcueAuraBridge's own window (change, repair, remove). It asks for admin rights itself when needed.
        public static void OpenAura(AuraState a)
        {
            Process.Start(new ProcessStartInfo(a.SetupExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(a.SetupExe) });
        }
    }
}
