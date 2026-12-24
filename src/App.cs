using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using FormsTimer = System.Windows.Forms.Timer;

namespace CapellixQuiet
{
    // The tray app: holds settings and iCUE state, watches iCUE's file, switches the fix on and off.
    class Controller : ApplicationContext
    {
        public Settings Settings;
        public IcueState State = new IcueState();
        public AuraState Aura = new AuraState();   // IcueAuraBridge, if installed: then this app is "RGB & Kühlung"
        public bool Busy;
        public string BusyText = "";
        public event Action Changed;

        readonly NotifyIcon tray = new NotifyIcon();
        readonly Control marshal = new Control();
        readonly FormsTimer minute = new FormsTimer { Interval = 60000 };
        readonly FormsTimer fileDebounce = new FormsTimer { Interval = 3000 };
        readonly FormsTimer levelDebounce = new FormsTimer { Interval = 1200 };
        // After iCUE (re)starts, the bridge needs a few seconds; look every 5 s instead of waiting for the minute.
        readonly FormsTimer auraPoll = new FormsTimer { Interval = 5000 };
        int auraPolls;
        FileSystemWatcher watcher;
        MainWindow window;
        Icon iconOn, iconOff, iconHub;
        readonly EventWaitHandle hubEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Hub.EventName);
        bool auraWasInstalled;
        int notifiedFor = -1;
        volatile bool trimPending = true;   // after the start and after every full read of iCUE's files
        volatile string lastStamp = "";
        DateTime lastFullRead;
        string lastStatus = "";
        readonly EventWaitHandle showEvent, exitEvent;

        public Controller(bool showWindow, EventWaitHandle showEvent, EventWaitHandle exitEvent)
        {
            this.showEvent = showEvent;
            this.exitEvent = exitEvent;
            IntPtr handle = marshal.Handle;   // the hidden control marshals worker results onto the UI thread
            Settings = Settings.Load();
            int small = SystemInformation.SmallIconSize.Width;
            iconOn = Art.MakeIcon(small, true);
            iconOff = Art.MakeIcon(small, false);
            iconHub = Art.HubIcon(small);

            BuildTrayMenu();
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.BalloonTipClicked += delegate { if (Settings.Enabled) Apply(Settings.Percent, "after reset"); };
            tray.Icon = Settings.Enabled ? iconOn : iconOff;
            tray.Text = Paths.AppName;
            tray.Visible = true;

            minute.Tick += delegate { Refresh(true); };
            minute.Start();
            fileDebounce.Tick += delegate { fileDebounce.Stop(); Refresh(false); };
            auraPoll.Tick += delegate { auraPoll.Stop(); Refresh(true); };
            levelDebounce.Tick += delegate { levelDebounce.Stop(); if (Settings.Enabled) Apply(Settings.Percent, "level"); };
            Text.Changed += delegate { UpdateTray(); BuildTrayMenu(); };

            new Thread(() => WaitFor(showEvent, ShowWindow)) { IsBackground = true }.Start();
            new Thread(() => WaitFor(exitEvent, Quit)) { IsBackground = true }.Start();
            // IcueAuraBridge's setup rings after installing or removing, so both icons morph right away.
            new Thread(() => WaitFor(hubEvent, () => Refresh(true))) { IsBackground = true }.Start();

            Log.Write("App " + Paths.VersionText + " started" + (showWindow ? "" : " (autostart)") + ".");
            new Thread(RefreshLoop) { IsBackground = true, Name = "refresh" }.Start();
            Refresh(true);
            if (showWindow) ShowWindow();
        }

        void WaitFor(EventWaitHandle ev, Action action)
        {
            while (true)
            {
                ev.WaitOne();
                try { marshal.BeginInvoke(action); } catch { return; }
            }
        }

        // ---- tray menu: version line with the update check on top, the app's own buttons in the middle, "Quit" at the foot ----

        VersionItem versionItem;
        Release offer;            // a newer release found by the last check
        Release auraOffer;        // the newest IcueAuraBridge release, checked too while both share this menu
        bool checking, downloading;
        Image logoPump, logoHub;

        string HeadText { get { return (Aura.Installed ? Text.T("hub_title") : Paths.AppName) + " " + Paths.VersionText; } }

