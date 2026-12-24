using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CapellixQuiet
{
    // One exe for both: the installed copy runs the tray app, any other copy runs the setup.
    //   --app          run the app from anywhere (for testing)
    //   --autostart    app without opening the window (Windows start)
    //   --setup        setup (Apps & Features "Change")
    //   --uninstall    setup on its remove page (Apps & Features "Uninstall")
    //   --update       setup that updates straight away (started by the app's update check)
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Func<string, bool> has = name => args.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            bool fromTemp = has("--from-temp");

            // Removing or re-running setup from the installed copy: run from a temp copy so the installed file can go.
            if (Paths.IsInstalledCopy && (has("--uninstall") || has("--setup")))
            {
                string temp = Path.Combine(Path.GetTempPath(), "CapellixQuiet-setup-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                File.Copy(Paths.Self, temp, true);
                string pass = string.Join(" ", args.Where(a => a.StartsWith("--")).ToArray()) + " --from-temp";
                Process.Start(new ProcessStartInfo(temp, pass) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Crash(e.Exception, true);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash(e.ExceptionObject as Exception, false);
            Theme.Init();
            Text.Init(Settings.Load().Lang);

            string mode = has("--uninstall") ? "remove" : has("--update") ? "update" : has("--setup") ? "setup" : null;
            if (mode == null && (Paths.IsInstalledCopy || has("--app") || has("--autostart")))
                RunApp(!has("--autostart"));
            else
            {
                // The setup follows Windows light/dark; --theme dark|light forces one (for screenshots).
                int ti = Array.FindIndex(args, x => x.Equals("--theme", StringComparison.OrdinalIgnoreCase));
                Wizard.Theme.Init(ti >= 0 && ti + 1 < args.Length ? args[ti + 1].ToLowerInvariant() : null);
                Application.Run(new Wizard.SetupWindow(mode));
            }

            if (fromTemp) DeleteSelfLater();
            return 0;
        }

        static void RunApp(bool showWindow)
        {
            bool created;
            using (var mutex = new Mutex(true, Paths.MutexName, out created))
            {
                if (!created)
                {
                    // Already running: bring its window up instead of starting a second copy.
                    if (showWindow)
                    {
                        EventWaitHandle ev;
                        AllowSetForegroundWindow(-1);   // lets the running copy bring its window to the front
                        if (EventWaitHandle.TryOpenExisting(Paths.ShowEventName, out ev)) { ev.Set(); ev.Dispose(); }
                    }
                    return;
                }
                using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, Paths.ShowEventName))
                using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, Paths.ExitEventName))
                    Application.Run(new Controller(showWindow, show, exit));
                mutex.ReleaseMutex();
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);

        static void Crash(Exception e, bool canShow)
        {
            try { Log.Write("Unexpected error: " + e); } catch { }
            if (!canShow || e == null) return;
            try { Ask.Show(null, Text.F("err", e.Message), "OK", null); } catch { }
        }

        // The temp copy used for removing deletes itself a few seconds after it closes.
        static void DeleteSelfLater()
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 4 >nul & del /f /q \"" + Paths.Self + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch { }
        }
    }
}
