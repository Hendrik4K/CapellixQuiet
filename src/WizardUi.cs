using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The setup's look: a Windows 11 wizard like Inno Setup 6, the same as the IcueAuraBridge setup (v1.2.1).
// Light or dark like Windows, blue Windows accent. The app window keeps its own dark/yellow look (Ui.cs);
// these classes live in their own namespace so the setup can use the same short names.
namespace CapellixQuiet.Wizard
{
    // Windows 11 wizard look (like an Inno Setup 6 wizard): light or dark like Windows itself, blue Windows accent.
    // No vendor logos, fonts or product pictures.
    static class Theme
    {
        public static bool Dark;
        public static Color Bg, Header, Footer, Line, Card, CardHi, CardLine, Input, Fore, Muted, Accent, AccentHi, OnAccent,
                            Ok, Warn, Bad, SideTop, SideBottom;

        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        // Segoe UI Variable on Windows 11, plain Segoe UI on Windows 10.
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static string text, textBold, display;
        public static Font Font(float size, bool bold) { return Get(bold ? textBold : text, size); }
        public static Font Display(float size) { return Get(display, size); }
        static Font Get(string family, float size)
        {
            string key = family + "|" + size;
            Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
            return f;
        }

        // force: "dark" or "light" (--theme), otherwise the Windows setting for apps.
        public static void Init(string force)
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
            var names = new HashSet<string>(System.Drawing.FontFamily.Families.Select(f => f.Name));
            bool variable = names.Contains("Segoe UI Variable Text") && names.Contains("Segoe UI Variable Text Semibold");
            text = variable ? "Segoe UI Variable Text" : "Segoe UI";
            textBold = variable ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
            display = names.Contains("Segoe UI Variable Display Semib") ? "Segoe UI Variable Display Semib" : textBold;

            Dark = force == "dark" || (force != "light" && AppsDark());
            Func<int, Color> c = rgb => Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            if (Dark)
            {
                Bg = c(0x272727); Header = c(0x2b2b2b); Footer = c(0x202020); Line = c(0x3a3a3a);
                Card = c(0x373737); CardHi = c(0x3f3f3f); CardLine = c(0x454545); Input = c(0x1c1c1c);
                Fore = c(0xffffff); Muted = c(0xa6a6a6); Accent = c(0x4cc2ff); AccentHi = c(0x62cdff); OnAccent = c(0x000000);
                Ok = c(0x6ccb5f); Warn = c(0xfce100); Bad = c(0xff99a4);
                SideTop = c(0x1d1a10); SideBottom = c(0x0e0e0e);
            }
            else
            {
                Bg = c(0xfbfbfb); Header = c(0xffffff); Footer = c(0xf3f3f3); Line = c(0xe5e5e5);
                Card = c(0xfdfdfd); CardHi = c(0xf3f3f3); CardLine = c(0xd0d0d0); Input = c(0xffffff);
                Fore = c(0x1b1b1b); Muted = c(0x5f5f5f); Accent = c(0x005fb8); AccentHi = c(0x196ebf); OnAccent = c(0xffffff);
                Ok = c(0x0f7b0f); Warn = c(0x9d5d00); Bad = c(0xc42b1c);
                SideTop = c(0xfff6d6); SideBottom = c(0xf0f0f0);
            }
        }

