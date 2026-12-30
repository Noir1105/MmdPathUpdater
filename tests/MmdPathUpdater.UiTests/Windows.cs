using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using MmdPathUpdater.App;
using Xunit;

// The language in use, and the windows themselves, are shared by everything in the
// process: one test at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// How the tests work with real windows.
    ///
    /// Windows wants a window to live on a thread of a particular kind (the kind a
    /// program's main thread is), so every test body runs inside <see cref="Run"/>.
    /// Windows are shown far off the screen and without taking the keyboard, so
    /// running the tests does not disturb whoever is at the PC.
    ///
    /// To look at what the windows look like, set MMDPATHUPDATER_SHOTS to a folder:
    /// each test then leaves pictures of its windows there.
    /// </summary>
    internal static class Windows
    {
        /// <summary>
        /// The same two lines the program itself starts with, so that the windows in the tests
        /// (and the pictures taken of them) look and measure as they do for a user. Both have
        /// to happen before the first window of the process exists, hence here.
        /// </summary>
        static Windows()
        {
            // The program tells Windows it copes with displays set to 125%, 150%... by itself
            // (app.manifest). The tests say the same, so they run at this PC's real setting.
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        /// <summary>
        /// Asks one window what Windows asks every window before shutting down: "may I?"
        /// The answer is 1 for yes. Only that window is asked; nothing is shut down.
        /// </summary>
        public static IntPtr AskToEndSession(Form form) => SendMessage(form.Handle, 0x11, IntPtr.Zero, IntPtr.Zero);

        /// <summary>Runs a test on a thread that may own windows, and reports its failure as the test's own.</summary>
        public static void Run(Action test)
        {
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    // An error inside a window must fail the test, not open an error box nobody will close.
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, true);

                    // In the real program the main window's message loop runs from start to end, and
                    // work that finishes in the background comes back to the window's thread through
                    // it. A test has no such loop: it lets the window work in short bursts (see Wait),
                    // and Windows Forms would forget the way back at the end of each burst. So the
                    // way back is set up here by hand, once, for the life of the test's thread.
                    WindowsFormsSynchronizationContext.AutoInstall = false;
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    test();
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            if (!thread.Join(TimeSpan.FromSeconds(90)))
                throw new TimeoutException("The window test did not finish. A dialog may be waiting for an answer.");
            failure?.Throw();
        }

        /// <summary>Shows a window where nobody sees it.</summary>
        public static T Show<T>(T form) where T : Form
        {
            if (form is MainForm main)
            {
                main.Quiet = true;
                main.Help.Fetch = address => throw new InvalidOperationException("A test tried to use the network."); // a test that needs an answer sets its own
            }

            if (form is DialogBase dialog) dialog.Quiet = true;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000);
            form.ShowInTaskbar = false;
            form.Show();
            Application.DoEvents();
            return form;
        }

        /// <summary>Lets the window work until something is true.</summary>
        public static void Wait(Func<bool> until, int timeoutMs = 20000)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!until())
            {
                Application.DoEvents();
                if (watch.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Waited too long for the window.");
                Thread.Sleep(1);
            }

            Application.DoEvents();
        }

        /// <summary>Lets the main window finish whatever work it has started, including work that work starts.</summary>
        public static void Settle(MainForm form)
        {
            for (int quiet = 0; quiet < 3;)
            {
                Wait(() => !form.Shell.Busy && !form.Looking);
                Application.DoEvents();
                quiet = form.Shell.Busy || form.Looking ? 0 : quiet + 1;
            }
        }

        /// <summary>Saves a picture of a window, when MMDPATHUPDATER_SHOTS names a folder.</summary>
        public static void Shot(Control window, string name)
        {
            string folder = Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
            if (string.IsNullOrWhiteSpace(folder)) return;

            Application.DoEvents();
            string file = Path.Combine(folder, name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using (var picture = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(picture, new Rectangle(0, 0, window.Width, window.Height));
                picture.Save(file, ImageFormat.Png);
            }
        }

        /// <summary>What a cell of a list shows.</summary>
        public static string Cell(DataGridView grid, int row, int column)
            => Convert.ToString(grid[column, row].FormattedValue);

        /// <summary>Presses a button the way a user would: it has to be there and switched on.</summary>
        public static void Press(ButtonBase button)
        {
            Assert.True(button.Visible, "The button \"" + button.Text + "\" is not shown.");
            Assert.True(button.Enabled, "The button \"" + button.Text + "\" is switched off.");
            if (button is Button plain) plain.PerformClick();
            else if (button is CheckBox box) box.Checked = !box.Checked;
            else if (button is RadioButton radio) radio.Checked = true;
            Application.DoEvents();
        }
    }
}
