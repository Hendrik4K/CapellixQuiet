using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
        public bool Busy;
        public string BusyText = "";
        public event Action Changed;

        readonly NotifyIcon tray = new NotifyIcon();
        readonly Control marshal = new Control();
        readonly FormsTimer minute = new FormsTimer { Interval = 60000 };
        readonly FormsTimer fileDebounce = new FormsTimer { Interval = 3000 };
        readonly FormsTimer levelDebounce = new FormsTimer { Interval = 1200 };
        FileSystemWatcher watcher;
        MainWindow window;
        Icon iconOn, iconOff;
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

            var menu = new ContextMenuStrip();
            tray.ContextMenuStrip = menu;
            menu.Opening += delegate { BuildMenu(menu); };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.BalloonTipClicked += delegate { if (Settings.Enabled) Apply(Settings.Percent, "after reset"); };
            tray.Icon = Settings.Enabled ? iconOn : iconOff;
            tray.Text = Paths.AppName;
            tray.Visible = true;

            minute.Tick += delegate { Refresh(true); };
            minute.Start();
            fileDebounce.Tick += delegate { fileDebounce.Stop(); Refresh(false); };
            levelDebounce.Tick += delegate { levelDebounce.Stop(); if (Settings.Enabled) Apply(Settings.Percent, "level"); };
            Text.Changed += delegate { UpdateTray(); };

            new Thread(() => WaitFor(showEvent, ShowWindow)) { IsBackground = true }.Start();
            new Thread(() => WaitFor(exitEvent, Quit)) { IsBackground = true }.Start();

            Log.Write("App " + Paths.VersionText + " started" + (showWindow ? "" : " (autostart)") + ".");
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

        void BuildMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            var toggle = new ToolStripMenuItem(Text.T("quiet_title")) { Checked = Settings.Enabled, Enabled = !Busy && State.PumpFound };
            toggle.Click += delegate { SetEnabled(!Settings.Enabled); };
            menu.Items.Add(toggle);
            menu.Items.Add(Text.T("tray_open"), null, delegate { ShowWindow(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Text.T("tray_quit"), null, delegate { Quit(); });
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
            SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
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
            tray.Icon = Settings.Enabled ? iconOn : iconOff;
            string t = Settings.Enabled ? Text.F("tray_on", Settings.Percent) : Text.T("tray_off");
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        // Reads iCUE's state in the background, then updates the UI.
        // iCUE's files (about 2.5 MB of profiles) are parsed again only when they changed, or once an hour;
        // otherwise only "is iCUE running?" is checked.
        public void Refresh(bool logStatus)
        {
            ThreadPool.QueueUserWorkItem(delegate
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
                try { marshal.BeginInvoke((Action)(() => Took(s, logStatus))); } catch { }
            });
        }

        void Took(IcueState s, bool logStatus)
        {
            State = s;
            Watch(s);
            if (logStatus)
            {
                // One line per minute answers "is it working?" without guessing; repeated lines are skipped.
                string line = "Status: iCUE " + (s.Installed ? s.Version : "missing") + (s.Running ? " running" : " not running") +
                    ", Quiet " + s.Percent + " % (target " + Settings.Percent + " %, fix " + (Settings.Enabled ? "on" : "off") + ")" +
                    ", pump uses Quiet: " + (s.PumpUsesQuiet.HasValue ? (s.PumpUsesQuiet.Value ? "yes" : "no") : "unknown");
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
            if (disposing) { tray.Dispose(); minute.Dispose(); }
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
        readonly StatusRow rowIcue = new StatusRow(), rowPump = new StatusRow(), rowValue = new StatusRow(), rowAssign = new StatusRow(), rowNote = new StatusRow();
        readonly Btn reapply = new Btn("", true);
        readonly LinkBtn updates = new LinkBtn(""), report = new LinkBtn("");
        readonly Para footer = new Para("") { TextFont = Theme.Font(8.5f, false) };
        bool userOpenedStatus;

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
            Controls.Add(card);
            card.Controls.Add(title); card.Controls.Add(toggle); card.Controls.Add(desc);
            card.Controls.Add(levelLabel); card.Controls.Add(level); card.Controls.Add(levelHint); card.Controls.Add(busyRow);
            Controls.Add(status);
            status.Body.Controls.Add(rowIcue); status.Body.Controls.Add(rowPump); status.Body.Controls.Add(rowValue);
            status.Body.Controls.Add(rowAssign); status.Body.Controls.Add(reapply); status.Body.Controls.Add(rowNote);
            Controls.Add(updates); Controls.Add(report); Controls.Add(footer);

            flags.Picked += lang => c.SetLanguage(lang);
            toggle.Toggled += delegate { c.SetEnabled(!c.Settings.Enabled); };
            level.Changed += delegate { c.SetLevel(level.Value); };
            reapply.Click += delegate { c.Apply(c.Settings.Percent, "apply again"); };
            status.HeightChanged += delegate { Relayout(); };
            status.MouseClick += delegate { userOpenedStatus = true; };
            updates.Click += delegate { CheckUpdates(); };
            report.Click += delegate { Online.ReportProblem(""); };
            c.Changed += Bind;
            FormClosed += delegate { c.Changed -= Bind; };
            Bind();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        void Bind()
        {
            if (IsDisposed) return;
            var s = c.State;
            flags.Invalidate();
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
            if (!s.Installed) { rowIcue.Set(Mark.Bad, T("row_icue"), T("row_icue_missing")); problem = true; }
            else rowIcue.Set(s.Running ? Mark.Ok : Mark.Warn, T("row_icue"), F(s.Running ? "row_icue_ok" : "row_icue_off", s.Version));
            if (!s.PumpFound) { rowPump.Set(Mark.Bad, T("row_pump"), T("row_pump_missing")); problem = true; }
            else rowPump.Set(Mark.Ok, T("row_pump"), F("row_pump_ok", s.PumpName));

            bool reset = s.PumpFound && c.Settings.Enabled && s.Percent != c.Settings.Percent && !c.Busy;
            if (s.PumpFound)
                rowValue.Set(reset ? Mark.Warn : Mark.Ok, T("row_value"),
                    reset ? F("row_value_reset", s.Percent, c.Settings.Percent) : F("row_value_detail", s.Percent, s.Factory));
            else rowValue.Set(Mark.Pending, T("row_value"), "");
            if (reset) problem = true;
            reapply.Text = T("reapply");
            reapply.Visible = reset;

            if (!s.PumpUsesQuiet.HasValue) rowAssign.Set(Mark.Warn, T("row_assign"), T("row_assign_unknown"));
            else if (s.PumpUsesQuiet.Value) rowAssign.Set(Mark.Ok, T("row_assign"), s.ActiveProfile.Length > 0 ? F("row_assign_ok", s.ActiveProfile) : "");
            else { rowAssign.Set(Mark.Warn, T("row_assign"), T("row_assign_no")); problem = true; }
            rowNote.Set(Mark.Warn, T("warning"), T("warning_text"));

            status.Title = T("status");
            status.Mark = problem ? Mark.Warn : Mark.Ok;
            status.Summary = problem ? T("needs_look")
                : T("all_good") + " · " + (c.Settings.Enabled ? T("on") : T("off")) + " · " + s.Percent + " %";
            if (problem) status.Expanded = true;
            else if (!userOpenedStatus) status.Expanded = false;
            status.Invalidate();

            updates.Text = T("check_updates");
            report.Text = T("report");
            if (footer.Tag == null) footer.Text = "Version " + Paths.VersionText;
            Relayout();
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

            int cy = ip;
            toggle.Location = new Point(iw + ip - toggle.Width, cy);
            title.SetBounds(ip, cy, iw - toggle.Width - Theme.S(10), 10); title.Fit();
            cy = Math.Max(title.Bottom, toggle.Bottom) + Theme.S(6);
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
            if (busyRow.Visible) { busyRow.SetBounds(ip, cy, iw, 10); busyRow.Fit(); slot = Math.Max(slot, busyRow.Height); }
            levelHint.Visible = !busyRow.Visible;
            cy += slot + Theme.S(2);
            card.SetBounds(pad, y, w, cy + ip);
            y = card.Bottom + Theme.S(12);

            status.SetBounds(pad, y, w, status.Height);
            int bw = w - Theme.S(28), by = 0;
            foreach (var r in new[] { rowIcue, rowPump, rowValue })
            {
                r.SetBounds(0, by, bw, 10); r.Fit(); by = r.Bottom + Theme.S(8);
            }
            if (reapply.Visible) { reapply.SetBounds(Theme.S(32), by, Theme.S(170), Theme.S(34)); by = reapply.Bottom + Theme.S(10); }
            rowAssign.SetBounds(0, by, bw, 10); rowAssign.Fit(); by = rowAssign.Bottom + Theme.S(8);
            rowNote.SetBounds(0, by, bw, 10); rowNote.Fit(); by = rowNote.Bottom;
            status.SetBody(by);
            y = status.Bottom + Theme.S(14);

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
