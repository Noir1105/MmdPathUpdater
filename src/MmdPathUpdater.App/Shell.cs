using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// What the screens share: the workspace (all the logic), the way to ask the user
    /// something, and the one place where long work is run.
    ///
    /// Long work (reading projects, searching folders, saving) runs in the background
    /// so the window stays alive, and only one piece of it at a time: while it runs,
    /// <see cref="Busy"/> is true and the screens switch their buttons off. Everything
    /// here except the work itself happens on the window's own thread.
    /// </summary>
    internal sealed class Shell
    {
        private readonly ConcurrentQueue<LogEntry> _waiting = new ConcurrentQueue<LogEntry>();
        private readonly GuardedPrompts _prompts;
        private readonly System.Windows.Forms.Timer _showBusy;
        private CancellationTokenSource _cancel;
        private WorkProgress _progress;
        private Func<string> _message = () => "";

        public Shell(Workspace workspace, IPrompts prompts)
        {
            Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
            _prompts = new GuardedPrompts(prompts ?? throw new ArgumentNullException(nameof(prompts)));

            // Most work is over in a blink. The screens only start to look busy (buttons
            // greyed, progress bar) when it takes longer than this, so they do not flicker.
            _showBusy = new System.Windows.Forms.Timer { Interval = 180 };
            _showBusy.Tick += (s, e) =>
            {
                _showBusy.Stop();
                if (!Busy || LooksBusy) return;
                LooksBusy = true;
                BusyChanged?.Invoke();
            };

            // The log is written from the background too; entries wait here until the window takes them.
            workspace.Log.Added += _waiting.Enqueue;
            foreach (LogEntry entry in workspace.Log.Entries()) _waiting.Enqueue(entry);
        }

        public Workspace Workspace { get; }

        public IPrompts Prompts => _prompts;

        /// <summary>True while a question is on the screen, waiting for the user.</summary>
        public bool Asking => _prompts.Open;

        /// <summary>The main window: the parent of every dialog.</summary>
        public IWin32Window Owner { get; set; }

        /// <summary>True while long work is running. Nothing else may be started meanwhile.</summary>
        public bool Busy { get; private set; }

        /// <summary>True once the work has run long enough to be worth showing. See the constructor.</summary>
        public bool LooksBusy { get; private set; }

        /// <summary>True when the running work can be stopped by the user.</summary>
        public bool CanCancel { get; private set; }

        /// <summary>How far the running work has got. Null when it has not said yet.</summary>
        public WorkProgress Progress => Volatile.Read(ref _progress);

        /// <summary>
        /// The latest thing the program has to say: shown on the status line. Worded each
        /// time it is asked for, in the language then in use.
        /// </summary>
        public string Message => _message() ?? "";

        public Severity MessageLevel { get; private set; } = Severity.Info;

        /// <summary><see cref="LooksBusy"/> changed.</summary>
        public event Action BusyChanged;

        /// <summary>Projects, files or fixes changed: the lists should be drawn again.</summary>
        public event Action Changed;

        /// <summary>A line was added to the activity log.</summary>
        public event Action<LogEntry> Said;

        /// <summary><see cref="Message"/> changed.</summary>
        public event Action MessageChanged;

        /// <summary>Long work has ended and everything that follows from it is done.</summary>
        public event Action Idle;

        /// <summary>Asks the running work to stop. It stops at the next safe point.</summary>
        public void Cancel()
        {
            if (Busy && CanCancel) _cancel?.Cancel();
        }

        /// <summary>Tells the screens that the lists should be drawn again.</summary>
        public void RaiseChanged()
        {
            TakeLog();
            Changed?.Invoke();
        }

        /// <summary>Shows one of the program's texts, by its key, on the status line without adding it to the log.</summary>
        public void Say(string key, params object[] values) => Say(Severity.Info, key, values);

        public void Say(Severity level, string key, params object[] values)
        {
            _message = () => Strings.Get(key, values);
            MessageLevel = level;
            MessageChanged?.Invoke();
        }

        /// <summary>Hands the log lines that arrived since last time to the window. Called regularly.</summary>
        public void TakeLog()
        {
            bool any = false;
            while (_waiting.TryDequeue(out LogEntry entry))
            {
                any = true;
                _message = () => entry.Text;
                MessageLevel = entry.Level;
                Said?.Invoke(entry);
            }

            if (any) MessageChanged?.Invoke();
        }

        /// <summary>
        /// Asks a "are you sure?" question that the user may switch off with "Don't ask
        /// again" (and back on in Settings). Returns true to go ahead.
        /// </summary>
        /// <param name="list">Lines for a list that scrolls. See <see cref="IPrompts.AskYesNo"/>.</param>
        public bool Ask(string question, string title, string text, string go, IList<string> list = null)
        {
            if (!Workspace.Settings.ShouldAsk(question)) return true;

            bool yes = Prompts.Confirm(Owner, title, text, go, out bool dontAskAgain, list);
            if (yes && dontAskAgain)
            {
                Workspace.Settings.SetAsk(question, false);
                Workspace.SaveSettings();
            }

            return yes;
        }

        /// <summary>
        /// Says which network locations were skipped since last time (see NetworkPlaces), and how to
        /// use them after all. True when there was something to say.
        /// </summary>
        public bool TellSkipped()
        {
            List<string> places = Workspace.TakeSkipped();
            if (places.Count == 0) return false;
            Prompts.Tell(Owner, Strings.Get("Dialog.NetworkPlaces", DialogBase.ListHere), Severity.Info, places);
            return true;
        }

        public void Run(Action<CancellationToken, Action<WorkProgress>> work, Action then = null, bool canCancel = false)
        {
            Run<object>((cancel, progress) =>
            {
                work(cancel, progress);
                return null;
            }, _ => then?.Invoke(), canCancel);
        }

        /// <summary>
        /// Runs long work in the background, then <paramref name="then"/> back on the
        /// window's thread with what the work returned. Does nothing while other work
        /// is running. Work that was stopped by the user simply ends; work that failed
        /// unexpectedly is passed on to the program's safety net.
        /// </summary>
        public async void Run<T>(Func<CancellationToken, Action<WorkProgress>, T> work, Action<T> then = null, bool canCancel = false)
        {
            if (Busy) return;

            var cancel = new CancellationTokenSource();
            _cancel = cancel;
            Busy = true;
            CanCancel = canCancel;
            Volatile.Write(ref _progress, null);
            _showBusy.Start();

            T result = default(T);
            ExceptionDispatchInfo failure = null;
            try
            {
                CancellationToken token = cancel.Token;
                result = await Task.Run(() => work(token, step => Volatile.Write(ref _progress, step)));
            }
            catch (OperationCanceledException)
            {
                // the user pressed Cancel
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }

            _cancel = null;
            cancel.Dispose();
            _showBusy.Stop();
            bool looked = LooksBusy;
            Busy = false;
            LooksBusy = false;
            CanCancel = false;

            try
            {
                TakeLog();
                if (looked) BusyChanged?.Invoke();
                Changed?.Invoke();
                if (failure == null) then?.Invoke(result);
            }
            finally
            {
                Idle?.Invoke();
            }

            failure?.Throw();
        }
    }
}
