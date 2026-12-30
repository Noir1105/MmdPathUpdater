using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The lists on every screen are made here, so they look and behave alike: whole
    /// rows are selected, nothing can be typed into them, a tooltip on each column
    /// heading explains it, and long locations are shortened in the middle so that
    /// the file name at the end stays readable.
    /// </summary>
    internal static class Grids
    {
        public static DataGridView New(string name)
        {
            var grid = new DataGridView
            {
                AccessibleName = name,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = SystemInformation.HighContrast ? SystemColors.WindowFrame : Color.FromArgb(232, 232, 232),
                StandardTab = true,            // Tab moves on to the next control instead of the next cell
                ShowCellToolTips = true,
                EditMode = DataGridViewEditMode.EditProgrammatically,
                Font = Ui.Font,
                Margin = Padding.Empty,
                Dock = DockStyle.Fill
            };

            int line = Ui.Font.Height;
            grid.RowTemplate.Height = line + Ui.Px(9);
            grid.ColumnHeadersHeight = line + Ui.Px(12);
            grid.DefaultCellStyle.Padding = new Padding(Ui.Px(2), 0, Ui.Px(2), 0);
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;

            // The headings are drawn plainly, in our own colours. Left to Windows, the heading above
            // the selected row's first cell lights up, which reads as "sorted by this column".
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            DataGridViewCellStyle head = grid.ColumnHeadersDefaultCellStyle;
            head.BackColor = head.SelectionBackColor = SystemColors.Control;
            head.ForeColor = head.SelectionForeColor = SystemColors.ControlText;
            head.Font = Ui.Font;
            head.Padding = new Padding(Ui.Px(2), 0, Ui.Px(2), 0); // its own, or it would take over the rows' padding

            // Drawn off-screen first, so that a long list does not flicker while it is redrawn.
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(grid, true, null);
            return grid;
        }

        /// <param name="width">Width on a normal display. Ignored when <paramref name="fill"/> shares the room left over.</param>
        /// <param name="fill">0 for a fixed width; otherwise this column's share of the room left over.</param>
        public static DataGridViewTextBoxColumn Column(DataGridView grid, string name, int width, int fill = 0, bool number = false)
        {
            var column = new DataGridViewTextBoxColumn
            {
                Name = name,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Resizable = DataGridViewTriState.True,
                MinimumWidth = Ui.Px(40)
            };

            if (fill > 0)
            {
                column.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                column.FillWeight = fill;
                column.MinimumWidth = Ui.Px(Math.Max(60, width));
            }
            else
            {
                column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                column.Width = Ui.Px(width);
                column.Tag = Ui.Px(width); // the width it was designed with; Head may widen it for a long heading
            }

            if (number)
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }

            grid.Columns.Add(column);
            return column;
        }

        /// <summary>
        /// A column of tick boxes. The list itself cannot be typed into, so the screen
        /// that owns it decides what a click on a box does.
        /// </summary>
        public static DataGridViewCheckBoxColumn Tick(DataGridView grid, string name, int width)
        {
            var column = new DataGridViewCheckBoxColumn
            {
                Name = name,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                Resizable = DataGridViewTriState.False,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                MinimumWidth = Ui.Px(36),
                Width = Ui.Px(width),
                Tag = Ui.Px(width),
                ThreeState = false
            };
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns.Add(column);
            return column;
        }

        /// <summary>Sets a column's heading, and a tooltip where there is more to say than the heading itself says.</summary>
        public static void Head(DataGridViewColumn column, string text, string tip = null)
        {
            column.HeaderText = text;
            column.ToolTipText = Ui.Wrap(tip);

            // A heading is never cut short: in another language it may need more room than was planned.
            if (column.Tag is int planned && column.AutoSizeMode == DataGridViewAutoSizeColumnMode.None)
            {
                Font font = column.DataGridView?.Font ?? Ui.Font;
                int needed = TextRenderer.MeasureText(text ?? "", font).Width + Ui.Px(14);
                if (column.SortMode != DataGridViewColumnSortMode.NotSortable) needed += Ui.Px(16); // the little sort arrow
                column.Width = Math.Max(planned, needed);
            }
        }

        private const int EndKept = 150;

        /// <summary>
        /// The beginning and the end of a very long text, which is all of it that ever fits. Windows
        /// takes seconds to work out what to leave out of thousands of characters, each time it
        /// draws them, and an effect file from someone else can hold a location that long.
        /// </summary>
        internal static string Shorten(string text)
        {
            if (text == null || text.Length <= 2 * EndKept + 1) return text;
            int head = char.IsHighSurrogate(text[EndKept - 1]) ? EndKept - 1 : EndKept; // never half a character
            int tail = char.IsLowSurrogate(text[text.Length - EndKept]) ? EndKept - 1 : EndKept;
            return text.Substring(0, head) + "\u2026" + text.Substring(text.Length - tail);
        }

        /// <summary>
        /// Draws a cell that holds a location: when it does not fit, the middle is left
        /// out ("D:\Eff...\ikClut.x") instead of the end, because the end is the file name.
        /// </summary>
        public static void PaintLocation(DataGridViewCellPaintingEventArgs e, string text, Color? colour = null)
        {
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
            if (!string.IsNullOrEmpty(text))
            {
                Rectangle room = Inside(e);
                TextRenderer.DrawText(e.Graphics, Shorten(text), e.CellStyle.Font, room, TextColour(e, colour),
                    TextFormatFlags.PathEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left
                    | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            e.Handled = true;
        }

        /// <summary>
        /// For the tooltip of a cell that <see cref="PaintLocation"/> draws: the whole location when
        /// it is cut short in the list, otherwise nothing, because it can be read there already.
        /// </summary>
        public static string IfCut(DataGridView grid, int column, string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int room = grid.Columns[column].Width - grid.DefaultCellStyle.Padding.Horizontal - Ui.Px(6);
            Size needed = TextRenderer.MeasureText(text, grid.Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            return needed.Width > room ? text : "";
        }

        /// <summary>Draws a cell that starts with a mark, followed by words.</summary>
        public static void PaintMarked(DataGridViewCellPaintingEventArgs e, Mark mark, string text, Font font = null)
        {
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);

            Rectangle room = Inside(e);
            int size = Math.Min(room.Height - Ui.Px(6), Ui.Px(16));
            if (mark != Mark.None && size >= 6 && room.Width > size)
            {
                bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
                e.Graphics.DrawImageUnscaled(Marks.Image(mark, size, selected), room.X, room.Y + (room.Height - size) / 2);
            }

            room.X += size + Ui.Px(6);
            room.Width -= size + Ui.Px(6);
            if (room.Width > 0 && !string.IsNullOrEmpty(text))
            {
                TextRenderer.DrawText(e.Graphics, text, font ?? e.CellStyle.Font, room, TextColour(e, null),
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left
                    | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            e.Handled = true;
        }

        /// <summary>Words in the middle of a list that has nothing in it yet.</summary>
        public static void PaintHint(DataGridView grid, PaintEventArgs e, string hint)
        {
            if (grid.RowCount > 0 || string.IsNullOrEmpty(hint)) return;

            Rectangle room = grid.ClientRectangle;
            int head = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
            room.Y += head;
            room.Height -= head;
            room.Inflate(-Ui.Px(16), -Ui.Px(head == 0 ? 2 : 8));
            if (room.Height < grid.Font.Height || room.Width < Ui.Px(60)) return;

            TextRenderer.DrawText(e.Graphics, hint, grid.Font, room, Ui.Quiet,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        /// <summary>The row the user is on, or -1. When several are selected, the one last clicked.</summary>
        public static int Selected(DataGridView grid)
        {
            if (grid.CurrentCell != null && grid.CurrentCell.Selected) return grid.CurrentCell.RowIndex;
            if (grid.SelectedRows.Count > 0) return grid.SelectedRows[0].Index;
            return grid.CurrentCell == null ? -1 : grid.CurrentCell.RowIndex;
        }

        /// <summary>Puts the user on a row and makes sure it can be seen. -1 selects nothing.</summary>
        public static void Select(DataGridView grid, int row)
        {
            if (row < 0 || row >= grid.RowCount || grid.ColumnCount == 0)
            {
                grid.ClearSelection();
                return;
            }

            if (grid.MultiSelect) grid.ClearSelection(); // or the rows selected so far would stay selected
            grid.CurrentCell = grid[0, row];
            grid.Rows[row].Selected = true;
            if (grid.IsHandleCreated && grid.DisplayedRowCount(false) > 0)
            {
                int first = grid.FirstDisplayedScrollingRowIndex;
                int shown = grid.DisplayedRowCount(false);
                if (first >= 0 && (row < first || row >= first + shown))
                    grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row - shown / 2);
            }
        }

        private static Rectangle Inside(DataGridViewCellPaintingEventArgs e)
        {
            Rectangle room = e.CellBounds;
            Padding padding = e.CellStyle.Padding;
            room.X += padding.Left + Ui.Px(3);
            room.Width -= padding.Horizontal + Ui.Px(6);
            room.Height -= 1; // the line under the row
            return room;
        }

        private static Color TextColour(DataGridViewCellPaintingEventArgs e, Color? colour)
        {
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            if (selected) return e.CellStyle.SelectionForeColor;
            return colour ?? e.CellStyle.ForeColor;
        }
    }
}
