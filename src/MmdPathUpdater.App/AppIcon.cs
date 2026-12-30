using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The program's own picture, for the title bar and the taskbar: a path from where a
    /// file was (a ring, empty now) to where it is (a full dot), on a teal tile. Nothing
    /// else, so that it can still be read at 16 dots. It is drawn here, in several sizes, so
    /// that the program stays one file and the picture is sharp at every display size.
    ///
    ///   Get() --> draw the picture at 16, 20, 24, 32, 40, 48 and 64 dots
    ///         --> put them together the way Windows keeps icons
    ///         --> Windows picks the size it needs (small for the title bar, large for Alt+Tab)
    ///   anything goes wrong --> the plain Windows program icon; never an error
    ///
    /// The exe file itself shows the same picture in Explorer. Windows reads that one from
    /// app.ico, which is this drawing saved to a file (see docs/DEVELOPING.md).
    /// </summary>
    internal static class AppIcon
    {
        private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64 };
        private static readonly int[] SizesInFile = { 16, 20, 24, 32, 40, 48, 64, 256 };
        private static readonly Color Tile = Color.FromArgb(22, 160, 152);
        private static Icon _icon;

        /// <summary>The icon. Made once and kept for as long as the program runs.</summary>
        public static Icon Get()
        {
            if (_icon != null) return _icon;
            try
            {
                _icon = Build();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is ExternalException || ex is IOException
                                       || ex is InvalidOperationException || ex is OutOfMemoryException)
            {
                _icon = SystemIcons.Application;
            }

            return _icon;
        }

        /// <summary>The picture at one size.</summary>
        internal static Bitmap Picture(int size)
        {
            var picture = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float s = size;

                // The tile.
                using (GraphicsPath tile = Rounded(0.03f * s, 0.03f * s, 0.94f * s, 0.94f * s, 0.22f * s))
                using (var brush = new SolidBrush(Tile))
                    g.FillPath(brush, tile);

                // On a small icon the line is a little heavier, or it would fade away.
                bool small = size <= 24;
                float line = (small ? 0.095f : 0.07f) * s;
                float ring = (small ? 0.115f : 0.1f) * s;
                float dot = 0.14f * s;
                var from = new PointF(0.29f * s, 0.7f * s);
                var to = new PointF(0.7f * s, 0.3f * s);

                using (var pen = new Pen(Color.White, line))
                using (var brush = new SolidBrush(Color.White))
                {
                    g.DrawEllipse(pen, from.X - ring, from.Y - ring, 2 * ring, 2 * ring);       // where it was: empty now
                    g.DrawBezier(pen, from.X + ring, from.Y, 0.64f * s, from.Y, 0.36f * s, to.Y, to.X, to.Y);
                    g.FillEllipse(brush, to.X - dot, to.Y - dot, 2 * dot, 2 * dot);             // where it is now
                }
            }

            return picture;
        }

        private static GraphicsPath Rounded(float x, float y, float width, float height, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + width - d, y, d, d, 270, 90);
            path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
            path.AddArc(x, y + height - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ---- Putting the sizes together ---------------------------------------------------

        private static Icon Build()
        {
            using (var file = new MemoryStream(Contents(Sizes))) return new Icon(file);
        }

        /// <summary>What app.ico holds: the same picture, and a large one for Explorer.</summary>
        internal static byte[] IconFile() => Contents(SizesInFile);

        private static byte[] Contents(int[] sizes)
        {
            var frames = new List<byte[]>();
            foreach (int size in sizes) frames.Add(Frame(size));

            using (var file = new MemoryStream())
            using (var writer = new BinaryWriter(file))
            {
                writer.Write((short)0);
                writer.Write((short)1);                     // "this holds icons"
                writer.Write((short)frames.Count);

                int where = 6 + 16 * frames.Count;
                for (int i = 0; i < frames.Count; i++)
                {
                    writer.Write((byte)sizes[i]);           // width, height; 256 is written as 0
                    writer.Write((byte)sizes[i]);
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((short)1);
                    writer.Write((short)32);                // full colour, with see-through
                    writer.Write(frames[i].Length);
                    writer.Write(where);
                    where += frames[i].Length;
                }

                foreach (byte[] frame in frames) writer.Write(frame);
                writer.Flush();
                return file.ToArray();
            }
        }

        /// <summary>One size of the picture, the way Windows keeps it inside an icon.</summary>
        private static byte[] Frame(int size)
        {
            using (Bitmap picture = Picture(size))
            using (var data = new MemoryStream())
            using (var writer = new BinaryWriter(data))
            {
                if (size > 64)                              // the large one is kept as a .png, which is far smaller
                {
                    picture.Save(data, System.Drawing.Imaging.ImageFormat.Png);
                    return data.ToArray();
                }

                writer.Write(40);
                writer.Write(size);
                writer.Write(size * 2);                     // the picture, and under it the (unused) outline
                writer.Write((short)1);
                writer.Write((short)32);
                for (int i = 0; i < 6; i++) writer.Write(0);

                for (int y = size - 1; y >= 0; y--)         // bottom row first
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color dot = picture.GetPixel(x, y);
                        writer.Write(dot.B);
                        writer.Write(dot.G);
                        writer.Write(dot.R);
                        writer.Write(dot.A);
                    }
                }

                writer.Write(new byte[(size + 31) / 32 * 4 * size]);
                writer.Flush();
                return data.ToArray();
            }
        }
    }
}
