using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// The pictures in the user guides (docs/images), one for each tab. They are taken from the
    /// real main window, with the pretend project of <see cref="DanceStory"/> in it, so they can be
    /// taken again whenever the window changes and never show anybody's own files.
    ///
    /// The numbers on the picture are the ones the guide explains. The test makes sure
    /// that everything the guide points at is there; the picture itself is saved only
    /// when MMDPATHUPDATER_SHOTS names a folder.
    /// </summary>
    public class GuidePictureTests : IDisposable
    {
        public void Dispose() => Strings.Use(Strings.English);

        [Theory]
        [InlineData(Strings.English, "main-window")]
        [InlineData(Strings.TraditionalChinese, "main-window.zh-TW")]
        [InlineData(Strings.Japanese, "main-window.ja")]
        public void The_main_window_in_the_user_guide(string language, string name)
        {
            FakeFileOps disk = CreditListBuilder.Disk().AddFile(CreditProjectBuilder.File, CreditProjectBuilder.Dance().Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                MainWindowTests.AddDance(form, prompts);
                MainWindowTests.Locate(form, prompts, @"D:\Effects\ikClut\ikClut.x", @"E:\MMD\Effects\ikClut\ikClut.x");

                FixPathsTab fix = form.Fix;
                var numbered = new Control[]
                {
                    fix.AddFiles,      // 1 add projects
                    fix.ProjectGrid,   // 2 the projects
                    fix.ShowMissing.Parent.Controls[0], // 3 show and search: the word in front of the choices
                    fix.FileGrid,      // 4 the files
                    fix.Locate,        // 5 fix a file
                    fix.Database,      // 6 MMD Credit Manager
                    fix.Summary,       // 7 how far you are
                    fix.Preview,       // 8 preview and apply
                    form.LogToggle     // 9 the log
                };

                Take(form, name, numbered.Select(Place).ToList());

                // ---- The files of MMD Credit Manager ------------------------------------
                form.Drop(new[] { CreditProjectBuilder.File });
                Windows.Settle(form);
                Windows.Press(fix.Database);
                Windows.Settle(form);
                Take(form, name.Replace("main-window", "credit-files"), new Control[]
                {
                    fix.Database,        // 1
                    fix.CreditFiles,     // 2
                    fix.CreditGrid,      // 3
                    fix.AddCreditFiles   // 4
                }.Select(Place).ToList());
            }, setUp: settings =>
            {
                settings.Language = language;
                settings.CreditManagerFolder = CreditListBuilder.Folder;
            });
        }

        [Theory]
        [InlineData(Strings.English, "")]
        [InlineData(Strings.TraditionalChinese, ".zh-TW")]
        [InlineData(Strings.Japanese, ".ja")]
        public void The_other_tabs_in_the_user_guide(string language, string ending)
        {
            const string manager = @"E:\MMD\Tools\MMDCreditManager";
            FakeFileOps disk = DanceStory.Disk()
                .AddFiles(@"C:\MMD\MikuMikuDance_v932x64\MikuMikuDance.exe")
                .AddFolder(manager);

            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                MainWindowTests.AddDance(form, prompts);
                MainWindowTests.Locate(form, prompts, @"D:\Effects\ikClut\ikClut.x", @"E:\MMD\Effects\ikClut\ikClut.x");
                workspace.RememberAssetFolder(@"E:\MMD\Characters"); // only now, so that nothing was found by a search
                workspace.RememberAssetFolder(@"E:\MMD\Effects");

                // ---- Folder rules -------------------------------------------------------
                Size usual = form.Size;
                form.Height = Ui.Px(500);
                form.ShowScreen(form.Rules);
                Windows.Settle(form);
                RulesTab rules = form.Rules;
                Assert.Equal(2, rules.ShownRules.Count);
                Assert.True(rules.TryAll.Enabled);
                Take(form, "folder-rules" + ending, new List<Rectangle>
                {
                    Head(rules.Grid, 0),   // 1 on
                    Cell(rules.Grid, 1),   // 2 from the old folder to the new one
                    Tick(rules.Grid, 5),   // 3 remember
                    Place(rules.Add),      // 4 add, edit, delete
                    Place(rules.TryAll)    // 5 try again
                });

                // ---- Settings: the whole page, without scrolling ------------------------
                form.Size = new Size(usual.Width, Ui.Px(860));
                form.ShowScreen(form.Settings);
                Windows.Settle(form);
                SettingsTab settings = form.Settings;
                Take(form, "settings" + ending, new Control[]
                {
                    settings.Language,                        // 1
                    settings.MmdFolders,                      // 2
                    settings.AssetFolders,                    // 3
                    settings.Undo,                            // 4 backups
                    settings.ChooseCredits,                   // 5 MMD Credit Manager
                    settings.Restore,                         // 6 restoring the work, and the sound
                    settings.Questions[Questions.All.First()], // 7 ask me before
                    settings.CodePage                         // 8
                }.Select(Place).ToList());

                // ---- Help ---------------------------------------------------------------
                form.Size = usual;
                form.ShowScreen(form.Help);
                Windows.Settle(form);
                Take(form, "help" + ending, new Control[] { form.Help.Topics, form.Help.PageWindow }.Select(Place).ToList());
            }, setUp: settings =>
            {
                settings.Language = language;
                settings.MmdFolders.Add(@"C:\MMD\MikuMikuDance_v932x64");
                settings.RememberRules(new[] { new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) { Remember = true } });
                settings.CreditManagerFolder = manager;
            });
        }

        /// <summary>Where a control is on the (pretend) screen.</summary>
        private static Rectangle Place(Control control)
        {
            Assert.True(control.Visible, control.GetType().Name + " is explained in the guide but is not shown.");
            return control.RectangleToScreen(control.ClientRectangle);
        }

        /// <summary>Where the heading of a column is.</summary>
        private static Rectangle Head(DataGridView grid, int column)
            => grid.RectangleToScreen(grid.GetCellDisplayRectangle(column, -1, true));

        /// <summary>Where a column is in the first line.</summary>
        private static Rectangle Cell(DataGridView grid, int column)
            => grid.RectangleToScreen(grid.GetCellDisplayRectangle(column, 0, true));

        /// <summary>Where the box to tick is in the first line: the headings on either side leave no room for a number.</summary>
        private static Rectangle Tick(DataGridView grid, int column)
        {
            Rectangle cell = grid.GetCellDisplayRectangle(column, 0, true);
            int box = Ui.Px(20);
            return grid.RectangleToScreen(new Rectangle(cell.X + (cell.Width - box) / 2, cell.Y, box, cell.Height));
        }

        /// <summary>Saves a picture of the window with a number at each place, if pictures are wanted.</summary>
        private static void Take(Form form, string name, List<Rectangle> places)
        {
            foreach (Rectangle place in places)
                Assert.True(form.Bounds.Contains(place.Location) && place.Bottom <= form.Bounds.Bottom, name + ": a number would fall outside the window.");

            string folder = Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
            if (string.IsNullOrWhiteSpace(folder)) return;

            Directory.CreateDirectory(folder);
            using (Bitmap picture = Photograph(form, out Point corner))
            {
                using (Graphics g = Graphics.FromImage(picture))
                    for (int i = 0; i < places.Count; i++)
                        Number(g, i + 1, new Rectangle(places[i].X - corner.X, places[i].Y - corner.Y, places[i].Width, places[i].Height));
                picture.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
        }

        /// <summary>The picture the exe shows in Explorer (app.ico) is the one the program draws for its windows.</summary>
        [Fact]
        public void The_icon_file_holds_every_size_and_the_program_carries_it()
        {
            byte[] file = AppIcon.IconFile();
            string folder = Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "app.ico"), file);
            }

            Assert.Equal(8, BitConverter.ToInt16(file, 4));
            Assert.Equal(0, file[6 + 16 * 7]);   // the last one is 256, which is written as 0
            foreach (int size in new[] { 16, 32, 48, 64 })
            {
                using (var icon = new Icon(new MemoryStream(file), size, size))
                    Assert.Equal(size, icon.Width);
            }

            // The exe the tests run against has an icon of its own, not the plain one of Windows.
            using (Icon own = Icon.ExtractAssociatedIcon(typeof(AppIcon).Assembly.Location))
            using (Bitmap picture = own.ToBitmap())
            {
                Color tile = picture.GetPixel(picture.Width / 2, picture.Height / 10);
                Assert.True(tile.G > 140 && tile.B > 130 && tile.R < 60, "The exe does not show the program's own icon: " + tile);
            }
        }

        /// <summary>A numbered dot just left of a control, level with its first line, so that it covers nothing.</summary>
        private static void Number(Graphics g, int number, Rectangle control)
        {
            int size = Ui.Px(16);
            var dot = new Rectangle(Math.Max(0, control.X - size - Ui.Px(1)), control.Y + (Math.Min(control.Height, Ui.Px(28)) - size) / 2, size, size);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using (var fill = new SolidBrush(Color.FromArgb(214, 72, 16)))
            using (var font = new Font("Segoe UI", size * 0.68f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var middle = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillEllipse(fill, dot);
                g.DrawString(number.ToString(), font, Brushes.White, dot, middle);
            }
        }

        // ---- The window as Windows shows it, with its real frame -------------------------

        [StructLayout(LayoutKind.Sequential)]
        private struct Edges
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr window, IntPtr target, int how);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr window, int what, out Edges value, int size);

        /// <summary>A picture of the window. The corner is where its top left pixel is on the (pretend) screen.</summary>
        private static Bitmap Photograph(Form form, out Point corner)
        {
            const int everythingDrawn = 2, visibleFrame = 9;
            Rectangle whole = form.Bounds;

            using (var all = new Bitmap(whole.Width, whole.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(all))
                {
                    IntPtr target = g.GetHdc();
                    bool drawn = PrintWindow(form.Handle, target, everythingDrawn);
                    g.ReleaseHdc(target);
                    Assert.True(drawn, "Windows could not draw the window.");
                }

                // Windows draws the frame as it really looks, but may leave out parts of the contents
                // of a window that is off the screen. The window draws its own contents completely.
                using (var own = new Bitmap(whole.Width, whole.Height))
                using (Graphics g = Graphics.FromImage(all))
                {
                    form.DrawToBitmap(own, new Rectangle(Point.Empty, whole.Size));
                    Rectangle inside = form.RectangleToScreen(form.ClientRectangle);
                    inside.Offset(-whole.X, -whole.Y);
                    g.DrawImage(own, inside, inside, GraphicsUnit.Pixel);
                }

                // Around a window there is an invisible edge for resizing it: leave that out.
                Rectangle seen = whole;
                if (DwmGetWindowAttribute(form.Handle, visibleFrame, out Edges frame, Marshal.SizeOf(typeof(Edges))) == 0)
                    seen = Rectangle.Intersect(whole, Rectangle.FromLTRB(frame.Left, frame.Top, frame.Right, frame.Bottom));

                corner = seen.Location;
                return all.Clone(new Rectangle(seen.X - whole.X, seen.Y - whole.Y, seen.Width, seen.Height), PixelFormat.Format24bppRgb);
            }
        }
    }
}
