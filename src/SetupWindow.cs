using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CapellixQuiet
{
    // Big mark with a title, for the done pages.
    class Hero : DrawnControl
    {
        public Mark Mark;
        public string Title = "";
        public Hero() { Height = Theme.S(52); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            Art.DrawMark(g, new RectangleF(0, Theme.S(4), Theme.S(40), Theme.S(40)), Mark, 0);
            TextRenderer.DrawText(g, Title, Theme.Font(17, true), new Point(Theme.S(54), Theme.S(9)), Theme.Fore, TextFormatFlags.NoPadding);
        }
    }

    // One readable step on the progress page. Run gets a callback for sub-steps and returns a detail line.
    // A detail starting with "!" marks the step as a note (yellow) instead of a plain check.
    class Step
    {
        public string Key;
        public Func<Action<string>, string> Run;
        public StatusRow Row;
        public Step(string key, Func<Action<string>, string> run) { Key = key; Run = run; }
    }

    // The guided setup: check, choose (quick or customize), run, confirm. Started again it offers change, repair/update, remove.
    class SetupWindow : Form
    {
        readonly Header header = new Header();
        readonly string mode;          // null = normal start, "remove", "update", "setup"
        IcueState state;
        InstallOptions opts;
        Action page;
        bool working, langPicked, dataDeleted;
        int y;

        int W { get { return Theme.S(540); } }
        int Pad { get { return Theme.S(24); } }
        int Inner { get { return W - 2 * Pad; } }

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
            Icon = Art.MakeIcon(32, true);
            Controls.Add(header);
            header.SetBounds(Pad, Pad, Inner, Theme.S(64));
            header.Flags.Picked += lang =>
            {
                langPicked = true;
                CapellixQuiet.Text.Set(lang);
                header.Invalidate(); header.Flags.Invalidate();
                if (!working && page != null) ShowPage(page);
            };
            FormClosing += (s, e) => { if (working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

            state = Icue.Read();
            Log.Write("Setup " + Paths.VersionText + " started" + (mode != null ? " (" + mode + ")" : "") + " from " + Paths.Self);

            if (mode == "remove") ShowPage(RemovePage);
            else if (mode == "update") RunInstall(Installer.Current(), "update");
            else if (Installer.IsInstalled) ShowPage(MaintenancePage);
            else { opts = FreshOptions(); ShowPage(CheckPage); }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        InstallOptions FreshOptions()
        {
            var o = new InstallOptions();
            // Someone who already did the forum fix by hand keeps the value they chose.
            if (state.PumpFound && state.Percent != state.Factory && Settings.Levels.Contains(state.Percent)) o.Percent = state.Percent;
            return o;
        }

        // ---------- page building ----------

        void ShowPage(Action p)
        {
            page = p;
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList())
                if (c != header) { Controls.Remove(c); c.Dispose(); }
            y = header.Bottom + Theme.S(18);
            p();
            ClientSize = new Size(W, y + Pad - Theme.S(8));
            ResumeLayout();
            header.Invalidate();
        }

        Para AddPara(string text, Font font, Color color, int gapAfter)
        {
            var p = new Para(text) { TextFont = font, Color = color };
            Controls.Add(p);
            p.SetBounds(Pad, y, Inner, 10);
            p.Fit();
            y = p.Bottom + gapAfter;
            return p;
        }

        Para AddTitle(string text) { return AddPara(text, Theme.Font(13, true), Theme.Fore, Theme.S(12)); }

        StatusRow AddRow(Mark m, string title, string detail)
        {
            var r = new StatusRow();
            Controls.Add(r);
            r.SetBounds(Pad, y, Inner, 10);
            r.Set(m, title, detail);
            y = r.Bottom + Theme.S(8);
            return r;
        }

        Hero AddHero(Mark m, string title)
        {
            var h = new Hero { Mark = m, Title = title };
            Controls.Add(h);
            h.SetBounds(Pad, y, Inner, Theme.S(52));
            y = h.Bottom + Theme.S(8);
            return h;
        }

        Btn AddBig(string text, string sub, bool primary, EventHandler click)
        {
            var b = new Btn(text, primary) { Sub = sub };
            Controls.Add(b);
            b.SetBounds(Pad, y, Inner, Theme.S(sub == null ? 44 : 60));
            b.Click += click;
            y = b.Bottom + Theme.S(10);
            return b;
        }

        // Buttons in one row, right-aligned; the first is the primary one.
        void AddButtons(params Tuple<string, bool, EventHandler>[] buttons)
        {
            y += Theme.S(6);
            int x = W - Pad, h = Theme.S(40);
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                var b = new Btn(buttons[i].Item1, buttons[i].Item2);
                int w = Math.Max(Theme.S(110), TextRenderer.MeasureText(b.Text, Theme.Font(10, true)).Width + Theme.S(36));
                x -= w;
                Controls.Add(b);
                b.SetBounds(x, y, w, h);
                b.Click += buttons[i].Item3;
                x -= Theme.S(10);
            }
            y += h + Theme.S(8);
        }

        static Tuple<string, bool, EventHandler> B(string text, bool primary, EventHandler click)
        {
            return Tuple.Create(text, primary, click);
        }

        Switch AddOption(string label, string hint, bool on, Action<bool> changed)
        {
            var sw = new Switch { On = on };
            Controls.Add(sw);
            sw.Location = new Point(Pad, y);
            var p = new Para(label) { TextFont = Theme.Font(10, true), Color = Theme.Fore, Cursor = Cursors.Hand };
            Controls.Add(p);
            int left = Pad + sw.Width + Theme.S(12);
            p.SetBounds(left, y + Theme.S(4), W - Pad - left, 10);
            p.Fit();
            int bottom = Math.Max(sw.Bottom, p.Bottom);
            if (hint != null)
            {
                var h = new Para(hint) { TextFont = Theme.Font(9, false) };
                Controls.Add(h);
                h.SetBounds(left, p.Bottom + Theme.S(2), p.Width, 10);
                h.Fit();
                bottom = Math.Max(bottom, h.Bottom);
            }
            sw.Toggled += delegate { changed(sw.On); };
            p.Click += delegate { sw.On = !sw.On; changed(sw.On); };
            y = bottom + Theme.S(14);
            return sw;
        }

        // ---------- 1. check ----------

        void CheckRows()
        {
            var os = Environment.OSVersion.Version;
            AddRow(os.Major >= 10 ? Mark.Ok : Mark.Warn, T("chk_windows"), os.ToString());
            if (!state.Installed) AddRow(Mark.Bad, T("row_icue"), T("row_icue_missing"));
            else AddRow(Mark.Ok, T("row_icue"), F(state.Running ? "row_icue_ok" : "row_icue_off", state.Version));
            if (!state.PumpFound) { AddRow(Mark.Bad, T("row_pump"), T("row_pump_missing")); return; }
            AddRow(Mark.Ok, T("row_pump"), F("row_pump_ok", state.PumpName));
            string v = state.Percent != state.Factory ? F("chk_value_mod", state.Percent, state.Factory) : F("chk_value_factory", state.Percent);
            if (state.ReadOnly) v += " " + T("chk_readonly");
            AddRow(state.ReadOnly ? Mark.Warn : Mark.Ok, T("chk_value"), v);
            if (!state.PumpUsesQuiet.HasValue) AddRow(Mark.Warn, T("row_assign"), T("row_assign_unknown"));
            else if (state.PumpUsesQuiet.Value) AddRow(Mark.Ok, T("row_assign"), state.ActiveProfile.Length > 0 ? F("row_assign_ok", state.ActiveProfile) : "");
            else AddRow(Mark.Warn, T("row_assign"), T("row_assign_no"));
        }

        List<string> WhatHappens(InstallOptions o)
        {
            var list = new List<string> { T("wh_copy") };
            if (o.StartMenu) list.Add(T("wh_startmenu"));
            if (o.Autostart) list.Add(T("wh_autostart"));
            list.Add(T("wh_apps"));
            if (!o.EnableFix) list.Add(T("wh_fix_off"));
            else list.Add(F(state.Percent == o.Percent ? "wh_fix_same" : "wh_fix", o.Percent));
            return list;
        }

        void CheckPage()
        {
            AddTitle(T("setup_title"));
            CheckRows();
            AddRow(Mark.Warn, T("warning"), T("warning_text"));
            y += Theme.S(6);
            if (!state.Installed || !state.PumpFound)
            {
                AddPara(T(!state.Installed ? "blocked_icue" : "blocked_pump"), Theme.Font(10, true), Theme.Bad, Theme.S(8));
                AddButtons(B(T("close"), false, delegate { Close(); }));
                return;
            }
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(4));
            foreach (string line in WhatHappens(opts)) AddPara("•  " + line, Theme.Font(9.5f, false), Theme.Muted, Theme.S(2));
            y += Theme.S(14);
            AddBig(T("quick"), null, true, delegate { RunInstall(opts, "install"); });
            AddBig(T("customize"), null, false, delegate { ShowPage(() => CustomizePage("install")); });
        }

        // ---------- 2. customize (also "Change") ----------

        void CustomizePage(string runMode)
        {
            AddTitle(runMode == "change" ? T("change") : T("customize"));
            Segments level = null;
            AddOption(T("opt_fix"), null, opts.EnableFix, on => { opts.EnableFix = on; if (level != null) level.Enabled = on; });
            AddPara(T("level"), Theme.Font(9.5f, true), Theme.Fore, Theme.S(6));
            level = new Segments(Settings.Levels) { Value = opts.Percent, Enabled = opts.EnableFix };
            Controls.Add(level);
            level.SetBounds(Pad, y, Inner, Theme.S(34));
            level.Changed += delegate { opts.Percent = level.Value; };
            y = level.Bottom + Theme.S(6);
            AddPara(F("level_hint", state.Factory), Theme.Font(8.5f, false), Theme.Muted, Theme.S(16));
            AddOption(T("opt_autostart"), T("opt_autostart_hint"), opts.Autostart, on => opts.Autostart = on);
            AddOption(T("opt_startmenu"), null, opts.StartMenu, on => opts.StartMenu = on);
            AddButtons(
                B(T(runMode == "change" ? "btn_apply" : "btn_setup"), true, delegate { RunInstall(opts, runMode); }),
                B(T("back"), false, delegate { ShowPage(runMode == "change" ? (Action)MaintenancePage : CheckPage); }));
        }

        // ---------- 5. later: change, repair/update, remove ----------

        void MaintenancePage()
        {
            var installed = Installer.InstalledVersion;
            AddTitle(T("maint_title"));
            AddPara(F("maint_detail", installed != null ? Paths.Format(installed) : "?"), Theme.Font(9.5f, false), Theme.Muted, Theme.S(16));
            bool newer = installed != null && Paths.Version > installed;
            AddBig(T("change"), T("change_desc"), false, delegate { opts = Installer.Current(); ShowPage(() => CustomizePage("change")); });
            if (newer) AddBig(F("update_to", Paths.VersionText), T("update_desc"), true, delegate { RunInstall(Installer.Current(), "update"); });
            else AddBig(T("repair"), T("repair_desc"), false, delegate { RunInstall(Installer.Current(), "repair"); });
            AddBig(T("remove"), T("remove_desc"), false, delegate { ShowPage(RemovePage); });
            AddButtons(B(T("close"), false, delegate { Close(); }));
        }

        // ---------- 3. run ----------

        void RunSteps(string titleKey, List<Step> steps, Action<Exception> finished)
        {
            working = true;
            ShowPage(() =>
            {
                AddTitle(T(titleKey));
                foreach (var s in steps) s.Row = AddRow(Mark.Pending, T(s.Key), "");
            });
            var ui = SynchronizationContext.Current;
            new Thread(() =>
            {
                Exception error = null;
                foreach (var s in steps)
                {
                    var step = s;
                    ui.Send(_ => step.Row.Set(Mark.Busy, T(step.Key), ""), null);
                    if (!dataDeleted) Log.Write("Setup step: " + step.Key);
                    try
                    {
                        string detail = step.Run(sub => ui.Post(_ => step.Row.Set(Mark.Busy, T(step.Key), sub + " …"), null)) ?? "";
                        bool note = detail.StartsWith("!");
                        if (note) detail = detail.Substring(1);
                        ui.Send(_ => step.Row.Set(note ? Mark.Warn : Mark.Ok, T(step.Key), detail), null);
                    }
                    catch (Exception e)
                    {
                        error = e;
                        if (!dataDeleted) Log.Write("Setup step " + step.Key + " failed: " + e);
                        ui.Send(_ => step.Row.Set(Mark.Bad, T(step.Key), e.Message), null);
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

        void FailedButtons(string context)
        {
            y += Theme.S(4);
            AddPara(T("failed"), Theme.Font(10, true), Theme.Bad, Theme.S(4));
            AddButtons(B(T("report"), true, delegate { Online.ReportProblem(context); }), B(T("close"), false, delegate { Close(); }));
            ClientSize = new Size(W, y + Pad - Theme.S(8));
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
                    if (!File.Exists(Paths.SettingsFile)) return "–";
                    return Path.GetFileName(Backups.Save(Paths.SettingsFile, "settings"));
                }),
                new Step("step_copy", sub => { Installer.CopySelf(); return Paths.InstalledExe; }),
                new Step("step_startmenu", sub => { Installer.SetStartMenu(o.StartMenu); return T(o.StartMenu ? "on" : "off"); }),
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

        // ---------- 4. confirm ----------

        void DonePage(InstallOptions o, IcueState after, string problem)
        {
            int pct = after != null ? after.Percent : -1;
            if (problem == null)
            {
                AddHero(Mark.Ok, T("running"));
                AddPara(o.EnableFix ? F("done_detail", pct) : F("done_detail_off", pct), Theme.Font(10, false), Theme.Fore, Theme.S(8));
            }
            else
            {
                AddHero(Mark.Warn, T("running"));
                AddPara(F("done_check_failed", problem), Theme.Font(10, false), Theme.Warn, Theme.S(8));
            }
            AddPara(T("warning_text"), Theme.Font(9, false), Theme.Muted, Theme.S(8));
            AddButtons(
                B(T("open_app"), true, delegate { try { Installer.StartApp(true); } catch (Exception e) { Log.Write("Open app failed: " + e.Message); } Close(); }),
                B(T("report"), false, delegate { Online.ReportProblem(problem != null ? "Setup check: " + problem : ""); }),
                B(T("finish"), false, delegate { Close(); }));
        }

        // ---------- remove ----------

        bool deleteData;

        void RemovePage()
        {
            int orig = Installer.OriginalPercent(state);
            AddTitle(T("remove"));
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(4));
            if (state.PumpFound)
                AddPara("•  " + (orig > 0 ? F("rm_value", orig) : F("rm_value_keep", state.Percent)), Theme.Font(9.5f, false), Theme.Muted, Theme.S(2));
            AddPara("•  " + T("rm_files"), Theme.Font(9.5f, false), Theme.Muted, Theme.S(16));
            AddOption(T("delete_settings"), Paths.DataDir, deleteData, on => deleteData = on);
            AddButtons(
                B(T("remove"), true, delegate { RunRemove(); }),
                B(mode == "remove" ? T("close") : T("back"), false, delegate { if (mode == "remove") Close(); else ShowPage(MaintenancePage); }));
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
                    AddHero(Mark.Ok, T("removed"));
                    AddPara(F("removed_detail", after != null && after.PumpFound ? after.Percent : state.Percent), Theme.Font(10, false), Theme.Fore, Theme.S(6));
                    if (!wipe) AddPara(F("removed_kept", Paths.DataDir), Theme.Font(9, false), Theme.Muted, Theme.S(6));
                    if (!complete) AddPara(T("reboot_note"), Theme.Font(9, false), Theme.Warn, Theme.S(6));
                    AddButtons(B(T("close"), true, delegate { Close(); }));
                });
            });
        }
    }
}
