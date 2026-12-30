using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Only one copy at a time". Two copies working
    /// from the same folder of settings would overwrite each other's work in progress
    /// and the notes kept while updating, so the second copy does not start: it asks
    /// the first to come to the front and leaves.
    ///
    ///   first copy:   Claim() --> true  --> runs; WhenAsked is called each time another copy knocks
    ///   second copy:  Claim() --> false --> AskTheOtherToShow() --> exits
    ///
    /// "The same" is decided by the folder the program keeps its own files in, so a
    /// copy that was pointed at another folder (for trying things out) is left alone.
    /// </summary>
    internal sealed class SingleInstance : IDisposable
    {
        private readonly string _name;
        private Mutex _claim;
        private bool _mine;
        private EventWaitHandle _knock;
        private RegisteredWaitHandle _listening;

        /// <param name="dataFolder">The folder the program keeps its settings and notes in.</param>
        public SingleInstance(string dataFolder)
        {
            _name = "Local\\MmdPathUpdater-" + Number((dataFolder ?? "").Trim().TrimEnd('\\', '/').ToUpperInvariant());
        }

        /// <summary>Called, on some background thread, when another copy was started and gave way to this one.</summary>
        public Action WhenAsked { get; set; }

        /// <summary>True when this is the only copy. False when another one is already running.</summary>
        public bool Claim()
        {
            if (_mine) return true;
            try
            {
                _claim = new Mutex(false, _name);
                try
                {
                    _mine = _claim.WaitOne(0, false);
                }
                catch (AbandonedMutexException)
                {
                    _mine = true; // the copy that held it is gone without saying so
                }

                if (!_mine) return false;

                _knock = new EventWaitHandle(false, EventResetMode.AutoReset, _name + "-show");
                _listening = ThreadPool.RegisterWaitForSingleObject(_knock, (state, timedOut) =>
                {
                    try
                    {
                        WhenAsked?.Invoke();
                    }
                    catch (Exception)
                    {
                        // coming to the front is a courtesy; it must never stop the program
                    }
                }, null, Timeout.Infinite, false);
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.IO.IOException
                                       || ex is WaitHandleCannotBeOpenedException)
            {
                // Windows will not say: better to run than to refuse to start.
                _mine = true;
                return true;
            }
        }

        /// <summary>Asks the copy that is already running to come to the front. False when it could not be reached.</summary>
        public bool AskTheOtherToShow()
        {
            try
            {
                AllowSetForegroundWindow(-1); // this copy was just started by the user, so it may pass the front on
                if (!EventWaitHandle.TryOpenExisting(_name + "-show", out EventWaitHandle knock)) return false;
                using (knock) return knock.Set();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.IO.IOException
                                       || ex is ObjectDisposedException || ex is EntryPointNotFoundException)
            {
                return false;
            }
        }

        public void Dispose()
        {
            _listening?.Unregister(null);
            _listening = null;
            _knock?.Dispose();
            _knock = null;

            if (_claim != null)
            {
                if (_mine)
                {
                    try
                    {
                        _claim.ReleaseMutex();
                    }
                    catch (ApplicationException)
                    {
                        // held by another thread of this program: Windows lets go of it when the program ends
                    }
                }

                _claim.Dispose();
                _claim = null;
                _mine = false;
            }
        }

        /// <summary>A short number that is the same for the same text, to make a name Windows accepts.</summary>
        private static string Number(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        // ---- Bringing a window forward -----------------------------------------------------

        /// <summary>Brings a minimised window back to the size it had.</summary>
        public static void Restore(IntPtr window) => ShowWindow(window, 9);

        public static void BringToFront(IntPtr window) => SetForegroundWindow(window);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int how);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int process);
    }
}