        // Built once and again after a language change; the old menu is disposed.
        void BuildTrayMenu()
        {
            var previous = tray.ContextMenuStrip;
            var menu = TrayMenu.Create();
            var version = new VersionItem { Font = menu.Font };
            versionItem = version;
            menu.Items.Add(version);
            menu.Items.Add(TrayMenu.Spacer());
            var toggle = TrayMenu.Item("", delegate { SetEnabled(!Settings.Enabled); });
            menu.Items.Add(toggle);
            var open = TrayMenu.Item("", delegate { ShowWindow(); });
            menu.Items.Add(open);
            var aura = TrayMenu.Item(Text.T("aura_title") + ": " + Text.T("aura_open"), delegate { OpenAura(); });
            menu.Items.Add(aura);
            menu.Items.Add(TrayMenu.Spacer());
            menu.Items.Add(TrayMenu.Exit(Text.T("tray_quit"), delegate { Quit(); }));

            // A click on the version line checks for updates and keeps the menu open.
            bool keepOpen = false;
            menu.ItemClicked += (s, e) => { keepOpen = e.ClickedItem == version; };
            menu.Closing += (s, e) => { if (keepOpen && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; keepOpen = false; };
            version.Click += delegate { CheckFromMenu(); };
            version.UpdateClicked += InstallFromMenu;

            menu.Opening += delegate
            {
                if (logoPump == null) { logoPump = Art.LogoPng(Theme.S(24)); logoHub = Art.LogoPng(Theme.S(24), Art.HubLogo); }
                version.Logo = Aura.Installed ? logoHub : logoPump;
                toggle.Text = Text.T(Settings.Enabled ? "menu_quiet_off" : "menu_quiet_on");
                toggle.Enabled = !Busy && State.PumpFound;
                open.Text = Text.F("menu_open", Aura.Installed ? Text.T("hub_title") : Paths.AppName);
                aura.Visible = Aura.Installed;
                if (!checking && !downloading) ShowVersionState(false);
            };
            tray.ContextMenuStrip = menu;
            if (previous != null) previous.Dispose();
        }

        // Up to date: the version text. A newer release: named in yellow, with the download button.
        void ShowVersionState(bool animate)
        {
            bool update = offer != null && offer.Version > Paths.Version;
            bool aura = !update && AuraNewer(auraOffer);   // this app first, then IcueAuraBridge
            string text = update ? Text.F("menu_update", offer.Shown) : aura ? Text.F("menu_aura_update", auraOffer.Shown) : HeadText;
            var tint = update || aura ? TrayMenu.Amber : TrayMenu.Muted;
            versionItem.ToolTipText = Text.T(update ? "menu_update_tip" : aura ? "menu_aura_tip" : "menu_check_tip");
            if (animate) versionItem.SlideTo(text, tint, update || aura); else versionItem.Set(text, tint, update || aura);
        }

        bool AuraNewer(Release r)
        {
            if (r == null || r.Version == null || !Aura.Installed) return false;
            var have = Paths.Parse(Aura.Version);
            return have != null && r.Version > have;
        }

        void CheckFromMenu()
        {
            if (checking || downloading) return;
            checking = true;
            bool withAura = Aura.Installed;
            var version = versionItem;
            version.SlideTo(Text.T("menu_checking"), TrayMenu.Ink, false);
            var clock = Stopwatch.StartNew();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Release r = null; Exception error = null;
                try { r = Online.Latest(); } catch (Exception e) { error = e; }
                Release a = null;
                if (withAura && error == null)
                    try { a = Online.Latest(Hub.AuraRepo); }
                    catch (Exception e) { Log.Write("IcueAuraBridge update check from the tray failed: " + e.Message); }
                int rest = 1300 - (int)clock.ElapsedMilliseconds;   // long enough to be seen
                if (rest > 0) Thread.Sleep(rest);
                try
                {
                    marshal.BeginInvoke((Action)(() =>
                    {
                        checking = false;
                        if (version != versionItem) return;   // the menu was rebuilt meanwhile
                        if (error != null)
                        {
                            Log.Write("Update check from the tray failed: " + error.Message);
                            version.SlideTo(Text.T("menu_offline"), TrayMenu.Muted, false);
                            After(2400, () => { if (!checking && version == versionItem) ShowVersionState(true); });
                            return;
                        }
                        offer = r != null && r.Version != null && r.Version > Paths.Version ? r : null;
                        auraOffer = a;
                        ShowVersionState(true);
                        if (offer == null && !AuraNewer(auraOffer)) After(VersionItem.SlideMs, () => version.Glow());
                    }));
                }
                catch { }
            });
        }

        void InstallFromMenu()
        {
            var r = offer != null && offer.Version > Paths.Version ? offer : AuraNewer(auraOffer) ? auraOffer : null;
            if (r == null || downloading) return;
            downloading = true;
            var version = versionItem;
            version.SlideTo(Text.F("upd_loading", r.Shown), TrayMenu.Amber, false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string setup = null; Exception error = null;
                try { setup = Online.Download(r); } catch (Exception e) { error = e; }
                try
                {
                    marshal.BeginInvoke((Action)(() =>
                    {
                        downloading = false;
                        if (error != null)
                        {
                            Log.Write("Update download from the tray failed: " + error.Message);
                            version.SlideTo(Text.T("menu_offline"), TrayMenu.Muted, false);
                            After(2400, () => { if (!checking && version == versionItem) ShowVersionState(true); });
                            return;
                        }
                        if (r.IsAura)
                        {
                            // IcueAuraBridge's own setup takes over (it asks for admin rights); this app keeps running.
                            Log.Write("IcueAuraBridge " + r.Shown + " downloaded from the tray, starting its setup.");
                            Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(setup) });
                            auraOffer = null;
                            ShowVersionState(true);
                            return;
                        }
                        Log.Write("Update " + r.Shown + " downloaded from the tray, starting the setup.");
                        Process.Start(new ProcessStartInfo(setup, "--update") { UseShellExecute = true });
                        Quit();
                    }));
                }
                catch { }
            });
        }

        static void After(int ms, Action action)
        {
            var t = new FormsTimer { Interval = Math.Max(1, ms) };
            t.Tick += delegate { t.Stop(); t.Dispose(); action(); };
            t.Start();
        }

        public void ShowWindow()
        {
            if (window == null || window.IsDisposed)
            {
                window = new MainWindow(this);
                // Closing frees the whole window; the tray app alone needs far less memory.
                window.FormClosed += delegate { window = null; try { marshal.BeginInvoke((Action)Trim); } catch { } };
            }
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            // Windows keeps background apps from stealing focus; a short TopMost brings the window above the others anyway.
            window.TopMost = true;
            window.TopMost = false;
            window.Activate();
        }

        public void OpenAura()
        {
            try { Hub.OpenAura(Aura); }
            catch (Exception e) { Log.Write("Opening IcueAuraBridge failed: " + e.Message); }
        }

        public void Quit()
        {
            Log.Write("App quits.");
            tray.Visible = false;
            if (watcher != null) watcher.Dispose();
            if (window != null && !window.IsDisposed) window.Close();
            ExitThread();
        }

        // Hands memory that's no longer needed back to Windows: after the start, after reading iCUE's files
        // (several MB of text) and after the window closes. Costs a few milliseconds, only at those moments.
        void Trim()
        {
            if (window != null) return;
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            using (var me = Process.GetCurrentProcess())
                SetProcessWorkingSetSize(me.Handle, (IntPtr)(-1), (IntPtr)(-1));
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        public void SetLanguage(string lang)
        {
            Text.Set(lang);
            Settings.Lang = lang;
            Settings.Save();
            Fire();
        }

        void Fire() { var h = Changed; if (h != null) h(); UpdateTray(); }

        void UpdateTray()
        {
            tray.Icon = Aura.Installed ? iconHub : Settings.Enabled ? iconOn : iconOff;
            string t = Settings.Enabled ? Text.F("tray_on", Settings.Percent) : Text.T("tray_off");
            if (Aura.Installed)
                t = Text.T("hub_title") + ": " + Text.T(Aura.Loaded ? "aura_short_ok" : "aura_short_wait") + " · " +
                    (Settings.Enabled ? Text.F("pump_short_on", Settings.Percent) : Text.T("pump_short_off"));
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        // Reads iCUE's state in the background, then updates the UI.
        // iCUE's files (about 2.5 MB of profiles) are parsed again only when they changed, or once an hour;
        // otherwise only "is iCUE running?" is checked.
        // One long-lived thread does it. A pool thread per minute came and went each time and left a few
        // handles behind until the next garbage collection (about 5 more per minute, measured 07.12.).
        readonly AutoResetEvent refreshWanted = new AutoResetEvent(false);
        int refreshLog;   // 1: the next pass writes the status line

        public void Refresh(bool logStatus)
        {
            if (logStatus) Interlocked.Exchange(ref refreshLog, 1);
            refreshWanted.Set();
        }

        void RefreshLoop()
        {
            while (true)
            {
                refreshWanted.WaitOne();
                bool logStatus = Interlocked.Exchange(ref refreshLog, 0) == 1;
                try { RefreshOnce(logStatus); }
                catch (Exception e) { Log.Write("Refresh failed: " + e.Message); }
            }
        }

        void RefreshOnce(bool logStatus)
        {
            IcueState s, last = State;
            string stamp = Icue.Stamp(last);
            if (stamp.Length > 0 && stamp == lastStamp && DateTime.UtcNow - lastFullRead < TimeSpan.FromHours(1))
            {
                last.Running = Icue.IsRunning();
                s = last;
            }
            else
            {
                s = Icue.Read();
                lastStamp = Icue.Stamp(s);
                lastFullRead = DateTime.UtcNow;
                trimPending = true;
            }
            var aura = Hub.ReadAura();
            if (Paths.IsInstalledCopy) Hub.SyncDesktop(aura);
            try { marshal.BeginInvoke((Action)(() => { TookAura(aura); Took(s, logStatus); })); } catch { }
        }

        void TookAura(AuraState a)
        {
            Aura = a;
            if (a.Installed != auraWasInstalled)
            {
                auraWasInstalled = a.Installed;
                Log.Write(a.Installed ? "IcueAuraBridge " + a.Version + " found: showing both as \"RGB & Kühlung\"." : "IcueAuraBridge not installed (any more).");
            }
        }

        void Took(IcueState s, bool logStatus)
        {
            State = s;
            Watch(s);
            if (Aura.Installed && s.Running && !Aura.Loaded)
            {
                if (auraPolls++ < 24) auraPoll.Start();   // two minutes at most, then the minute timer again
            }
            else auraPolls = 0;
            if (logStatus)
            {
                // One line per minute answers "is it working?" without guessing; repeated lines are skipped.
                string line = "Status: iCUE " + (s.Installed ? s.Version : "missing") + (s.Running ? " running" : " not running") +
                    ", Quiet " + s.Percent + " % (target " + Settings.Percent + " %, fix " + (Settings.Enabled ? "on" : "off") + ")" +
                    ", pump uses Quiet: " + (s.PumpUsesQuiet.HasValue ? (s.PumpUsesQuiet.Value ? "yes" : "no") : "unknown") +
                    (Aura.Installed ? ", IcueAuraBridge " + (Aura.Loaded ? "loaded, " + Aura.Devices.Count + " device(s)" : "not loaded") : "");
                if (line != lastStatus || DateTime.Now.Minute == 0) Log.Write(line);
                lastStatus = line;
            }
            if (!Busy && Settings.Enabled && s.PumpFound && s.Percent != Settings.Percent)
            {
                if (notifiedFor != s.Percent)
                {
                    notifiedFor = s.Percent;
                    Log.Write("iCUE reset Quiet to " + s.Percent + " % (target " + Settings.Percent + " %).");
                    tray.ShowBalloonTip(10000, Text.T("reset_title"), Text.F("reset_body", s.Percent, Settings.Percent), ToolTipIcon.Warning);
                }
            }
            else notifiedFor = -1;
            Fire();
            if (trimPending && window == null) { trimPending = false; Trim(); }
        }

        void Watch(IcueState s)
        {
            if (string.IsNullOrEmpty(s.ConfigFile)) return;
            string dir = Path.GetDirectoryName(s.ConfigFile);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            if (watcher != null && string.Equals(watcher.Path, dir, StringComparison.OrdinalIgnoreCase)) return;
            if (watcher != null) watcher.Dispose();
            watcher = new FileSystemWatcher(dir, "configurations")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
            };
            FileSystemEventHandler h = (o, e) => { try { marshal.BeginInvoke((Action)(() => { fileDebounce.Stop(); fileDebounce.Start(); })); } catch { } };
            watcher.Changed += h;
            watcher.Created += h;
            watcher.Renamed += (o, e) => h(o, null);
            watcher.EnableRaisingEvents = true;
        }

        public void SetEnabled(bool on)
        {
            if (Busy) return;
            int target = on ? Settings.Percent : State.Factory;
            Apply(target, on ? "switched on" : "switched off", () => { Settings.Enabled = on; Settings.Save(); });
        }

        public void SetLevel(int percent)
        {
            Settings.Percent = percent;
            Settings.Save();
            Fire();
            if (Settings.Enabled) { levelDebounce.Stop(); levelDebounce.Start(); }
        }

        public void Apply(int percent, string reason) { Apply(percent, reason, null); }

        void Apply(int percent, string reason, Action onSuccess)
        {
            if (Busy) return;
            Busy = true;
            BusyText = Text.T("busy");
            Fire();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Exception error = null;
                IcueState s = null;
                try
                {
                    s = Icue.Apply(percent, reason, t => marshal.BeginInvoke((Action)(() => { BusyText = t + " …"; Fire(); })));
                }
                catch (Exception e) { error = e; Log.Write("Apply " + percent + " % failed: " + e); }
                marshal.BeginInvoke((Action)(() =>
                {
                    Busy = false;
                    BusyText = "";
                    if (error == null && onSuccess != null) onSuccess();
                    if (s != null) Took(s, true); else Refresh(true);
                    if (error != null) Ask.Show(window != null && window.Visible ? window : null, Text.F("err", error.Message), "OK", null);
                }));
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tray.Dispose(); minute.Dispose(); hubEvent.Dispose(); }
            base.Dispose(disposing);
        }
    }

    class MainWindow : Form
    {
        readonly Controller c;
        readonly Flags flags = new Flags();
        readonly CardPanel card = new CardPanel();
        readonly Para title = new Para("") { TextFont = Theme.Font(12.5f, true), Color = Theme.Fore };
        readonly Switch toggle = new Switch { AutoToggle = false };
        readonly Para desc = new Para("");
        readonly Para levelLabel = new Para("") { TextFont = Theme.Font(9.5f, true), Color = Theme.Fore };
        readonly Slider level = new Slider();
        readonly Para levelHint = new Para("") { TextFont = Theme.Font(8.5f, false) };
        readonly StatusRow busyRow = new StatusRow();
        readonly Section status = new Section();
        // The status line stays one line; its points open upward over the pump card, so the window never changes size.
        readonly StatusPop pop = new StatusPop();
        readonly StatusPop.Cell cellIcue = new StatusPop.Cell(), cellPump = new StatusPop.Cell(), cellValue = new StatusPop.Cell(), cellAssign = new StatusPop.Cell();
        readonly LinkBtn updates = new LinkBtn(""), report = new LinkBtn("");
        readonly Para footer = new Para("") { TextFont = Theme.Font(8.5f, false) };

        // Together with IcueAuraBridge: an ASUS-RGB card on top, both cards with their logo.
        readonly CardPanel auraCard = new CardPanel();
        readonly Picture auraPic = new Picture(Art.HubLogo, Theme.S(30)), pumpPic = new Picture("logo.ico", Theme.S(30));
        readonly Para auraTitle = new Para("") { TextFont = Theme.Font(12.5f, true), Color = Theme.Fore };
        readonly Para auraDesc = new Para("");
        readonly StatusRow[] auraRows = { new StatusRow(), new StatusRow(), new StatusRow() };
        readonly Btn auraBtn = new Btn("", false);
        bool hub, hubIconShown;
        int auraShown;   // how many aura rows are in use (Visible reads false while the window is still hidden)

        bool laying;
        static string T(string key) { return CapellixQuiet.Text.T(key); }
        static string F(string key, params object[] args) { return CapellixQuiet.Text.F(key, args); }

        protected override void Dispose(bool disposing)
        {
            var icon = Icon;
            base.Dispose(disposing);
            if (disposing && icon != null) icon.Dispose();
        }

        int Pad { get { return Theme.S(20); } }
        int W { get { return Theme.S(540); } }   // same width as the setup

        public MainWindow(Controller controller)
        {
            c = controller;
            Text = Paths.AppName;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fore;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Art.MakeIcon(32, true);
            AutoScaleMode = AutoScaleMode.None;

            Controls.Add(flags);
            Controls.Add(auraCard);
            auraCard.Controls.Add(auraPic); auraCard.Controls.Add(auraTitle); auraCard.Controls.Add(auraDesc); auraCard.Controls.Add(auraBtn);
            foreach (var r in auraRows) auraCard.Controls.Add(r);
            auraBtn.Click += delegate { c.OpenAura(); };
            Controls.Add(card);
            card.Controls.Add(pumpPic);
            card.Controls.Add(title); card.Controls.Add(toggle); card.Controls.Add(desc);
            card.Controls.Add(levelLabel); card.Controls.Add(level); card.Controls.Add(levelHint); card.Controls.Add(busyRow);
            status.Upward = true;
            Controls.Add(status);
            Controls.Add(pop);
            pop.Cells.AddRange(new[] { cellIcue, cellPump, cellValue, cellAssign });
            Controls.Add(updates); Controls.Add(report); Controls.Add(footer);

            flags.Picked += lang => c.SetLanguage(lang);
            toggle.Toggled += delegate { c.SetEnabled(!c.Settings.Enabled); };
            level.Changed += delegate { c.SetLevel(level.Value); };
            pop.Action.Click += delegate { c.Apply(c.Settings.Percent, "apply again"); };
            status.Toggled += delegate { pop.Open = status.Expanded; };
            pop.MouseClick += delegate { status.Expanded = false; };
            KeyPreview = true;
            KeyDown += (o, e) => { if (e.KeyCode == Keys.Escape && status.Expanded) { status.Expanded = false; e.Handled = true; } };
            updates.Click += delegate { CheckUpdates(); };
            report.Click += delegate { Online.ReportProblem(""); };
            c.Changed += Bind;
            FormClosed += delegate { c.Changed -= Bind; };
            Bind();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        // The whole window draws in one go (WS_EX_COMPOSITED): the sliding status card doesn't tear or flicker.
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= 0x02000000; return p; }
        }

        void Bind()
        {
            if (IsDisposed) return;
            var s = c.State;
            flags.Invalidate();
            BindAura();
            title.Text = T("quiet_title");
            desc.Text = T("quiet_desc");
            levelLabel.Text = T("level");
            levelHint.Text = F("level_hint", s.Factory);
            toggle.On = c.Settings.Enabled;
            toggle.Enabled = !c.Busy && s.PumpFound;
            level.Value = c.Settings.Percent;
            level.Enabled = !c.Busy && s.PumpFound;
            busyRow.Visible = c.Busy;
            if (c.Busy) busyRow.Set(Mark.Busy, c.BusyText, "");

            bool problem = false;
            if (!s.Installed) { Put(cellIcue, Mark.Bad, T("row_icue"), T("row_icue_missing")); problem = true; }
            else Put(cellIcue, s.Running ? Mark.Ok : Mark.Warn, T("row_icue"), F(s.Running ? "row_icue_ok" : "row_icue_off", s.Version));
            if (!s.PumpFound) { Put(cellPump, Mark.Bad, T("row_pump"), T("row_pump_missing")); problem = true; }
            else Put(cellPump, Mark.Ok, T("row_pump"), F("row_pump_ok", s.PumpName));

            bool reset = s.PumpFound && c.Settings.Enabled && s.Percent != c.Settings.Percent && !c.Busy;
            if (s.PumpFound)
                Put(cellValue, reset ? Mark.Warn : Mark.Ok, T("row_value"),
                    reset ? F("row_value_reset", s.Percent, c.Settings.Percent) : F("row_value_detail", s.Percent, s.Factory));
            else Put(cellValue, Mark.Pending, T("row_value"), "");
            if (reset) problem = true;
            pop.Action.Text = T("reapply");
            pop.ActionShown = reset;

            if (!s.PumpUsesQuiet.HasValue) Put(cellAssign, Mark.Warn, T("row_assign"), T("row_assign_unknown"));
            else if (s.PumpUsesQuiet.Value) Put(cellAssign, Mark.Ok, T("row_assign"), s.ActiveProfile.Length > 0 ? F("row_assign_ok", s.ActiveProfile) : "");
            else { Put(cellAssign, Mark.Warn, T("row_assign"), T("row_assign_no")); problem = true; }

            status.Title = T(hub ? "status_pump" : "status");
            status.Mark = problem ? Mark.Warn : Mark.Ok;
            status.Summary = problem ? T("needs_look")
                : T("all_good") + " · " + (c.Settings.Enabled ? T("on") : T("off")) + " · " + s.Percent + " %";
            status.Invalidate();
            pop.Invalidate();

            updates.Text = T("check_updates");
            report.Text = T("report");
            if (footer.Tag == null) footer.Text = "Version " + Paths.VersionText;
            Relayout();
        }

        static void Put(StatusPop.Cell cell, Mark m, string title, string detail) { cell.Mark = m; cell.Title = title; cell.Detail = detail ?? ""; }

        void BindAura()
        {
            var a = c.Aura;
            hub = a.Installed;
            Text = hub ? T("hub_title") : Paths.AppName;
            if (hub != hubIconShown)
            {
                hubIconShown = hub;
                var old = Icon;
                Icon = hub ? Art.HubIcon(32) : Art.MakeIcon(32, true);
                if (old != null) old.Dispose();
            }
            auraCard.Visible = hub;
            pumpPic.Visible = hub;
            if (!hub) return;

            auraTitle.Text = T("aura_title");
            auraDesc.Text = T("aura_desc");
            auraBtn.Text = T("aura_open");
            foreach (var r in auraRows) r.Visible = false;
            auraShown = 1;
            if (a.Loaded && a.Devices.Count > 0)
            {
                // One line per device; the mainboard first.
                var list = a.Devices.OrderBy(d => d.Gpu).Take(auraRows.Length).ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    auraRows[i].Set(Mark.Ok, T(list[i].Gpu ? "aura_gpu" : "aura_board"), F("aura_device", list[i].Name, list[i].Leds));
                    auraRows[i].Visible = true;
                }
                auraShown = list.Count;
            }
            else
            {
                if (a.Loaded) auraRows[0].Set(Mark.Bad, T("aura_none"), T("aura_none_detail"));
                else if (c.State.Running) auraRows[0].Set(Mark.Warn, T("aura_not_loaded"), T("aura_not_loaded_detail"));
                else auraRows[0].Set(Mark.Pending, T("aura_icue_off"), T("aura_icue_off_detail"));
                auraRows[0].Visible = true;
            }
        }

        void Relayout()
        {
            if (laying) return;
            laying = true;
            try { DoLayout(); } finally { laying = false; }
        }

        void DoLayout()
        {
            // No header: the window title already shows name and icon, so the card starts at the top.
            int pad = Pad, w = W - 2 * pad, ip = Theme.S(18), iw = w - 2 * ip;
            int y = pad;
            int px = hub ? pumpPic.Width + Theme.S(12) : 0;   // room for the logo in front of the titles

            if (hub)
            {
                int ay = ip;
                auraPic.Location = new Point(ip, ay);
                auraTitle.SetBounds(ip + px, ay, iw - px, 10); auraTitle.Fit();
                auraTitle.Top = ay + (auraPic.Height - auraTitle.Height) / 2;
                ay = Math.Max(auraPic.Bottom, auraTitle.Bottom) + Theme.S(6);
                auraDesc.SetBounds(ip, ay, iw, 10); auraDesc.Fit(); ay = auraDesc.Bottom + Theme.S(10);
                for (int i = 0; i < auraShown; i++)
                {
                    var r = auraRows[i];
                    r.SetBounds(ip, ay, iw, 10); r.Fit(); ay = r.Bottom + Theme.S(6);
                }
                auraBtn.SetBounds(ip, ay + Theme.S(4), Theme.S(190), Theme.S(34));
                ay = auraBtn.Bottom;
                auraCard.SetBounds(pad, y, w, ay + ip);
                y = auraCard.Bottom + Theme.S(12);
            }

            int cy = ip;
            toggle.Location = new Point(iw + ip - toggle.Width, cy + (hub ? (pumpPic.Height - toggle.Height) / 2 : 0));
            pumpPic.Location = new Point(ip, cy);
            title.SetBounds(ip + px, cy, iw - px - toggle.Width - Theme.S(10), 10); title.Fit();
            if (hub) title.Top = cy + (pumpPic.Height - title.Height) / 2;
            cy = Math.Max(Math.Max(title.Bottom, toggle.Bottom), hub ? pumpPic.Bottom : 0) + Theme.S(6);
            desc.SetBounds(ip, cy, iw, 10); desc.Fit(); cy = desc.Bottom + Theme.S(12);
            // Level: label, slider with the value in yellow on its right.
            int lw = Theme.S(56);
            level.SetBounds(ip + lw, cy, iw - lw, Theme.S(30));
            levelLabel.SetBounds(ip, cy, lw, 10); levelLabel.Fit();
            levelLabel.Top = cy + (level.Height - levelLabel.Height) / 2;
            cy = level.Bottom + Theme.S(4);
            // The busy line takes the place of the hint, so the card keeps its height while iCUE restarts.
            levelHint.SetBounds(ip, cy, iw, 10); levelHint.Fit();
            int slot = levelHint.Height;
            if (c.Busy) { busyRow.SetBounds(ip, cy, iw, 10); busyRow.Fit(); slot = Math.Max(slot, busyRow.Height); }
            levelHint.Visible = !c.Busy;
            cy += slot + Theme.S(2);
            card.SetBounds(pad, y, w, cy + ip);
            y = card.Bottom + Theme.S(12);

            status.SetBounds(pad, y, w, status.Height);
            y = status.Bottom + Theme.S(14);
            // The pop-up covers the pump card; if its points need more room it grows further up, never below the status line.
            var home = card.Bounds;
            pop.SetHome(home);
            int need = Math.Min(pop.ContentHeight, card.Bottom - Theme.S(8));
            if (need > home.Height) pop.SetHome(new Rectangle(home.X, card.Bottom - need, home.Width, need));

            updates.Location = new Point(pad, y);
            report.Location = new Point(updates.Right + Theme.S(16), y);
            flags.Location = new Point(W - pad - flags.Width, y);
            footer.SetBounds(report.Right + Theme.S(12), y + Theme.S(3), flags.Left - Theme.S(12) - report.Right - Theme.S(12), 10);
            footer.Fit();
            footer.Color = Theme.Muted;
            y = Math.Max(updates.Bottom, footer.Bottom) + pad;
            ClientSize = new Size(W, y);
        }

        void CheckUpdates()
        {
            footer.Tag = "busy";
            footer.Text = T("busy");
            ThreadPool.QueueUserWorkItem(delegate
            {
                Release r = null; Exception error = null;
                try { r = Online.Latest(); } catch (Exception e) { error = e; }
                BeginInvoke((Action)(() =>
                {
                    footer.Tag = "msg";
                    if (error != null) footer.Text = F("upd_failed", error.Message);
                    else if (r == null || r.Version == null) footer.Text = T("upd_norelease");
                    else if (r.Version <= Paths.Version) footer.Text = F("upd_none", Paths.VersionText);
                    else
                    {
                        footer.Text = "";
                        if (Ask.Show(this, F("upd_available", Paths.Format(r.Version)), F("update_to", Paths.Format(r.Version)), T("back")))
                            Download(r);
                    }
                    Relayout();
                }));
            });
            Relayout();
        }

        void Download(Release r)
        {
            footer.Text = F("upd_loading", Paths.Format(r.Version));
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string setup = Online.Download(r);
                    BeginInvoke((Action)(() =>
                    {
                        Process.Start(new ProcessStartInfo(setup, "--update") { UseShellExecute = true });
                        c.Quit();
                    }));
                }
                catch (Exception e)
                {
                    BeginInvoke((Action)(() => { footer.Text = F("upd_failed", e.Message); Relayout(); }));
                }
            });
        }
    }

    static class SectionExt
    {
        public static void SetBody(this Section s, int h) { s.SetBodyHeight(h); }
    }
}
