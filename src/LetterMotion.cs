using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CapellixQuiet
{
    // Hover feedback through the letters themselves (same as Pi Relay and DesktopBubbles): "Dance" lets them bob
    // in a wave (the version line), "Shake" makes them tremble ("Quit"). Fades in quickly while hovered, dies down softly.
    sealed class LetterMotion : IDisposable
    {
        public enum Style { Dance, Shake }
        readonly ToolStripItem item;
        readonly Style style;
        readonly Timer timer = new Timer { Interval = 16 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        double level, lastSeconds;
        const double RiseSeconds = .18, FallSeconds = .6;
        const double ShakeStrength = .5;
        const float SwellSize = .07f, SwellStroke = .75f;

        public LetterMotion(ToolStripItem item, Style style)
        {
            this.item = item;
            this.style = style;
            timer.Tick += delegate { Step(); };
            item.MouseEnter += delegate { Wake(); };
            item.MouseLeave += delegate { Wake(); };
            item.Disposed += delegate { Dispose(); };
        }

        void Wake() { lastSeconds = clock.Elapsed.TotalSeconds; timer.Start(); }

        void Step()
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, now - lastSeconds);
            lastSeconds = now;
            level = item.Selected ? Math.Min(1, level + dt / RiseSeconds) : Math.Max(0, level - dt / FallSeconds);
            if (level == 0 && !item.Selected) timer.Stop();
            item.Invalidate();
        }

        // Smoothstep, so the motion settles instead of stopping abruptly.
        double Amplitude { get { return level * level * (3 - 2 * level); } }

        static double Seed(int index, int salt) { return Math.Abs(Math.Sin(index * 12.9898 + salt * 78.233) * 43758.5453) % 1; }

        PointF Offset(int index, double t, float scale)
        {
            double a = Amplitude;
            if (a <= 0) return PointF.Empty;
            if (style == Style.Dance)
                return new PointF((float)(.5 * Math.Sin(t * 5.1 + index * .9) * a * scale), (float)(-2.1 * Math.Sin(t * 8.2 + index * .62) * a * scale));
            double strength = (.55 + .9 * Seed(index, 1)) * ShakeStrength * a * scale;
            double u = (t + Seed(index, 3) * .4) * (.75 + .5 * Seed(index, 2));
            return new PointF((float)((Math.Sin(u * 53 + index * 3.1) * .8 + Math.Sin(u * 79 + index * 1.7) * .45) * strength),
                              (float)((Math.Sin(u * 61 + index * 2.3) * .7 + Math.Sin(u * 97 + index * 4.1) * .35) * strength));
        }

        // Letter positions only change with text, font or size: measured once, not on every 16 ms frame.
        static readonly StringFormat Single = new StringFormat(StringFormat.GenericTypographic)
        { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoClip };
        string measuredText = "";
        Font measuredFont;
        SizeF measuredSize;
        RectangleF[] boxes = new RectangleF[0];

        RectangleF[] Boxes(Graphics g, string text, Font font, SizeF size)
        {
            if (text == measuredText && ReferenceEquals(font, measuredFont) && size == measuredSize) return boxes;
            var found = new RectangleF[text.Length];
            using (var format = new StringFormat(StringFormat.GenericTypographic)
            { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces })
            {
                for (int start = 0; start < text.Length; start += 32)
                {
                    int count = Math.Min(32, text.Length - start);
                    var ranges = new CharacterRange[count];
                    for (int i = 0; i < count; i++) ranges[i] = new CharacterRange(start + i, 1);
                    format.SetMeasurableCharacterRanges(ranges);
                    var regions = g.MeasureCharacterRanges(text, font, new RectangleF(PointF.Empty, size), format);
                    for (int i = 0; i < count; i++) using (var region = regions[i]) found[start + i] = region.GetBounds(g);
                }
            }
            measuredText = text; measuredFont = font; measuredSize = size;
            return boxes = found;
        }

        // Letter by letter at the regular positions plus the offset, as outlines so a letter can swell smoothly.
        public void Draw(Graphics g, string text, Font font, Color color, RectangleF area)
        {
            if (string.IsNullOrEmpty(text)) return;
            double t = clock.Elapsed.TotalSeconds;
            float emPixels = font.SizeInPoints * g.DpiY / 72f, scale = font.GetHeight(g) / 16.9f, a = (float)Amplitude;
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var letters = Boxes(g, text, font, area.Size);
            using (var brush = new SolidBrush(color))
            {
                for (int i = 0; i < letters.Length; i++)
                {
                    var box = letters[i];
                    if (box.Width <= 0 || box.Left > area.Width) continue;
                    box.Offset(area.X, area.Y);
                    var o = Offset(i, t, scale);
                    using (var path = new GraphicsPath())
                    {
                        path.AddString(text[i].ToString(), font.FontFamily, (int)font.Style, emPixels, new PointF(box.Left + o.X, box.Top + o.Y), Single);
                        float swell = a * (.75f + .5f * (float)Seed(i, 5));
                        if (swell > 0)
                        {
                            using (var grow = new Matrix())
                            {
                                float cx = box.Left + box.Width / 2 + o.X, cy = box.Top + box.Height / 2 + o.Y, k = 1 + SwellSize * swell;
                                grow.Translate(cx, cy); grow.Scale(k, k); grow.Translate(-cx, -cy);
                                path.Transform(grow);
                            }
                        }
                        g.FillPath(brush, path);
                        if (swell > 0) using (var pen = new Pen(color, SwellStroke * swell * scale) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                    }
                }
            }
            g.SmoothingMode = smoothing;
        }

        public void Dispose() { timer.Dispose(); }
    }
}
