using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CapellixQuiet.Wizard
{
    // One readable step on the progress page. Run gets a callback for sub-steps and returns a detail line.
    // A detail starting with "!" marks the step as a note (yellow) instead of a plain check.
    class Step
    {
        public string Key;
        public Func<Action<string>, string> Run;
        public RowList.Item Row;
        public Step(string key, Func<Action<string>, string> run) { Key = key; Run = run; }
    }

    // The guided setup as a Windows 11 wizard (Inno Setup style, like the IcueAuraBridge setup):
    // welcome, check, setup type, customize, install, finish. Started again it shows the status and offers
    // change, repair/update, remove. Welcome and finish pages have the picture column on the left; inner pages
    // a header band with title, sentence and logo. At the bottom a grey footer: Cancel, icons and links on the
    // left (below the picture column on pages that have one), < Back and Next > on the right.
    // The flags are only on the welcome page.
    class SetupWindow : Form
    {
        readonly Flags flags = new Flags();
        readonly IconBtn reportBtn = new IconBtn("report");
        readonly ToolTip tips = new ToolTip();
        readonly List<Control> barRight = new List<Control>(), barLeft = new List<Control>(), barLinks = new List<Control>();
        readonly string mode;          // null = normal start, "remove", "update", "setup"
        IcueState state;
        InstallOptions opts;
        Action page;
        bool working, showFlags, showReport, langPicked, dataDeleted, checkShown, deleteData, quickChosen = true;
        string reportContext = "";
        System.Windows.Forms.Timer checkTimer;
        RowList runList;
        SidePanel side;
        Btn nextBtn;
        int y, cx, cw, checkRestY;

        int W { get { return Theme.S(600); } }
        int H { get { return Theme.S(484); } }        // fixed height, so the window doesn't jump between pages
        int HeaderH { get { return Theme.S(64); } }
        int FootH { get { return Theme.S(54); } }
        int SideW { get { return Theme.S(164); } }
        int ContentBottom { get { return H - FootH - Theme.S(18); } }

        static string T(string key) { return CapellixQuiet.Text.T(key); }
        static string F(string key, params object[] args) { return CapellixQuiet.Text.F(key, args); }

        public SetupWindow(string mode)
        {
            this.mode = mode;
            Text = Paths.AppName + " " + Paths.VersionText;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fore;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Icon = WArt.MakeIcon(32);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            foreach (Control c in new Control[] { flags, reportBtn }) { c.BackColor = Theme.Footer; Controls.Add(c); }
            flags.Picked += lang =>
            {
                langPicked = true;
                CapellixQuiet.Text.Set(lang);
                flags.Invalidate();
                if (!working && page != null) ShowPage(page);
            };
            reportBtn.Click += delegate { Online.ReportProblem(reportContext); };
            FormClosing += (s, e) => { if (working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

            state = Icue.Read();
            Log.Write("Setup " + Paths.VersionText + " started" + (mode != null ? " (" + mode + ")" : "") + " from " + Paths.Self);

            if (mode == "remove") ShowPage(RemovePage);
            else if (mode == "update") RunInstall(Installer.Current(), "update");
            else if (Installer.IsInstalled) ShowPage(MaintenancePage);
            else { opts = FreshOptions(); ShowPage(WelcomePage); }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        // The grey footer with a line above it.
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int fy = ClientSize.Height - FootH;
            using (var b = new SolidBrush(Theme.Footer)) e.Graphics.FillRectangle(b, 0, fy, ClientSize.Width, FootH);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, fy, ClientSize.Width, fy);
        }

        InstallOptions FreshOptions()
        {
            var o = new InstallOptions();
            // Someone who already did the forum fix by hand keeps the value they chose.
            if (state.PumpFound && state.Percent != state.Factory && state.Percent >= Settings.MinPercent && state.Percent <= Settings.MaxPercent) o.Percent = state.Percent;
            return o;
        }

        // ---------- page building ----------

        void ShowPage(Action p)
        {
            page = p;
            if (checkTimer != null) { checkTimer.Stop(); checkTimer.Dispose(); checkTimer = null; }
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList())
                if (c != flags && c != reportBtn) { Controls.Remove(c); c.Dispose(); }
            barRight.Clear(); barLeft.Clear(); barLinks.Clear();
            showFlags = false; showReport = false;
            runList = null; side = null; nextBtn = null;
            reportContext = "";
            cx = Theme.S(32); cw = W - 2 * cx; y = Theme.S(24);
            p();
            FitPage();
            ResumeLayout();
            Invalidate();
            if (nextBtn != null && nextBtn.Enabled) nextBtn.Focus();
        }

        // Inner page: header band with title, sentence and logo.
        void Header(string title, string sub)
        {
            var h = new HeaderBand { Title = title, Sub = sub };
            Controls.Add(h);
            h.SetBounds(0, 0, W, HeaderH);
            cx = Theme.S(32); cw = W - 2 * cx;
            y = HeaderH + Theme.S(18);
        }

        // Welcome or finish page: picture column on the left, text on the right.
        void Side()
        {
            side = new SidePanel();
            Controls.Add(side);
            side.SetBounds(0, 0, SideW, H - FootH);
            cx = SideW + Theme.S(26); cw = W - cx - Theme.S(26);
            y = Theme.S(30);
        }

        // Window height: the fixed one, unless a page really needs more.
        void FitPage()
        {
            int need = y + Theme.S(18) + FootH;
            ClientSize = new Size(W, Math.Max(H, need));
            if (side != null) side.Height = ClientSize.Height - FootH;
            LayoutFooter();
        }

        // Footer. Right: the main buttons, the first one added sits in the corner. Left: on the welcome page the flags,
        // otherwise "Cancel"; then the report icon and links. On pages with the picture column the left group sits centred below it.
        void LayoutFooter()
        {
            int fy = ClientSize.Height - FootH;
            flags.Visible = showFlags;
            reportBtn.Visible = showReport;
            var left = new List<Control>();
            if (showFlags) left.Add(flags);
            left.AddRange(barLeft);
            if (showReport) left.Add(reportBtn);
            left.AddRange(barLinks);
            int gap = Theme.S(10), total = left.Sum(c => c.Width) + gap * Math.Max(0, left.Count - 1);
            int x = side != null ? Math.Max(Theme.S(8), (SideW - total) / 2) : Theme.S(16);
            foreach (var c in left) { c.Location = new Point(x, fy + (FootH - c.Height) / 2); x = c.Right + gap; }
            tips.SetToolTip(reportBtn, T("report"));
            int bx = W - Theme.S(16);
            foreach (var c in barRight)
            {
                bx -= c.Width;
                c.Location = new Point(bx, fy + (FootH - c.Height) / 2);
                bx -= Theme.S(8);
            }
        }

        Btn BarBtn(string text, bool primary, Action click, bool left = false)
        {
            var b = new Btn(text, primary) { BackColor = Theme.Footer };
            b.Width = Math.Max(Theme.S(92), TextRenderer.MeasureText(text, Theme.Font(9.5f, false)).Width + Theme.S(28));
            Controls.Add(b);
            b.Click += delegate { click(); };
            (left ? barLeft : barRight).Add(b);
            return b;
        }

        void BarLink(string text, Action click)
        {
            var l = new LinkBtn(text) { BackColor = Theme.Footer };
            Controls.Add(l);
            l.Click += delegate { click(); };
            barLinks.Add(l);
        }

        void ClearBar()
        {
            foreach (var c in barRight.Concat(barLeft)) { Controls.Remove(c); c.Dispose(); }
            barRight.Clear(); barLeft.Clear();
        }

        // The wizard buttons. First page (back == null): [Cancel] [Next >] in the corner.
        // Later pages: [Cancel] left, [< Back] [Next >] in the corner. cancel == null leaves out Cancel.
        Btn Nav(Action back, string nextText, Action next, string cancel)
        {
            nextBtn = BarBtn(nextText, true, next);
            if (back != null) BarBtn(T("back_btn"), false, back);
            if (cancel != null) BarBtn(cancel, false, () => Close(), back != null);
            return nextBtn;
        }

        Para AddPara(string text, Font font, Color color, int gapAfter)
        {
            var p = new Para(text) { TextFont = font, Color = color };
            Controls.Add(p);
            p.SetBounds(cx, y, cw, 10);
            p.Fit();
            y = p.Bottom + gapAfter;
            return p;
        }

        void AddHint(string text) { AddPara(text, Theme.Font(9, false), Theme.Muted, Theme.S(8)); }

        // A blue line at the bottom of the page, right above the buttons: something is about to happen (iCUE restarts).
        void AddBottomNote(string text)
        {
            var p = new Para(text) { TextFont = Theme.Font(9, false), Color = Theme.Accent };
            Controls.Add(p);
            p.SetBounds(cx, 0, cw, 10);
            p.Fit();
            p.Top = Math.Max(y, H - FootH - Theme.S(18) - p.Height);
            y = p.Bottom;
        }

        void AddBullets(IEnumerable<string> lines)
        {
            foreach (string line in lines) AddPara("•  " + line, Theme.Font(9.5f, false), Theme.Muted, Theme.S(3));
        }

        StatusRow AddRow(Mark m, string title, string detail)
        {
            var r = new StatusRow();
            Controls.Add(r);
            r.SetBounds(cx, y, cw, 10);
            r.Set(m, title, detail);
            y = r.Bottom + Theme.S(4);
            return r;
        }

        Hero AddHero(Mark m, string title)
        {
            var h = new Hero { Mark = m, Title = title };
            Controls.Add(h);
            h.SetBounds(cx, y, cw, Theme.S(44));
            y = h.Bottom + Theme.S(14);
            return h;
        }

        Tick AddTick(int left, int width, string label, string hint, bool on, Action<bool> changed)
        {
            var t = new Tick(label, hint, on);
            Controls.Add(t);
            t.SetBounds(left, y, width, 10);
            t.Fit();
            t.Toggled += changed;
            y = t.Bottom + Theme.S(10);
            return t;
        }

        Choice AddChoice(List<Choice> group, string title, string desc, bool selected, Action picked)
        {
            var c = new Choice(title, desc) { Group = group, Selected = selected };
            group.Add(c);
            Controls.Add(c);
            c.SetBounds(cx, y, cw, 10);
            c.Fit();
            c.Picked += delegate { picked(); };
            y = c.Bottom + Theme.S(8);
            return c;
        }

        // ---------- 1. welcome ----------

        void WelcomePage()
        {
            Side();
            AddPara(T("welcome_title"), Theme.Display(15), Theme.Fore, Theme.S(18));
            AddPara(T("welcome_text"), Theme.Font(10, false), Theme.Fore, Theme.S(10));
            AddPara(T("welcome_text2"), Theme.Font(10, false), Theme.Fore, Theme.S(10));
            AddPara(T("welcome_next"), Theme.Font(10, false), Theme.Muted, Theme.S(10));
            Nav(null, T("next"), () => ShowPage(CheckPage), T("cancel"));
            showFlags = true;
        }

        // ---------- 2. check ----------

        bool Blocked { get { return !state.Installed || !state.PumpFound; } }

        // The check lines as (mark, title, detail); the reading itself happened at the start.
        List<Tuple<Mark, string, string>> CheckRows()
        {
            var rows = new List<Tuple<Mark, string, string>>();
            Action<Mark, string, string> add = (m, t, d) => rows.Add(Tuple.Create(m, t, d));
            var os = Environment.OSVersion.Version;
            add(os.Major >= 10 ? Mark.Ok : Mark.Warn, T("chk_windows"), os.Major >= 10 && os.Build >= 22000 ? "Windows 11" : "Windows " + os);
            if (!state.Installed) add(Mark.Bad, T("row_icue"), T("row_icue_missing"));
            else add(Mark.Ok, T("row_icue"), F(state.Running ? "row_icue_ok" : "row_icue_off", state.Version));
            if (!state.PumpFound) { add(Mark.Bad, T("row_pump"), T("row_pump_missing")); return rows; }
            add(Mark.Ok, T("row_pump"), F("row_pump_ok", state.PumpName));
            string v = state.Percent != state.Factory ? F("chk_value_mod", state.Percent, state.Factory) : F("chk_value_factory", state.Percent);
            if (state.ReadOnly) v += " " + T("chk_readonly");
            add(state.ReadOnly ? Mark.Warn : Mark.Ok, T("chk_value"), v);
            if (!state.PumpUsesQuiet.HasValue) add(Mark.Warn, T("row_assign"), T("row_assign_unknown"));
            else if (state.PumpUsesQuiet.Value) add(Mark.Ok, T("row_assign"), state.ActiveProfile.Length > 0 ? F("row_assign_ok", state.ActiveProfile) : "");
            else add(Mark.Warn, T("row_assign"), T("row_assign_no"));
            add(Mark.Warn, T("warning"), T("warning_text"));
            return rows;
        }

        List<string> WhatHappens(InstallOptions o)
        {
            var list = new List<string> { T("wh_copy") };
            if (o.StartMenu && o.Desktop) list.Add(T("wh_links_both"));
            else if (o.Desktop) list.Add(T("wh_desktop"));
            else if (o.StartMenu) list.Add(T("wh_startmenu"));
            if (o.Autostart) list.Add(T("wh_autostart"));
            list.Add(T("wh_apps"));
            if (!o.EnableFix) list.Add(T("wh_fix_off"));
            else list.Add(F(state.Percent == o.Percent ? "wh_fix_same" : "wh_fix", o.Percent));
            return list;
        }

        // iCUE restarts when the setup writes a new "Quiet" value.
        bool RestartsIcue(InstallOptions o) { return state.PumpFound && o.EnableFix && state.Percent != o.Percent; }

        // The lines appear one after another: title with a spinner, then the result. "Next" works once all are done.
        void CheckPage()
        {
            Header(T("check_title"), T("check_sub"));
            var list = new RowList();
            Controls.Add(list);
            list.SetBounds(cx, y, cw, Math.Min(RowList.HeightFor(6), ContentBottom - y));
            checkRestY = list.Bottom + Theme.S(12);
            y = list.Bottom;
            Nav(() => ShowPage(WelcomePage), T("next"), () => ShowPage(ChoosePage), T("cancel")).Enabled = false;
            var rows = CheckRows();

            if (checkShown)   // language switched or back from the next page: no second round of spinners
            {
                foreach (var r in rows) list.Add(r.Item1, r.Item2, r.Item3, false);
                CheckRest();
                return;
            }
            int i = 0;
            RowList.Item cur = null;
            checkTimer = new System.Windows.Forms.Timer { Interval = 300 };
            checkTimer.Tick += delegate
            {
                if (cur != null) { list.Set(cur, rows[i - 1].Item1, rows[i - 1].Item2, rows[i - 1].Item3); cur = null; return; }
                if (i < rows.Count) { cur = list.Add(Mark.Busy, rows[i].Item2, ""); i++; return; }
                checkTimer.Stop();
                checkShown = true;
                CheckRest();
            };
            checkTimer.Start();
        }

        void CheckRest()
        {
            if (Blocked)
            {
                SuspendLayout();
                y = checkRestY;
                string why = !state.Installed ? "blocked_icue" : "blocked_pump";
                AddPara(T(why), Theme.Font(10, true), Theme.Bad, Theme.S(8));
                reportContext = "Setup check: " + why;
                showReport = true;
                FitPage();
                ResumeLayout();
                return;
            }
            nextBtn.Enabled = true;
            nextBtn.Focus();
        }

        // ---------- 3. setup type: quick or customize ----------

        void ChoosePage()
        {
            Header(T("choose_title"), T("choose_sub"));
            var group = new List<Choice>();
            AddChoice(group, T("quick"), T("quick_desc"), quickChosen, () => { quickChosen = true; ShowPage(ChoosePage); });
            AddChoice(group, T("customize"), T("customize_desc"), !quickChosen, () => { quickChosen = false; ShowPage(ChoosePage); });
            if (quickChosen)
            {
                y += Theme.S(6);
                AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(5));
                AddBullets(WhatHappens(opts));
                if (RestartsIcue(opts)) AddBottomNote(T("icue_note"));
            }
            Nav(() => ShowPage(CheckPage), quickChosen ? T("install") : T("next"),
                () => { if (quickChosen) RunInstall(opts, "install"); else ShowPage(() => CustomizePage("install")); }, T("cancel"));
        }

        // ---------- 4. customize (also "Change") ----------

        void CustomizePage(string runMode)
        {
            Header(runMode == "change" ? T("change") : T("customize"), T("customize_sub"));
            Slider level = null;
            AddTick(cx, cw, T("opt_fix"), T("opt_fix_hint"), opts.EnableFix, on => { opts.EnableFix = on; if (level != null) level.Enabled = on; });

            // The level belongs to the fix, so it sits indented under its check box.
            int indent = cx + Theme.S(28), inner = cw - Theme.S(28);
            y -= Theme.S(4);
            var label = new Para(T("level")) { TextFont = Theme.Font(9.5f, false), Color = Theme.Fore };
            Controls.Add(label);
            label.SetBounds(indent, 0, Theme.S(60), 10);
            label.Fit();
            label.Width = TextRenderer.MeasureText(label.Text, label.TextFont).Width + Theme.S(2);
            level = new Slider { Value = opts.Percent, Enabled = opts.EnableFix };
            Controls.Add(level);
            int sx = label.Right + Theme.S(12);
            level.SetBounds(sx, y, Math.Min(Theme.S(300), cx + cw - sx), level.Height);
            label.Top = y + (level.Height - label.Height) / 2;
            level.Changed += delegate { opts.Percent = level.Value; };
            y = level.Bottom + Theme.S(2);
            var hint = new Para(F("level_hint", state.Factory)) { TextFont = Theme.Font(9, false) };
            Controls.Add(hint);
            hint.SetBounds(indent, y, inner, 10);
            hint.Fit();
            y = hint.Bottom + Theme.S(14);

            AddTick(cx, cw, T("opt_autostart"), T("opt_autostart_hint"), opts.Autostart, on => opts.Autostart = on);
            AddTick(cx, cw, T("opt_desktop"), null, opts.Desktop, on => opts.Desktop = on);
            AddTick(cx, cw, T("opt_startmenu"), T("opt_startmenu_hint"), opts.StartMenu, on => opts.StartMenu = on);

            AddBottomNote(T("icue_note_maybe"));
            Nav(() => ShowPage(runMode == "change" ? (Action)MaintenancePage : ChoosePage),
                T(runMode == "change" ? "btn_apply" : "install"), () => RunInstall(opts, runMode), T("cancel"));
        }

        // ---------- later: status, change, repair/update, remove ----------

        void MaintenancePage()
        {
            var installed = Installer.InstalledVersion;
            bool newer = installed != null && Paths.Version > installed;
            Header(T("maint_title"), F("maint_detail", installed != null ? Paths.Format(installed) : "?"));
            if (!state.Installed) AddRow(Mark.Bad, T("row_icue"), T("row_icue_missing"));
            else if (!state.PumpFound) AddRow(Mark.Bad, T("row_pump"), T("row_pump_missing"));
            else
            {
                AddRow(Mark.Ok, state.PumpName, F("row_value_detail", state.Percent, state.Factory));
                if (state.PumpUsesQuiet.HasValue && !state.PumpUsesQuiet.Value) AddRow(Mark.Warn, T("row_assign"), T("row_assign_no"));
            }

            y += Theme.S(6);
            AddPara(T("maint_ask"), Theme.Font(10, true), Theme.Fore, Theme.S(8));
            string pick = newer ? "update" : "change";
            var group = new List<Choice>();
            AddChoice(group, T("change"), T("change_desc"), pick == "change", () => pick = "change");
            AddChoice(group, newer ? F("update_to", Paths.VersionText) : T("repair"), T(newer ? "update_desc" : "repair_desc"), pick == "update",
                      () => pick = newer ? "update" : "repair");
            AddChoice(group, T("remove"), T("remove_desc"), false, () => pick = "remove");

            showReport = true;
            BarLink(T("open_app"), OpenApp);
            BarLink(T("open_folder"), OpenLogFolder);
            Nav(null, T("next"), () =>
            {
                if (pick == "change") { opts = Installer.Current(); ShowPage(() => CustomizePage("change")); }
                else if (pick == "remove") ShowPage(RemovePage);
                else RunInstall(Installer.Current(), pick);
            }, T("close"));
        }

        void OpenApp()
        {
            try { Installer.StartApp(true); } catch (Exception e) { Log.Write("Open app failed: " + e.Message); }
            Close();
        }

        void OpenLogFolder()
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Paths.DataDir + "\"") { UseShellExecute = true }); }
            catch (Exception e) { Log.Write("Open log folder failed: " + e.Message); }
        }

        // ---------- 5. install ----------

        void RunSteps(string titleKey, List<Step> steps, Action<Exception> finished)
        {
            working = true;
            ProgressLine bar = null;
            // A thin progress bar, below it every step with a check. Each line keeps room for one detail line,
            // so the list doesn't jump; it scrolls to the step that is running.
            ShowPage(() =>
            {
                Header(T(titleKey), T(titleKey + "_sub"));
                bar = new ProgressLine();
                Controls.Add(bar);
                bar.SetBounds(cx, y, cw, Theme.S(4));
                y = bar.Bottom + Theme.S(16);
                runList = new RowList();
                Controls.Add(runList);
                runList.SetBounds(cx, y, cw, ContentBottom - y);
                foreach (var s in steps) s.Row = runList.Add(Mark.Pending, T(s.Key), " ", false);
                y = runList.Bottom;
                Nav(() => { }, T("next"), () => { }, T("cancel"));
                foreach (var c in barRight.Concat(barLeft)) c.Enabled = false;
            });
            var list = runList;
            Action<Step, Mark, string> set = (st, m, d) => list.Set(st.Row, m, T(st.Key), string.IsNullOrEmpty(d) ? " " : d);
            var ui = SynchronizationContext.Current;
            new Thread(() =>
            {
                Exception error = null;
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    float done = (float)i / steps.Count;
                    ui.Send(_ => { set(step, Mark.Busy, ""); bar.Value = done + 0.3f / steps.Count; }, null);
                    if (!dataDeleted) Log.Write("Setup step: " + step.Key);
                    try
                    {
                        string detail = step.Run(sub => ui.Post(_ => set(step, Mark.Busy, sub + " …"), null)) ?? "";
                        bool note = detail.StartsWith("!");
                        if (note) detail = detail.Substring(1);
                        float now = (float)(i + 1) / steps.Count;
                        ui.Send(_ => { set(step, note ? Mark.Warn : Mark.Ok, detail); bar.Value = now; }, null);
                    }
                    catch (Exception e)
                    {
                        error = e;
                        if (!dataDeleted) Log.Write("Setup step " + step.Key + " failed: " + e);
                        ui.Send(_ => set(step, Mark.Bad, e.Message), null);
                        break;
                    }
                }
                ui.Post(_ =>
                {
                    working = false;
                    finished(error);
                }, null);
            }) { IsBackground = true }.Start();
        }

        // The red sentence goes under the step list (which gets shorter), "Report a problem" and "Close" into the footer.
        void FailedButtons(string context)
        {
            var p = new Para(T("failed")) { TextFont = Theme.Font(10, true), Color = Theme.Bad };
            Controls.Add(p);
            p.SetBounds(cx, 0, cw, 10);
            p.Fit();
            runList.Height = Math.Max(Theme.S(60), runList.Height - p.Height - Theme.S(12));
            p.Top = runList.Bottom + Theme.S(12);
            y = p.Bottom;
            ClearBar();
            BarBtn(T("report"), true, () => Online.ReportProblem(context));
            BarBtn(T("close"), false, () => Close(), true);
            FitPage();
            var bad = runList.Items.LastOrDefault(i => i.Mark == Mark.Bad);
            if (bad != null) runList.Reveal(bad);
        }

        void RunInstall(InstallOptions o, string runMode)
        {
            bool before = Installer.IsInstalled;
            bool wasEnabled = before && Settings.Load().Enabled;
            string problem = null;
            IcueState after = null;
            var steps = new List<Step>
            {
                new Step("step_stop_app", sub => { Installer.StopApp(); return ""; }),
                new Step("step_backup", sub =>
                {
                    if (!File.Exists(Paths.SettingsFile)) return "";   // first install: nothing to back up
                    return Path.GetFileName(Backups.Save(Paths.SettingsFile, "settings"));
                }),
                new Step("step_copy", sub => { Installer.CopySelf(); return Paths.InstalledExe; }),
                new Step("step_links", sub => Installer.SetShortcuts(o)),
                new Step("step_autostart", sub => { Installer.SetAutostart(o.Autostart); return T(o.Autostart ? "on" : "off"); }),
                new Step("step_apps", sub => { Installer.WriteUninstallEntry(); return ""; }),
                new Step("step_fix", sub =>
                {
                    var s = Settings.Load();
                    s.Enabled = o.EnableFix;
                    s.Percent = o.Percent;
                    if (langPicked) s.Lang = CapellixQuiet.Text.Lang;
                    s.Save();
                    var now = Icue.Read();
                    if (!now.PumpFound) return "!" + T("row_pump_missing");
                    if (o.EnableFix) now = Icue.Apply(o.Percent, runMode, sub);
                    else if (wasEnabled) now = Icue.Apply(now.Factory, runMode + ", switched off", sub);
                    else return T("wh_fix_off");
                    return F("row_value_detail", now.Percent, now.Factory);
                }),
                new Step("step_start_app", sub => { Installer.StartApp(false); return ""; }),
                new Step("step_verify", sub =>
                {
                    for (int i = 0; i < 50 && !Installer.AppRunning(); i++) Thread.Sleep(200);
                    after = Icue.Read();
                    var issues = new List<string>();
                    if (!Installer.AppRunning()) issues.Add("app not running");
                    if (!File.Exists(Paths.InstalledExe)) issues.Add("exe missing");
                    using (var k = Registry.CurrentUser.OpenSubKey(Paths.UninstallKey)) if (k == null) issues.Add("Apps entry missing");
                    if (o.EnableFix && after.PumpFound && after.Percent != o.Percent) issues.Add("Quiet = " + after.Percent + " %");
                    if (issues.Count == 0) { Log.Write("Setup verified: app running, Quiet " + after.Percent + " %."); return ""; }
                    problem = string.Join(", ", issues);
                    Log.Write("Setup check found: " + problem);
                    return "!" + problem;
                }),
            };
            RunSteps("working", steps, error =>
            {
                if (error != null) { FailedButtons("Setup (" + runMode + ") failed: " + error.Message); return; }
                Log.Write("Setup (" + runMode + ") finished" + (before ? " (was installed)" : "") + ".");
                ShowPage(() => DonePage(o, after, problem));
            });
        }

        // ---------- 6. finish ----------

        void DonePage(InstallOptions o, IcueState after, string problem)
        {
            Side();
            int pct = after != null ? after.Percent : -1;
            if (problem == null)
            {
                AddHero(Mark.Ok, T("running"));
                if (after != null && after.PumpFound) AddRow(Mark.Ok, after.PumpName, F("row_value_detail", after.Percent, after.Factory));
                y += Theme.S(8);
                AddPara(o.EnableFix ? F("done_detail", pct) : F("done_detail_off", pct), Theme.Font(10, false), Theme.Fore, Theme.S(8));
            }
            else
            {
                AddHero(Mark.Warn, T("running"));
                AddPara(F("done_check_failed", problem), Theme.Font(10, false), Theme.Warn, Theme.S(8));
            }
            AddHint(T("warning_text"));
            AddHint(T("done_later"));
            y += Theme.S(6);
            var open = AddTick(cx, cw, T("open_app"), null, true, on => { });
            reportContext = problem != null ? "Setup check: " + problem : "";
            showReport = true;
            Nav(null, T("finish"), () => { if (open.On) OpenApp(); else Close(); }, null);
        }

        // ---------- remove ----------

        void RemovePage()
        {
            int orig = Installer.OriginalPercent(state);
            Header(T("remove"), T("remove_sub"));
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(5));
            var lines = new List<string>();
            if (state.PumpFound) lines.Add(orig > 0 ? F("rm_value", orig) : F("rm_value_keep", state.Percent));
            lines.Add(T("rm_files"));
            AddBullets(lines);
            y += Theme.S(14);
            AddTick(cx, cw, T("delete_settings"), Paths.DataDir, deleteData, on => deleteData = on);
            if (state.PumpFound && orig > 0 && orig != state.Percent) AddBottomNote(T("icue_note_remove"));
            Nav(mode == "remove" ? null : (Action)(() => ShowPage(MaintenancePage)), T("remove"), RunRemove, T("cancel"));
        }

        void RunRemove()
        {
            bool complete = true;
            bool wipe = deleteData;
            IcueState after = null;
            var steps = new List<Step>
            {
                new Step("step_stop_app", sub => { Installer.StopApp(); return ""; }),
                new Step("step_restore", sub =>
                {
                    var now = Icue.Read();
                    int orig = Installer.OriginalPercent(now);
                    if (!now.PumpFound) return "!" + T("row_pump_missing");
                    if (orig <= 0) return F("rm_value_keep", now.Percent);
                    now = Icue.Apply(orig, "remove", sub);
                    return F("row_value_detail", now.Percent, now.Factory);
                }),
                new Step("step_unregister", sub => { Installer.Unregister(); return ""; }),
                new Step("step_files", sub =>
                {
                    complete = Installer.RemoveFiles();
                    after = Icue.Read();
                    Log.Write("App removed" + (complete ? "." : ", some files are deleted on next start."));
                    return complete ? "" : "!" + T("reboot_note");
                }),
            };
            if (wipe) steps.Add(new Step("step_data", sub => { dataDeleted = true; Installer.RemoveData(); return Paths.DataDir; }));
            RunSteps("removing", steps, error =>
            {
                if (error != null) { FailedButtons("Remove failed: " + error.Message); return; }
                ShowPage(() =>
                {
                    Side();
                    AddHero(Mark.Ok, T("removed"));
                    AddPara(F("removed_detail", after != null && after.PumpFound ? after.Percent : state.Percent), Theme.Font(10, false), Theme.Fore, Theme.S(8));
                    if (!wipe) AddPara(F("removed_kept", Paths.DataDir), Theme.Font(9, false), Theme.Muted, Theme.S(8));
                    if (!complete) AddPara(T("reboot_note"), Theme.Font(9, false), Theme.Warn, Theme.S(8));
                    Nav(null, T("finish"), () => Close(), null);
                });
            });
        }
    }
}