        static bool AppsDark()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k != null && k.GetValue("AppsUseLightTheme") is int && (int)k.GetValue("AppsUseLightTheme") == 0;
            }
            catch { return false; }
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static void DarkTitle(Form f)
        {
            try { int on = Dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch { }
        }

        public static int TextHeight(string text, Font font, int width)
        {
            return TextRenderer.MeasureText(text ?? "", font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
        }
    }

    // Pictures: the app logo, drawn status marks, flags (the flags and the logo come from the app's Art).
    static class WArt
    {
        public static Icon MakeIcon(int size) { return CapellixQuiet.Art.MakeIcon(size, true); }

        static Bitmap logo;
        public static void DrawLogo(Graphics g, Rectangle r)
        {
            if (logo == null) logo = CapellixQuiet.Art.AppIcon(256, true);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(logo, r);
        }

        public static void Flag(Graphics g, Rectangle r, string lang) { CapellixQuiet.Art.Flag(g, r, lang); }

        public static void DrawMark(Graphics g, RectangleF r, Mark m, float spin)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (m == Mark.None) return;
            if (m == Mark.Pending)
            {
                using (var pen = new Pen(Theme.Line, Math.Max(1.5f, r.Width / 10))) g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                return;
            }
            if (m == Mark.Busy)
            {
                using (var pen = new Pen(Theme.Accent, Math.Max(2f, r.Width / 8)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4, spin, 270);
                return;
            }
            Color c = m == Mark.Ok ? Theme.Ok : m == Mark.Warn ? Theme.Warn : Theme.Bad;
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            using (var pen = new Pen(Theme.Bg, Math.Max(1.8f, r.Width / 8)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float x = r.X, y = r.Y, w = r.Width;
                if (m == Mark.Ok) g.DrawLines(pen, new[] { new PointF(x + w * .28f, y + w * .52f), new PointF(x + w * .44f, y + w * .68f), new PointF(x + w * .73f, y + w * .35f) });
                else if (m == Mark.Warn)
                {
                    g.DrawLine(pen, x + w / 2, y + w * .26f, x + w / 2, y + w * .58f);
                    g.DrawLine(pen, x + w / 2, y + w * .74f, x + w / 2, y + w * .75f);
                }
                else
                {
                    g.DrawLine(pen, x + w * .33f, y + w * .33f, x + w * .67f, y + w * .67f);
                    g.DrawLine(pen, x + w * .67f, y + w * .33f, x + w * .33f, y + w * .67f);
                }
            }
        }
    }

    // Base for owner-drawn controls. They paint their own BackColor, which they take from the window
    // unless set (the controls in the footer get the footer colour).
    class DrawnControl : Control
    {
        protected bool hover, down;
        public DrawnControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            ForeColor = Theme.Fore;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected Color ParentBack { get { return BackColor; } }
    }

    class Btn : DrawnControl
    {
        public bool Primary;
        public Btn(string text, bool primary)
        {
            Text = text; Primary = primary; TabStop = true;
            Height = Theme.S(30);
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
            base.OnKeyUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool on = Enabled && Primary;
            Color fill = !Enabled ? Theme.Footer
                : Primary ? (hover && !down ? Theme.AccentHi : Theme.Accent) : (hover ? Theme.CardHi : Theme.Card);
            Color text = !Enabled ? Theme.Muted : Primary ? Theme.OnAccent : Theme.Fore;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(4)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (!on) using (var pen = new Pen(Enabled ? Theme.CardLine : Theme.Line)) g.DrawPath(pen, p);
                if (Focused && ShowFocusCues) using (var pen = new Pen(Theme.Fore, Theme.S(1.5f)))
                    using (var ring = Theme.Round(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), Theme.S(3))) g.DrawPath(pen, ring);
            }
            TextRenderer.DrawText(g, Text, Theme.Font(9.5f, false), ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Windows 11 check box with a label and an optional muted hint line below it.
    class Tick : DrawnControl
    {
        bool on;
        public string Hint;
        public event Action<bool> Toggled;
        public Tick(string label, string hint, bool on) { Text = label; Hint = hint; this.on = on; TabStop = true; }

        public bool On { get { return on; } set { on = value; Invalidate(); } }
        static int Box { get { return Theme.S(18); } }
        static int TextLeft { get { return Theme.S(28); } }

        public void Fit()
        {
            int w = Math.Max(10, Width - TextLeft);
            int h = Theme.TextHeight(Text, Theme.Font(10, false), w);
            if (!string.IsNullOrEmpty(Hint)) h += Theme.S(2) + Theme.TextHeight(Hint, Theme.Font(9, false), w);
            Height = Math.Max(Box + Theme.S(2), h + Theme.S(2));
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            On = !On;
            var h = Toggled; if (h != null) h(on);
        }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, Theme.S(1) + 0.5f, Box - 1, Box - 1);
            using (var p = Theme.Round(r, Theme.S(4)))
            {
                if (on)
                {
                    using (var b = new SolidBrush(!Enabled ? Theme.CardLine : hover ? Theme.AccentHi : Theme.Accent)) g.FillPath(b, p);
                    float x = r.X, y = r.Y, w = r.Width;
                    using (var pen = new Pen(Theme.OnAccent, Theme.S(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, new[] { new PointF(x + w * .26f, y + w * .52f), new PointF(x + w * .43f, y + w * .68f), new PointF(x + w * .75f, y + w * .34f) });
                }
                else
                {
                    using (var b = new SolidBrush(hover ? Theme.CardHi : Theme.Input)) g.FillPath(b, p);
                    using (var pen = new Pen(Enabled ? Theme.Muted : Theme.CardLine)) g.DrawPath(pen, p);
                }
                if (Focused && ShowFocusCues) using (var pen = new Pen(Theme.Fore)) g.DrawRectangle(pen, -0f, 0f, Box, Box + Theme.S(2));
            }
            int w2 = Width - TextLeft;
            int th = Theme.TextHeight(Text, Theme.Font(10, false), w2);
            TextRenderer.DrawText(g, Text, Theme.Font(10, false), new Rectangle(TextLeft, Theme.S(1), w2, th), Enabled ? Theme.Fore : Theme.Muted,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(Hint))
                TextRenderer.DrawText(g, Hint, Theme.Font(9, false), new Rectangle(TextLeft, Theme.S(3) + th, w2, Height), Theme.Muted,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // Windows 11 radio button with a title and a muted description. Choices with the same Group exclude each other.
    class Choice : DrawnControl
    {
        bool selected;
        public string Desc;
        public List<Choice> Group;
        public event EventHandler Picked;
        public Choice(string title, string desc) { Text = title; Desc = desc; TabStop = true; }

        public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
        static int Dot { get { return Theme.S(20); } }
        static int TextLeft { get { return Theme.S(30); } }

        public void Fit()
        {
            int w = Math.Max(10, Width - TextLeft);
            int h = Theme.TextHeight(Text, Theme.Font(10, true), w);
            if (!string.IsNullOrEmpty(Desc)) h += Theme.S(2) + Theme.TextHeight(Desc, Theme.Font(9, false), w);
            Height = Math.Max(Dot + Theme.S(2), h + Theme.S(4));
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Group != null) foreach (var c in Group) c.Selected = c == this;
            else Selected = true;
            var h = Picked; if (h != null) h(this, EventArgs.Empty);
        }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Dot - 1, Dot - 1);
            if (selected)
            {
                using (var b = new SolidBrush(hover ? Theme.AccentHi : Theme.Accent)) g.FillEllipse(b, r);
                float d = r.Width * (hover ? 0.5f : 0.42f);
                using (var b = new SolidBrush(Theme.OnAccent)) g.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
            }
            else
            {
                using (var b = new SolidBrush(hover ? Theme.CardHi : Theme.Input)) g.FillEllipse(b, r);
                using (var pen = new Pen(Theme.Muted)) g.DrawEllipse(pen, r);
            }
            if (Focused && ShowFocusCues) using (var pen = new Pen(Theme.Fore)) g.DrawEllipse(pen, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
            int w = Width - TextLeft;
            int th = Theme.TextHeight(Text, Theme.Font(10, true), w);
            TextRenderer.DrawText(g, Text, Theme.Font(10, true), new Rectangle(TextLeft, Theme.S(1), w, th), Theme.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(Desc))
                TextRenderer.DrawText(g, Desc, Theme.Font(9, false), new Rectangle(TextLeft, Theme.S(3) + th, w, Height), Theme.Muted,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // White (or dark grey) band at the top of the inner wizard pages: title, an indented sentence, the logo on the right.
    class HeaderBand : DrawnControl
    {
        public string Title = "", Sub = "";
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Header);
            int logo = Theme.S(44), right = Width - Theme.S(18) - logo;
            WArt.DrawLogo(g, new Rectangle(right, (Height - logo) / 2, logo, logo));
            int x = Theme.S(28), w = right - x - Theme.S(12);
            var tf = Theme.Font(10, true);
            int th = Theme.TextHeight(Title, tf, w), sh = Theme.TextHeight(Sub, Theme.Font(9.5f, false), w - Theme.S(14));
            int y = (Height - th - Theme.S(4) - sh) / 2;
            TextRenderer.DrawText(g, Title, tf, new Rectangle(x, y, w, th), Theme.Fore, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Sub, Theme.Font(9.5f, false), new Rectangle(x + Theme.S(14), y + th + Theme.S(4), w - Theme.S(14), sh),
                Theme.Dark ? Color.FromArgb(200, 200, 200) : Color.FromArgb(68, 68, 68), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    // The picture column on the welcome and finish pages: a soft warm gradient with the big logo.
    class SidePanel : DrawnControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height + 1), Theme.SideTop, Theme.SideBottom, 70f)) g.FillRectangle(b, ClientRectangle);
            int s = Theme.S(112);
            WArt.DrawLogo(g, new Rectangle((Width - s) / 2, (Height - s) / 2 - Theme.S(10), s, s));
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }

    // Thin Windows 11 progress bar.
    class ProgressLine : DrawnControl
    {
        float value;
        public float Value { get { return value; } set { this.value = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
        public ProgressLine() { Height = Theme.S(4); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r = Height / 2f;
            using (var p = Theme.Round(new RectangleF(0, Height / 2f - 0.5f, Width, 1), 0.5f))
            using (var b = new SolidBrush(Theme.Muted)) g.FillPath(b, p);
            if (value > 0)
                using (var p = Theme.Round(new RectangleF(0, 0, Math.Max(Height, Width * value), Height), r))
                using (var b = new SolidBrush(Theme.Accent)) g.FillPath(b, p);
        }
    }

    // One check line: mark, title, a sentence. Height follows the text.
    class StatusRow : DrawnControl
    {
        public Mark Mark;
        public string Title = "", Detail = "";
        float spin;
        readonly Timer spinner = new Timer { Interval = 30 };
        public StatusRow() { spinner.Tick += delegate { spin = (spin + 12) % 360; Invalidate(); }; }

        public void Set(Mark mark, string title, string detail)
        {
            Mark = mark; Title = title ?? ""; Detail = detail ?? "";
            if (mark == Mark.Busy) spinner.Start(); else spinner.Stop();
            Fit(); Invalidate();
        }

        int TextLeft { get { return Theme.S(32); } }
        public void Fit()
        {
            int w = Math.Max(10, Width - TextLeft);
            int h = Theme.TextHeight(Title, Theme.Font(10, true), w);
            if (Detail.Length > 0) h += Theme.S(2) + Theme.TextHeight(Detail, Theme.Font(9, false), w);
            Height = Math.Max(Theme.S(24), h + Theme.S(8));
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            WArt.DrawMark(g, new RectangleF(Theme.S(2), Theme.S(3), Theme.S(18), Theme.S(18)), Mark, spin);
            int w = Width - TextLeft;
            int th = Theme.TextHeight(Title, Theme.Font(10, true), w);
            TextRenderer.DrawText(g, Title, Theme.Font(10, true), new Rectangle(TextLeft, Theme.S(2), w, th), Mark == Mark.Pending ? Theme.Muted : Theme.Fore,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (Detail.Length > 0)
                TextRenderer.DrawText(g, Detail, Theme.Font(9, false), new Rectangle(TextLeft, Theme.S(4) + th, w, Height), Theme.Muted,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // Wrapping text block.
    class Para : DrawnControl
    {
        public Font TextFont = Theme.Font(9.5f, false);
        public Color Color = Theme.Muted;
        public Para(string text) { Text = text; }
        public void Fit() { Height = Theme.TextHeight(Text, TextFont, Math.Max(10, Width)) + Theme.S(2); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(ParentBack);
            TextRenderer.DrawText(e.Graphics, Text, TextFont, ClientRectangle, Color, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // DE/EN flags, top right.
    class Flags : DrawnControl
    {
        public event Action<string> Picked;
        public Flags() { Size = new Size(Theme.S(64), Theme.S(22)); Cursor = Cursors.Hand; }
        Rectangle Box(int i) { int w = Theme.S(27), h = Theme.S(18); return new Rectangle(i * (w + Theme.S(8)) + 1, Theme.S(2), w, h); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            string lang = Box(0).Contains(e.Location) ? "de" : Box(1).Contains(e.Location) ? "en" : null;
            if (lang != null && Picked != null) Picked(lang);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            string[] langs = { "de", "en" };
            for (int i = 0; i < 2; i++)
            {
                var r = Box(i);
                WArt.Flag(g, r, langs[i]);
                bool active = Text_Lang == langs[i];
                if (!active) using (var dim = new SolidBrush(Color.FromArgb(140, ParentBack))) g.FillRectangle(dim, r);
                g.SmoothingMode = SmoothingMode.None;
                using (var pen = new Pen(active ? Theme.Accent : Theme.Line)) g.DrawRectangle(pen, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
            }
        }
        static string Text_Lang { get { return CapellixQuiet.Text.Lang; } }
    }

    // Small square icon button next to the flags: "report" (grey triangle with "!") or "refresh" (round arrow, spins while busy).
    class IconBtn : DrawnControl
    {
        public readonly string Kind;
        float spin;
        readonly Timer spinner = new Timer { Interval = 30 };
        public IconBtn(string kind)
        {
            Kind = kind; Cursor = Cursors.Hand; TabStop = true;
            Size = new Size(Theme.S(28), Theme.S(24));
            spinner.Tick += delegate { spin = (spin + 14) % 360; Invalidate(); };
        }
        public bool Spinning
        {
            get { return spinner.Enabled; }
            set { if (value) spinner.Start(); else { spinner.Stop(); spin = 0; } Invalidate(); }
        }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void Dispose(bool disposing) { if (disposing) spinner.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover || Focused)
                using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(6)))
                using (var b = new SolidBrush(Theme.CardHi)) g.FillPath(b, p);
            float cx = Width / 2f, cy = Height / 2f, s = Theme.S(8);
            if (Kind == "report")
            {
                var tri = new[] { new PointF(cx, cy - s), new PointF(cx + s * 1.1f, cy + s * 0.85f), new PointF(cx - s * 1.1f, cy + s * 0.85f) };
                using (var b = new SolidBrush(hover ? Color.FromArgb(150, 155, 164) : Color.FromArgb(112, 117, 126)))
                using (var pen = new Pen(b, Theme.S(2.5f)) { LineJoin = LineJoin.Round })
                {
                    g.FillPolygon(b, tri);
                    g.DrawPolygon(pen, tri);
                }
                using (var pen = new Pen(Color.White, Theme.S(1.9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx, cy - s * 0.42f, cx, cy + s * 0.22f);
                    g.DrawLine(pen, cx, cy + s * 0.58f, cx, cy + s * 0.6f);
                }
            }
            else
            {
                Color c = hover || Spinning ? Theme.Fore : Theme.Muted;
                float r = s * 0.8f, start = -60 + spin;
                using (var pen = new Pen(c, Theme.S(1.9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, start, 290);
                // arrow head at the end of the arc, pointing along it
                double a = (start + 290) * Math.PI / 180;
                var tip = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
                double t = a + Math.PI / 2;               // direction of travel (clockwise)
                float h = Theme.S(4.5f);
                var p1 = new PointF(tip.X + (float)(Math.Cos(t) * h), tip.Y + (float)(Math.Sin(t) * h));
                var p2 = new PointF(tip.X + (float)(Math.Cos(a) * h * 0.9 - Math.Cos(t) * h * 0.35), tip.Y + (float)(Math.Sin(a) * h * 0.9 - Math.Sin(t) * h * 0.35));
                var p3 = new PointF(tip.X - (float)(Math.Cos(a) * h * 0.9 + Math.Cos(t) * h * 0.35), tip.Y - (float)(Math.Sin(a) * h * 0.9 + Math.Sin(t) * h * 0.35));
                using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { p1, p2, p3 });
            }
        }
    }

    // A list of check lines (mark, title, detail) in a fixed-height box. It scrolls with the mouse wheel and softly fades
    // out at the edge where more lines are hidden. New or busy lines are scrolled into view, so the newest one sits at the bottom.
    class RowList : DrawnControl
    {
#pragma warning disable 0649   // Link/LinkClick: for a "Fix" link under a line, not used by this setup yet
        public class Item
        {
            public Mark Mark;
            public string Title = "", Detail = "", Link;
            public Action LinkClick;
            internal int Top, Height;
        }
#pragma warning restore 0649

        public readonly List<Item> Items = new List<Item>();
        float scroll, target, spin;
        readonly Timer anim = new Timer { Interval = 15 };
        readonly Timer spinner = new Timer { Interval = 30 };

        public RowList()
        {
            TabStop = false;
            anim.Tick += delegate
            {
                scroll += (target - scroll) * 0.2f;
                if (Math.Abs(target - scroll) < 0.5f) { scroll = target; anim.Stop(); }
                Invalidate();
            };
            spinner.Tick += delegate { spin = (spin + 12) % 360; Invalidate(); };
        }

        static Font TitleFont { get { return Theme.Font(10, true); } }
        static Font DetailFont { get { return Theme.Font(9, false); } }
        static int Gap { get { return Theme.S(8); } }
        static int TextLeft { get { return Theme.S(32); } }
        static int Fade { get { return Theme.S(26); } }

        // Height for n lines that each have a one-line detail.
        public static int HeightFor(int n)
        {
            int row = TextRenderer.MeasureText("Ag", TitleFont, Size.Empty, TextFormatFlags.NoPadding).Height + Theme.S(2)
                    + TextRenderer.MeasureText("Ag", DetailFont, Size.Empty, TextFormatFlags.NoPadding).Height + Theme.S(8);
            return n * row + (n - 1) * Gap;
        }

        public Item Add(Mark m, string title, string detail, bool reveal = true)
        {
            var it = new Item();
            Items.Add(it);
            Set(it, m, title, detail, reveal);
            return it;
        }

        public void Set(Item it, Mark m, string title, string detail, bool reveal = true)
        {
            it.Mark = m; it.Title = title ?? ""; it.Detail = detail ?? "";
            Relayout();
            if (reveal) Reveal(it);
            if (Items.Exists(i => i.Mark == Mark.Busy)) spinner.Start(); else spinner.Stop();
            Invalidate();
        }

        int ContentHeight { get { return Items.Count == 0 ? 0 : Items[Items.Count - 1].Top + Items[Items.Count - 1].Height; } }
        float MaxScroll { get { return Math.Max(0, ContentHeight - Height); } }

        void Relayout()
        {
            int w = Math.Max(10, Width - TextLeft), top = 0;
            foreach (var it in Items)
            {
                int h = Theme.TextHeight(it.Title, TitleFont, w);
                if (it.Detail.Length > 0) h += Theme.S(2) + Theme.TextHeight(it.Detail, DetailFont, w);
                if (it.Link != null) h += Theme.S(22);
                it.Top = top; it.Height = Math.Max(Theme.S(24), h + Theme.S(8));
                top += it.Height + Gap;
            }
        }

        // Scrolls just enough to show the line completely (a line below the view ends up at the bottom).
        public void Reveal(Item it)
        {
            float t = target;
            if (it.Top + it.Height > t + Height) t = it.Top + it.Height - Height;
            if (it.Top < t) t = it.Top;
            ScrollTo(t);
        }

        void ScrollTo(float t)
        {
            target = Math.Max(0, Math.Min(MaxScroll, t));
            if (!IsHandleCreated || !Visible) { scroll = target; return; }
            anim.Start();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); ScrollTo(target); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (MaxScroll > 0 && !Focused) Focus(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); ScrollTo(target - e.Delta / 120f * Theme.S(40)); }
        protected override void Dispose(bool disposing) { if (disposing) { anim.Dispose(); spinner.Dispose(); } base.Dispose(disposing); }

        Rectangle LinkRect(Item it)
        {
            int w = TextRenderer.MeasureText(it.Link, DetailFont, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(4);
            return new Rectangle(TextLeft, it.Top + it.Height - Theme.S(8) - Theme.S(20) - (int)scroll, w, Theme.S(20));
        }

        Item LinkAt(Point p) { return Items.Find(i => i.Link != null && LinkRect(i).Contains(p)); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = LinkAt(e.Location) != null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var it = LinkAt(e.Location);
            if (it != null && it.LinkClick != null) it.LinkClick();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            int w = Width - TextLeft, off = (int)Math.Round(scroll);
            Point mouse = PointToClient(MousePosition);
            foreach (var it in Items)
            {
                int y = it.Top - off;
                if (y + it.Height < 0 || y > Height) continue;
                WArt.DrawMark(g, new RectangleF(Theme.S(2), y + Theme.S(3), Theme.S(18), Theme.S(18)), it.Mark, spin);
                int th = Theme.TextHeight(it.Title, TitleFont, w);
                TextRenderer.DrawText(g, it.Title, TitleFont, new Rectangle(TextLeft, y + Theme.S(2), w, th), it.Mark == Mark.Pending ? Theme.Muted : Theme.Fore,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (it.Detail.Length > 0)
                    TextRenderer.DrawText(g, it.Detail, DetailFont, new Rectangle(TextLeft, y + Theme.S(4) + th, w, it.Height), Theme.Muted,
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (it.Link != null)
                {
                    var r = LinkRect(it);
                    bool hot = hover && r.Contains(mouse);
                    using (var f = new Font(DetailFont, hot ? FontStyle.Underline : FontStyle.Regular))
                        TextRenderer.DrawText(g, it.Link, f, new Point(r.X + Theme.S(2), r.Y + Theme.S(3)), hot ? Theme.AccentHi : Theme.Accent, TextFormatFlags.NoPadding);
                }
            }
            // soft edges where more lines are hidden
            g.SmoothingMode = SmoothingMode.None;
            float above = Math.Min(1, scroll / Fade), below = Math.Min(1, (MaxScroll - scroll) / Fade);
            if (above > 0.01f) FadeEdge(g, new Rectangle(0, 0, Width, Fade), above, true);
            if (below > 0.01f) FadeEdge(g, new Rectangle(0, Height - Fade, Width, Fade), below, false);
        }

        void FadeEdge(Graphics g, Rectangle r, float strength, bool top)
        {
            Color solid = Color.FromArgb((int)(255 * strength), ParentBack), clear = Color.FromArgb(0, ParentBack);
            var band = new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2);
            using (var b = new LinearGradientBrush(band, top ? solid : clear, top ? clear : solid, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);
        }
    }

    // Small text link button.
    class LinkBtn : DrawnControl
    {
        public LinkBtn(string text) { Text = text; Cursor = Cursors.Hand; Height = Theme.S(22); TabStop = true; FitWidth(); }
        public void FitWidth() { Width = TextRenderer.MeasureText(Text, Theme.Font(9, false), Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(4); }
        protected override void OnTextChanged(EventArgs e) { FitWidth(); Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(ParentBack);
            var f = hover ? new Font(Theme.Font(9, false), FontStyle.Underline) : Theme.Font(9, false);
            TextRenderer.DrawText(e.Graphics, Text, f, new Point(Theme.S(2), Theme.S(3)), hover ? Theme.AccentHi : Theme.Accent, TextFormatFlags.NoPadding);
            if (hover) f.Dispose();
        }
    }

    // Level slider in the wizard look: drag, click on the track or use the arrow keys. The value stands to the right.
    class Slider : DrawnControl
    {
        int val = 60;
        bool dragging;
        public int Min = Settings.MinPercent, Max = Settings.MaxPercent;
        public event EventHandler Changed;
        public Slider() { Height = Theme.S(28); Cursor = Cursors.Hand; TabStop = true; }

        public int Value { get { return val; } set { val = Clamp(value); Invalidate(); } }
        int Clamp(int v) { return Math.Max(Min, Math.Min(Max, v)); }
        int ValueW { get { return Theme.S(52); } }
        int Knob { get { return Theme.S(20); } }
        RectangleF Track
        {
            get
            {
                float l = Knob / 2f + 1, r = Width - ValueW - Knob / 2f - 1;
                return new RectangleF(l, Height / 2f - Theme.S(2), Math.Max(1, r - l), Theme.S(4));
            }
        }
        float X(int v) { var t = Track; return t.X + t.Width * (v - Min) / (float)(Max - Min); }
        int At(int x) { var t = Track; return Clamp((int)Math.Round(Min + (x - t.X) / t.Width * (Max - Min))); }
        void SetVal(int v)
        {
            v = Clamp(v);
            if (v == val) return;
            val = v; Invalidate();
            var h = Changed; if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left || e.X > Width - ValueW) return;
            Focus();
            dragging = true;
            SetVal(At(e.X));
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (dragging) SetVal(At(e.X)); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            int d = e.KeyCode == Keys.Left || e.KeyCode == Keys.Down ? -1 : e.KeyCode == Keys.Right || e.KeyCode == Keys.Up ? 1 : 0;
            if (d != 0) SetVal(val + d);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        // Windows 11 slider: thin track, accent part up to the knob, round knob with an accent dot.
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var t = Track;
            float x = X(val);
            using (var p = Theme.Round(t, t.Height / 2))
            using (var b = new SolidBrush(Theme.Muted)) g.FillPath(b, p);
            using (var p = Theme.Round(new RectangleF(t.X, t.Y, Math.Max(t.Height, x - t.X), t.Height), t.Height / 2))
            using (var b = new SolidBrush(Enabled ? Theme.Accent : Theme.CardLine)) g.FillPath(b, p);
            var k = new RectangleF(x - Knob / 2f, Height / 2f - Knob / 2f, Knob, Knob);
            using (var b = new SolidBrush(Theme.Dark ? Color.FromArgb(69, 69, 69) : Color.White)) g.FillEllipse(b, k);
            using (var pen = new Pen(Theme.CardLine)) g.DrawEllipse(pen, k);
            float d = Knob * (dragging ? 0.4f : hover ? 0.58f : 0.5f);
            using (var b = new SolidBrush(Enabled ? (hover ? Theme.AccentHi : Theme.Accent) : Theme.Muted))
                g.FillEllipse(b, x - d / 2, Height / 2f - d / 2, d, d);
            if (Focused && ShowFocusCues) using (var pen = new Pen(Theme.Fore)) g.DrawEllipse(pen, k.X - 1, k.Y - 1, k.Width + 2, k.Height + 2);
            TextRenderer.DrawText(g, val + " %", Theme.Font(10, true), new Rectangle(Width - ValueW, 0, ValueW, Height),
                Enabled ? Theme.Fore : Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // Big mark with a title, for the finish pages.
    class Hero : DrawnControl
    {
        public Mark Mark;
        public string Title = "";
        public Hero() { Height = Theme.S(44); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            WArt.DrawMark(g, new RectangleF(0, Theme.S(6), Theme.S(30), Theme.S(30)), Mark, 0);
            TextRenderer.DrawText(g, Title, Theme.Display(18), new Point(Theme.S(42), Theme.S(4)), Theme.Fore, TextFormatFlags.NoPadding);
        }
    }
}
