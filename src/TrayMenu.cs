using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CapellixQuiet
{
    // The tray menu in the shared Hendrik4K look (Pi Relay, DesktopBubbles), in this app's dark colours with the
    // yellow accent: version line on top, plain entries, red "Quit" with a door at the foot, Windows 11 round corners.
    static class TrayMenu
    {
        public static readonly Color Surface = Color.FromArgb(27, 28, 32), Hover = Color.FromArgb(46, 48, 56), Line = Theme.Line,
            Ink = Theme.Fore, Muted = Theme.Muted, Danger = Theme.Bad, Green = Theme.Ok, Amber = Theme.Accent;

        public static int Width { get { return Theme.S(280); } }
        public static int RowH { get { return Theme.S(32); } }
        public static int EdgeH { get { return Theme.S(42); } }

        public static ContextMenuStrip Create()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new Renderer(), ShowImageMargin = false, ShowCheckMargin = false,
                BackColor = Surface, ForeColor = Ink, Font = Theme.Font(9.5f, false), Padding = Padding.Empty
            };
            menu.HandleCreated += delegate { Round(menu.Handle); };
            return menu;
        }

        public static ToolStripMenuItem Item(string text, EventHandler click)
        {
            return new ToolStripMenuItem(text, null, click) { ForeColor = Ink, AutoSize = false, Size = new Size(Width, RowH) };
        }

        // "Quit" at the foot: door symbol, divider on its top edge; on hover the letters tremble.
        public static ToolStripMenuItem Exit(string text, EventHandler click)
        {
            var item = new ToolStripMenuItem(text, null, click) { ForeColor = Danger, AutoSize = false, Size = new Size(Width, EdgeH) };
            item.Tag = new LetterMotion(item, LetterMotion.Style.Shake);
            return item;
        }

        // Breathing room between the groups; the dividers belong to the version line and to "Quit".
        public static ToolStripSeparator Spacer() { return new ToolStripSeparator { AutoSize = false, Size = new Size(Width, Theme.S(6)) }; }

        // Everything is drawn inside the part of the item the dropdown really shows.
        public static int VisibleWidth(ToolStripItem item)
        {
            var owner = item.Owner;
            return owner == null ? item.Width : Math.Max(40, Math.Min(item.Width, owner.ClientSize.Width - item.Bounds.Left - 1));
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        static void Round(IntPtr handle) { try { int round = 2; DwmSetWindowAttribute(handle, 33, ref round, 4); } catch { } }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // A door frame open to the right with an arrow walking out of it.
        static void Door(Graphics g, RectangleF r)
        {
            float u = r.Width / 16f, mid = r.Y + r.Height / 2f;
            using (var pen = new Pen(Danger, 1.6f * u) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLines(pen, new[] { new PointF(r.X + 9 * u, r.Y + u), new PointF(r.X + 2 * u, r.Y + u), new PointF(r.X + 2 * u, r.Bottom - u), new PointF(r.X + 9 * u, r.Bottom - u) });
                g.DrawLine(pen, r.X + 6 * u, mid, r.Right - u, mid);
                g.DrawLines(pen, new[] { new PointF(r.Right - 4 * u, mid - 3 * u), new PointF(r.Right - u, mid), new PointF(r.Right - 4 * u, mid + 3 * u) });
            }
        }

        sealed class Renderer : ToolStripProfessionalRenderer
        {
            public Renderer() : base(new Colors()) { RoundedEdges = false; }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Surface); }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int w = VisibleWidth(e.Item);
                if (e.Item.Tag is LetterMotion)
                {
                    using (var pen = new Pen(Line)) g.DrawLine(pen, Theme.S(12), 0, w - Theme.S(12), 0);
                    int s = Theme.S(16);
                    Door(g, new RectangleF(Theme.S(18), (e.Item.Height - s) / 2 + 1, s, s));
                    return;
                }
                if (e.Item.Selected && e.Item.Enabled)
                    using (var path = RoundRect(new Rectangle(Theme.S(6), 1, w - Theme.S(12), e.Item.Height - 2), Theme.S(7)))
                    using (var fill = new SolidBrush(Hover))
                        g.FillPath(fill, path);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var motion = e.Item.Tag as LetterMotion;
                if (motion != null)
                {
                    e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    motion.Draw(e.Graphics, e.Item.Text ?? "", e.Item.Font, e.Item.ForeColor,
                        new RectangleF(Theme.S(42), 1, VisibleWidth(e.Item) - Theme.S(58), e.Item.Height - 1));
                    return;
                }
                e.TextColor = e.Item.Enabled ? e.Item.ForeColor : Color.FromArgb(110, 114, 122);
                e.TextRectangle = new Rectangle(Theme.S(16), 0, VisibleWidth(e.Item) - Theme.S(32), e.Item.Height);
                e.TextFormat = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                base.OnRenderItemText(e);
            }
        }

        sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color MenuBorder { get { return Line; } }
            public override Color MenuItemBorder { get { return Color.Transparent; } }
            public override Color MenuItemSelected { get { return Hover; } }
            public override Color ImageMarginGradientBegin { get { return Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Surface; } }
            public override Color ImageMarginGradientEnd { get { return Surface; } }
        }
    }

    // The version line: logo, name and version. A click checks for updates and the menu stays open. Fixed size,
    // so the menu never jumps: text changes slide (old out to the left, new in from the right), "up to date" glows
    // green once, a newer version shows a download button on the right; only that button installs it.
    sealed class VersionItem : ToolStripMenuItem
    {
        string text = "", oldText = "";
        Color color = TrayMenu.Muted, oldColor = TrayMenu.Muted;
        readonly Stopwatch slide = new Stopwatch(), glow = new Stopwatch();
        readonly Timer frame = new Timer { Interval = 16 };
        readonly LetterMotion dance;
        public Image Logo;
        public bool ShowUpdate { get; private set; }
        public event Action UpdateClicked;
        const double OutMs = 170, InMs = 230, GlowMs = 1100;
        public static int SlideMs { get { return (int)(OutMs + InMs); } }

        public VersionItem()
        {
            AutoSize = false;
            Size = new Size(TrayMenu.Width, Theme.S(46));
            dance = new LetterMotion(this, LetterMotion.Style.Dance);
            frame.Tick += delegate { if (!Animating) frame.Stop(); Invalidate(); };
        }

        bool Animating
        {
            get
            {
                return (slide.IsRunning && slide.Elapsed.TotalMilliseconds < OutMs + InMs) ||
                       (glow.IsRunning && glow.Elapsed.TotalMilliseconds < GlowMs);
            }
        }

        public string Current { get { return text; } }

        // Right away, no motion (when the menu opens).
        public void Set(string value, Color tint, bool update)
        {
            text = value; color = tint; ShowUpdate = update;
            slide.Reset(); glow.Reset();
            Invalidate();
        }

        public void SlideTo(string value, Color tint, bool update)
        {
            if (value == text && tint == color && update == ShowUpdate) return;
            oldText = text; oldColor = color;
            text = value; color = tint; ShowUpdate = update;
            slide.Restart();
            frame.Start();
        }

        public void Glow() { glow.Restart(); frame.Start(); }

        Rectangle UpdateButton
        {
            get { int s = Theme.S(28); return new Rectangle(TrayMenu.VisibleWidth(this) - Theme.S(12) - s, (Height - 1 - s) / 2, s, s); }
        }

        // Only a left click on the button installs; a click on the text only checks again. WinForms raises Click
        // before MouseUp, so where the press landed is noted on MouseDown and decided in OnClick.
        bool pressOnButton;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            pressOnButton = ShowUpdate && e.Button == MouseButtons.Left && UpdateButton.Contains(e.Location);
            base.OnMouseDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (pressOnButton)
            {
                pressOnButton = false;
                var h = UpdateClicked;
                if (h != null) h();
                return;
            }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(TrayMenu.Surface);
            int w = TrayMenu.VisibleWidth(this);
            using (var pen = new Pen(TrayMenu.Line)) g.DrawLine(pen, Theme.S(12), Height - 1, w - Theme.S(12), Height - 1);

            int ls = Theme.S(24);
            if (Logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Logo, new Rectangle(Theme.S(14), (Height - 1 - ls) / 2, ls, ls));
            }
            int x = Theme.S(48);
            var area = new Rectangle(x, 0, w - x - (ShowUpdate ? Theme.S(52) : Theme.S(16)), Height - 1);
            var state = g.Save();
            g.SetClip(area);
            double ms = slide.IsRunning ? slide.Elapsed.TotalMilliseconds : double.MaxValue;
            float shift = Theme.S(26);
            if (ms < OutMs) { double t = Ease(ms / OutMs); Draw(g, oldText, oldColor, area, -shift * t, 1 - t); }
            else { double t = ms < OutMs + InMs ? Ease((ms - OutMs) / InMs) : 1; Draw(g, text, Glowing(color), area, shift * (1 - t), t); }
            g.Restore(state);

            if (ShowUpdate)
            {
                var b = UpdateButton;
                using (var path = TrayMenu.RoundRect(b, Theme.S(9)))
                using (var fill = new SolidBrush(Color.FromArgb(60, TrayMenu.Amber)))
                    g.FillPath(fill, path);
                TextRenderer.DrawText(g, "", IconFont(), b, TrayMenu.Amber,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        // Download glyph: Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10 (same code point).
        static Font iconFont;
        static Font IconFont()
        {
            if (iconFont != null) return iconFont;
            var fluent = new Font("Segoe Fluent Icons", 11f);
            if (fluent.Name == "Segoe Fluent Icons") return iconFont = fluent;
            fluent.Dispose();
            return iconFont = new Font("Segoe MDL2 Assets", 11f);
        }

        Color Glowing(Color tint)
        {
            if (!glow.IsRunning) return tint;
            double u = glow.Elapsed.TotalMilliseconds / GlowMs;
            if (u >= 1) return tint;
            double k = Math.Sin(u * Math.PI); k *= k;
            var to = TrayMenu.Green;
            return Color.FromArgb((int)(tint.R + (to.R - tint.R) * k), (int)(tint.G + (to.G - tint.G) * k), (int)(tint.B + (to.B - tint.B) * k));
        }

        void Draw(Graphics g, string value, Color tint, Rectangle area, double dx, double alpha)
        {
            var c = Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, alpha))), tint);
            dance.Draw(g, value, Font, c, new RectangleF(area.X + (float)dx, area.Y, area.Width, area.Height));
        }

        static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return 1 - Math.Pow(1 - t, 3); }

        protected override void Dispose(bool disposing) { if (disposing) frame.Dispose(); base.Dispose(disposing); }
    }
}
