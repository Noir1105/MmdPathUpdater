using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The small pictures on buttons. They come from the symbol font that ships with
    /// Windows 10 and 11, so nothing has to be bundled with the program. On an older
    /// Windows without that font the buttons simply show their words alone.
    /// </summary>
    internal static class Icons
    {
        public const string AddFiles = "\uE8E5";       // a document being opened
        public const string AddFolder = "\uE8F4";      // a folder with a plus
        public const string Remove = "\uE738";         // a minus
        public const string Reload = "\uE72C";         // a circular arrow
        public const string History = "\uE81C";        // a clock with an arrow
        public const string Locate = "\uE707";         // a map pin
        public const string Search = "\uE721";         // a magnifying glass
        public const string SearchFolder = "\uE838";   // an open folder
        public const string Clear = "\uE894";          // a cross
        public const string Preview = "\uE7B3";        // an eye
        public const string Save = "\uE74E";           // a disk
        public const string Cancel = "\uE711";         // a cross
        public const string Copy = "\uE8C8";           // two sheets
        public const string Delete = "\uE74D";         // a bin
        public const string Undo = "\uE7A7";           // an arrow turning back
        public const string List = "\uE8FD";           // a list
        public const string Accept = "\uE73E";         // a tick
        public const string Browse = "\uE8DA";         // a folder being opened
        public const string Add = "\uE710";            // a plus
        public const string Edit = "\uE70F";           // a pencil
        public const string Web = "\uE774";            // a globe
        public const string Update = "\uE895";         // two arrows chasing each other

        private static readonly string[] Fonts = { "Segoe Fluent Icons", "Segoe MDL2 Assets" };
        private static string _fontName;
        private static bool _looked;

        /// <summary>The symbol font on this PC, or null when there is none.</summary>
        public static string FontName
        {
            get
            {
                if (_looked) return _fontName;
                _looked = true;

                foreach (string name in Fonts)
                {
                    try
                    {
                        using (var font = new Font(name, 10f))
                        {
                            // Windows quietly hands back another font when the one asked for is not installed.
                            if (!string.Equals(font.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                            _fontName = name;
                            break;
                        }
                    }
                    catch (ArgumentException)
                    {
                        // not installed, or not usable: try the next
                    }
                }

                return _fontName;
            }
        }

        /// <summary>One symbol as a picture of the given size. Null when the symbol font is not there.</summary>
        /// <param name="gap">Empty room added to the right, so that words placed after the picture do not touch it.</param>
        public static Bitmap Glyph(string glyph, Color color, int size, int gap = 0)
        {
            if (FontName == null || string.IsNullOrEmpty(glyph) || size <= 0) return null;

            var picture = new Bitmap(size + Math.Max(0, gap), size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            using (var font = new Font(FontName, size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = (format.FormatFlags | StringFormatFlags.NoClip | StringFormatFlags.NoWrap)
                                     & ~StringFormatFlags.LineLimit;

                // Centred in a box three times the picture's size. In a box of exactly the picture's
                // size the symbol is dropped altogether whenever its line is a fraction of a dot
                // taller than the box, which happens at some sizes (displays set above 100%).
                g.DrawString(glyph, font, brush, new RectangleF(-size, -size, 3 * size, 3 * size), format);
            }

            return picture;
        }
    }

    /// <summary>The marks that show a state at a glance. Each differs in shape as well as colour.</summary>
    internal enum Mark
    {
        None,

        /// <summary>Red disc with a cross: MMD will not find this.</summary>
        Missing,

        /// <summary>Green disc with a tick: done.</summary>
        Fixed,

        /// <summary>Amber disc with a question mark: the user has to choose.</summary>
        Choose,

        /// <summary>Orange triangle with an exclamation mark: something needs attention.</summary>
        Problem,

        /// <summary>A plain grey tick: nothing to do.</summary>
        Ok,

        /// <summary>A grey ring with a question mark: cannot tell.</summary>
        Unknown,

        /// <summary>A grey dash: switched off.</summary>
        Off,

        /// <summary>Blue disc with an "i": for your information.</summary>
        Info
    }

    internal static class Marks
    {
        private static readonly Color Red = Color.FromArgb(196, 43, 28);
        private static readonly Color Green = Color.FromArgb(16, 124, 16);
        private static readonly Color Amber = Color.FromArgb(178, 106, 0);
        private static readonly Color Orange = Color.FromArgb(200, 60, 0);
        private static readonly Color Grey = Color.FromArgb(110, 110, 110);
        private static readonly Color Blue = Color.FromArgb(15, 108, 189);

        private static readonly Dictionary<long, Bitmap> Cache = new Dictionary<long, Bitmap>();

        public static Mark For(PathRow row)
        {
            switch (row.Status)
            {
                case RowStatus.Ok: return Mark.Ok;
                case RowStatus.Missing: return Mark.Missing;
                case RowStatus.Fixed: return row.Problem == null ? Mark.Fixed : Mark.Problem; // fixed, but with a warning
                case RowStatus.NeedsChoice: return Mark.Choose;
                case RowStatus.Unknown: return Mark.Unknown;
                case RowStatus.Problem: return Mark.Problem;
                default: return Mark.Off;
            }
        }

        public static Mark For(Formats.ProjectFile project, ProjectTally tally)
        {
            if (!project.CanBeChanged) return Mark.Problem;
            if (tally.Missing > 0) return Mark.Missing;
            return tally.Fixed > 0 ? Mark.Fixed : Mark.Ok;
        }

        public static Mark For(IO.CreditProject file)
        {
            if (file.State != IO.CreditState.Ready) return Mark.Problem;
            if (file.NotFound.Count > 0) return Mark.Missing;
            if (file.NotChecked.Count > 0) return Mark.Unknown;
            return file.Moves.Count > 0 ? Mark.Fixed : Mark.Ok;
        }

        public static Mark For(Severity level)
            => level == Severity.Error ? Mark.Missing : level == Severity.Warning ? Mark.Problem : Mark.Info;

        /// <summary>A mark as a picture; made once for each size and kept.</summary>
        public static Bitmap Image(Mark mark, int size, bool onHighlight = false)
        {
            long key = ((long)mark << 40) | ((long)size << 8) | (onHighlight ? 1L : 0L);
            lock (Cache)
            {
                if (Cache.TryGetValue(key, out Bitmap ready)) return ready;

                var picture = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(picture)) Draw(g, new Rectangle(0, 0, size, size), mark, onHighlight);
                Cache[key] = picture;
                return picture;
            }
        }

        /// <param name="onHighlight">True on a selected row, where grey would be hard to see.</param>
        public static void Draw(Graphics g, Rectangle box, Mark mark, bool onHighlight = false)
        {
            if (mark == Mark.None || box.Width < 4) return;

            SmoothingMode before = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = box.Width;
            Color plain = onHighlight ? SystemColors.HighlightText : Grey;

            switch (mark)
            {
                case Mark.Missing:
                    Disc(g, box, Red);
                    Lines(g, box, Color.White, 0.14f, new[] { P(0.32f, 0.32f), P(0.68f, 0.68f) }, new[] { P(0.68f, 0.32f), P(0.32f, 0.68f) });
                    break;
                case Mark.Fixed:
                    Disc(g, box, Green);
                    Lines(g, box, Color.White, 0.14f, new[] { P(0.27f, 0.52f), P(0.43f, 0.68f), P(0.73f, 0.35f) });
                    break;
                case Mark.Choose:
                    Disc(g, box, Amber);
                    Letter(g, box, "?", Color.White, 0.74f);
                    break;
                case Mark.Unknown:
                    using (var pen = new Pen(plain, Math.Max(1f, s * 0.09f)))
                        g.DrawEllipse(pen, box.X + s * 0.07f, box.Y + s * 0.07f, s * 0.86f - 1, s * 0.86f - 1);
                    Letter(g, box, "?", plain, 0.62f);
                    break;
                case Mark.Problem:
                    using (var brush = new SolidBrush(Orange))
                        g.FillPolygon(brush, new[] { At(box, 0.5f, 0.05f), At(box, 0.98f, 0.93f), At(box, 0.02f, 0.93f) });
                    Lines(g, box, Color.White, 0.13f, new[] { P(0.5f, 0.38f), P(0.5f, 0.62f) });
                    Dot(g, box, Color.White, 0.5f, 0.79f, 0.075f);
                    break;
                case Mark.Info:
                    Disc(g, box, Blue);
                    Dot(g, box, Color.White, 0.5f, 0.29f, 0.08f);
                    Lines(g, box, Color.White, 0.13f, new[] { P(0.5f, 0.47f), P(0.5f, 0.74f) });
                    break;
                case Mark.Ok:
                    Lines(g, box, plain, 0.12f, new[] { P(0.22f, 0.53f), P(0.41f, 0.72f), P(0.78f, 0.30f) });
                    break;
                case Mark.Off:
                    Lines(g, box, plain, 0.12f, new[] { P(0.28f, 0.5f), P(0.72f, 0.5f) });
                    break;
            }

            g.SmoothingMode = before;
        }

        private static PointF P(float x, float y) => new PointF(x, y);

        private static PointF At(Rectangle box, float x, float y) => new PointF(box.X + x * box.Width, box.Y + y * box.Height);

        private static void Disc(Graphics g, Rectangle box, Color color)
        {
            using (var brush = new SolidBrush(color)) g.FillEllipse(brush, box.X, box.Y, box.Width - 1, box.Height - 1);
        }

        private static void Dot(Graphics g, Rectangle box, Color color, float x, float y, float radius)
        {
            float r = radius * box.Width;
            PointF centre = At(box, x, y);
            using (var brush = new SolidBrush(color)) g.FillEllipse(brush, centre.X - r, centre.Y - r, 2 * r, 2 * r);
        }

        private static void Lines(Graphics g, Rectangle box, Color color, float width, params PointF[][] strokes)
        {
            using (var pen = new Pen(color, Math.Max(1.2f, width * box.Width)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                foreach (PointF[] stroke in strokes)
                {
                    var points = new PointF[stroke.Length];
                    for (int i = 0; i < stroke.Length; i++) points[i] = At(box, stroke[i].X, stroke[i].Y);
                    g.DrawLines(pen, points);
                }
            }
        }

        /// <summary>Draws one letter exactly in the middle of the box, whatever the font's own spacing is.</summary>
        private static void Letter(Graphics g, Rectangle box, string letter, Color color, float size)
        {
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                path.AddString(letter, Ui.Font.FontFamily, (int)FontStyle.Bold, box.Height * size, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF bounds = path.GetBounds();
                using (var move = new Matrix())
                {
                    move.Translate(box.X + (box.Width - bounds.Width) / 2f - bounds.X - 0.5f,
                                   box.Y + (box.Height - bounds.Height) / 2f - bounds.Y - 0.5f);
                    path.Transform(move);
                }

                g.FillPath(brush, path);
            }
        }
    }
}
