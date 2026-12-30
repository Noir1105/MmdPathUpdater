using System;
using System.Drawing;
using System.Windows.Forms;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The look shared by every screen: one font, one set of spacings, and buttons
    /// that carry a small picture next to their words. Sizes are written for a
    /// normal (100%) display and enlarged here for displays set to 125%, 150%...
    /// </summary>
    internal static class Ui
    {
        private static float _scale;
        private static Font _font;
        private static Font _bold;

        /// <summary>How much larger than normal this display shows things: 1.0, 1.25, 1.5...</summary>
        public static float Scale
        {
            get
            {
                if (_scale <= 0)
                {
                    using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) _scale = Math.Max(1f, screen.DpiX / 96f);
                }

                return _scale;
            }
        }

        /// <summary>For the tests: pretend the display is set to another size (1.0, 1.25, 1.5...). 0 goes back to the real one.</summary>
        internal static void UseScale(float scale) => _scale = scale;

        /// <summary>A size written for a normal display, as it should be on this one.</summary>
        public static int Px(int atNormalSize) => (int)Math.Round(atNormalSize * Scale);

        /// <summary>The font Windows itself uses for its messages, so the program looks at home in every language.</summary>
        public static Font Font => _font ?? (_font = SystemFonts.MessageBoxFont);

        public static Font Bold => _bold ?? (_bold = new Font(Font, FontStyle.Bold));

        /// <summary>The space between neighbouring controls.</summary>
        public static int Gap => Px(6);

        /// <summary>The space between the picture on a button and its words.</summary>
        public static int IconGap => Px(5);

        /// <summary>The space between a window's edge and its contents.</summary>
        public static int Edge => Px(10);

        /// <summary>Grey for hints and secondary text; readable on the window background.</summary>
        public static Color Quiet => SystemInformation.HighContrast ? SystemColors.ControlText : Color.FromArgb(96, 96, 96);

        /// <summary>
        /// A button with an optional picture before its words. The picture is only an
        /// aid: the words are always there, so nothing depends on recognising it.
        /// </summary>
        public static Button Button(string glyph = null, bool important = false)
        {
            var button = new Button
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(Px(80), Px(28)),
                Padding = new Padding(Px(6), 0, Px(6), 0),
                Margin = new Padding(0, 0, Gap, 0),
                UseVisualStyleBackColor = true,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                ImageAlign = ContentAlignment.MiddleCenter,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = important ? Bold : Font
            };

            Image picture = glyph == null ? null : Icons.Glyph(glyph, SystemColors.ControlText, Px(16), IconGap);
            if (picture != null) button.Image = picture;
            return button;
        }

        /// <summary>The width a button needs for its picture and its words on one line.</summary>
        public static int WidthFor(ButtonBase button)
        {
            int words = TextRenderer.MeasureText(button.Text ?? "", button.Font).Width;
            int picture = button.Image == null ? 0 : button.Image.Width;
            return words + picture + button.Padding.Horizontal + Px(14); // the last part is the button's own border
        }

        public static Label Label(bool bold = false, bool quiet = false)
        {
            return new Label
            {
                AutoSize = true,
                Font = bold ? Bold : Font,
                ForeColor = quiet ? Quiet : SystemColors.ControlText,
                Margin = new Padding(0, 0, Gap, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
        }

        /// <summary>A row of controls that sizes itself to what it holds.</summary>
        public static FlowLayoutPanel Row(bool rightToLeft = false)
        {
            return new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
        }

        /// <summary>A grid of cells for laying out controls; rows and columns are added by the caller.</summary>
        public static TableLayoutPanel Table(int columns, int rows)
        {
            var table = new TableLayoutPanel
            {
                ColumnCount = columns,
                RowCount = rows,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            return table;
        }

        /// <summary>Centres a control vertically in a row of taller ones.</summary>
        public static T Middle<T>(T control) where T : Control
        {
            control.Anchor = AnchorStyles.Left;
            return control;
        }

        /// <summary>Tooltips that stay long enough to be read.</summary>
        public static ToolTip Tips()
        {
            return new ToolTip { AutoPopDelay = 20000, InitialDelay = 500, ReshowDelay = 200, ShowAlways = true };
        }

        /// <summary>Text for a tooltip, wrapped so that a long sentence does not become one very wide line.</summary>
        public static string Wrap(string text, int width = 70)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";

            var result = new System.Text.StringBuilder();
            foreach (string paragraph in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (result.Length > 0) result.Append(Environment.NewLine);
                int column = 0;
                foreach (string word in paragraph.Split(' '))
                {
                    int length = Width(word);
                    if (column > 0 && column + 1 + length > width)
                    {
                        result.Append(Environment.NewLine);
                        column = 0;
                    }

                    if (column > 0)
                    {
                        result.Append(' ');
                        column++;
                    }

                    // A long run without blanks (Chinese text, a long location) is cut where the line is full.
                    foreach (char letter in word)
                    {
                        int w = letter > 0x2E7F ? 2 : 1;
                        if (column > 0 && column + w > width && length > width)
                        {
                            result.Append(Environment.NewLine);
                            column = 0;
                        }

                        result.Append(letter);
                        column += w;
                    }
                }
            }

            return result.ToString();
        }

        /// <summary>How wide a text is, counting a Chinese or Japanese character as two.</summary>
        private static int Width(string text)
        {
            int width = 0;
            foreach (char letter in text) width += letter > 0x2E7F ? 2 : 1;
            return width;
        }
    }
}
