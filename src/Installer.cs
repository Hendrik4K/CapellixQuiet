using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace CapellixQuiet
{
    class InstallOptions
    {
        public bool StartMenu = true, Desktop = true, Autostart = true, EnableFix = true;
        public int Percent = 60;
    }

    // The pieces of installing and removing. Everything lives in the user profile, so no admin prompt.
    static class Installer
    {
        public static bool IsInstalled
        {
            get
            {
                if (File.Exists(Paths.InstalledExe)) return true;
                using (var k = Registry.CurrentUser.OpenSubKey(Paths.UninstallKey)) return k != null;
            }
        }

        public static Version InstalledVersion
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.InstalledExe)) return null;
                    return Paths.Parse(FileVersionInfo.GetVersionInfo(Paths.InstalledExe).FileVersion);
                }
                catch { return null; }
            }
        }

        public static InstallOptions Current()
        {
            var s = Settings.Load();
            var o = new InstallOptions { Percent = s.Percent, EnableFix = s.Enabled, StartMenu = File.Exists(Paths.StartMenuLink) };
            // Desktop icon: on, unless the user already chose (journal "desktop") and the icon is gone (turned off or deleted).
            // So "Change" and "Repair" never bring back an icon the user deleted; installs from before the icon get it.
            o.Desktop = !File.Exists(Paths.InstalledExe) || File.Exists(Paths.DesktopLink) || Hub.HubLink != null || !Journal.Read().Any(e => e[0] == "desktop");
            using (var k = Registry.CurrentUser.OpenSubKey(Paths.RunKey)) o.Autostart = k != null && k.GetValue(Paths.AppName) != null;
            return o;
        }

        // Asks a running copy to quit cleanly; only kills it if it doesn't react.
        public static void StopApp()
        {
            int self = Process.GetCurrentProcess().Id;
            Func<Process[]> others = () => Process.GetProcessesByName(Paths.AppName).Where(p => p.Id != self).ToArray();
            if (others().Length == 0) return;
            try
            {
                EventWaitHandle ev;
                if (EventWaitHandle.TryOpenExisting(Paths.ExitEventName, out ev)) { ev.Set(); ev.Dispose(); }
            }
            catch { }
            for (int i = 0; i < 40 && others().Length > 0; i++) Thread.Sleep(200);
            foreach (var p in others())
            {
                try { Log.Write("App did not quit in time, ending it."); p.Kill(); p.WaitForExit(5000); } catch { }
            }
        }

        public static void CopySelf()
        {
            Directory.CreateDirectory(Paths.InstallDir);
            if (!Paths.IsInstalledCopy)
            {
                Exception last = null;
                for (int i = 0; i < 10; i++)
                {
                    try { File.Copy(Paths.Self, Paths.InstalledExe, true); last = null; break; }
                    catch (IOException e) { last = e; Thread.Sleep(500); }
                }
                if (last != null) throw last;
            }
            DeleteFile(Paths.InstalledExe + ":Zone.Identifier");   // "unblock", like Unblock-File
            Journal.Add("file", Paths.InstalledExe);
        }

        // Start menu entry (makes the app show up in Windows search) and desktop icon; both open the app.
        public static string SetShortcuts(InstallOptions o)
        {
            SetLink(Paths.StartMenuLink, o.StartMenu);
            SetLink(Paths.DesktopLink, o.Desktop);
            Journal.Add("desktop", o.Desktop ? "1" : "0");
            // With IcueAuraBridge installed too, both share one puzzle icon ("RGB & Kühlung").
            if (o.Desktop) Hub.SyncDesktop(Hub.ReadAura());
            else { Hub.RemoveHubLink(); Hub.RestoreAuraLink(); }
            var on = new List<string>();
            if (o.Desktop) on.Add(Text.T("link_desktop"));
            if (o.StartMenu) on.Add(Text.T("link_startmenu"));
            return on.Count == 0 ? Text.T("off") : string.Join(" · ", on.ToArray());
        }

        static void SetLink(string link, bool on)
        {
            if (!on) { if (File.Exists(link)) File.Delete(link); return; }
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstalledExe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstallDir });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { Text.T("tagline") });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstalledExe + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
            Journal.Add("link", link);
        }

        public static void SetAutostart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Paths.RunKey))
            {
                object old = k.GetValue(Paths.AppName);
                if (on)
                {
                    Journal.Add("reg", @"HKCU\" + Paths.RunKey, Paths.AppName, old == null ? "-" : old.ToString());
                    k.SetValue(Paths.AppName, "\"" + Paths.InstalledExe + "\" --autostart");
                }
                else if (old != null) k.DeleteValue(Paths.AppName, false);
            }
        }

        public static void WriteUninstallEntry()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Paths.UninstallKey))
            {
                string exe = "\"" + Paths.InstalledExe + "\"";
                k.SetValue("DisplayName", Paths.AppName);
                k.SetValue("DisplayVersion", Paths.VersionText);
                k.SetValue("Publisher", "Hendrik4K");
                k.SetValue("DisplayIcon", Paths.InstalledExe + ",0");
                k.SetValue("InstallLocation", Paths.InstallDir);
                k.SetValue("UninstallString", exe + " --uninstall");
                k.SetValue("ModifyPath", exe + " --setup");
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("URLInfoAbout", "https://github.com/" + Paths.Repo);
                k.SetValue("HelpLink", "https://github.com/" + Paths.Repo + "/issues");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(Paths.InstalledExe).Length / 1024), RegistryValueKind.DWord);
            }
            Journal.Add("regkey", @"HKCU\" + Paths.UninstallKey);
        }

        public static void StartApp(bool showWindow)
        {
            Process.Start(new ProcessStartInfo(Paths.InstalledExe, showWindow ? "" : "--autostart")
            {
                UseShellExecute = true,
                WorkingDirectory = Paths.InstallDir
            });
        }

        public static bool AppRunning()
        {
            int self = Process.GetCurrentProcess().Id;
            return Process.GetProcessesByName(Paths.AppName).Any(p => p.Id != self);
        }

        // Value of "Quiet" before CapellixQuiet first changed it, or -1 if unknown.
        public static int OriginalPercent(IcueState s)
        {
            return Journal.OriginalPercent(s.ConfigFile);
        }

        // Works through the journal backwards for registry values and links; files and keys go anyway.
        public static void Unregister()
        {
            var entries = Journal.Read();
            var restored = new HashSet<string>();
            foreach (var f in entries.Where(e => e[0] == "reg" && e.Length >= 4))
            {
                string id = f[1] + "|" + f[2];
                if (!restored.Add(id)) continue;   // the first entry holds the value from before installing
                string sub = f[1].StartsWith(@"HKCU\") ? f[1].Substring(5) : f[1];
                using (var k = Registry.CurrentUser.OpenSubKey(sub, true))
                {
                    if (k == null) continue;
                    if (f[3] == "-") k.DeleteValue(f[2], false); else k.SetValue(f[2], f[3]);
                }
            }
            using (var k = Registry.CurrentUser.OpenSubKey(Paths.RunKey, true))
                if (k != null && !restored.Contains(@"HKCU\" + Paths.RunKey + "|" + Paths.AppName)) k.DeleteValue(Paths.AppName, false);
            Registry.CurrentUser.DeleteSubKeyTree(Paths.UninstallKey, false);
            foreach (var f in entries.Where(e => e[0] == "link" && e.Length >= 2))
                if (File.Exists(f[1])) File.Delete(f[1]);
            if (File.Exists(Paths.StartMenuLink)) File.Delete(Paths.StartMenuLink);
            if (File.Exists(Paths.DesktopLink)) File.Delete(Paths.DesktopLink);
            Hub.RemoveHubLink();
            Hub.RestoreAuraLink();
        }

        public static bool RemoveFiles()
        {
            bool complete = true;
            if (!Directory.Exists(Paths.InstallDir)) return true;
            foreach (string f in Directory.GetFiles(Paths.InstallDir, "*", SearchOption.AllDirectories))
            {
                bool gone = false;
                for (int i = 0; i < 10 && !gone; i++)
                {
                    try { File.Delete(f); gone = true; } catch { Thread.Sleep(300); }
                }
                if (!gone) { MoveFileEx(f, null, 4 /* MOVEFILE_DELAY_UNTIL_REBOOT */); complete = false; }
            }
            try { Directory.Delete(Paths.InstallDir, true); } catch { complete = false; }
            return complete;
        }

        public static void RemoveData()
        {
            if (Directory.Exists(Paths.DataDir)) Directory.Delete(Paths.DataDir, true);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFile(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string existing, string newName, int flags);
    }
}
