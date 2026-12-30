using System;
using System.Threading;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    internal static class Program
    {
        private static Workspace _workspace;
        private static LogFile _logFile;
        private static int _stopping;

        /// <summary>
        /// Start-up:
        ///
        ///   another copy already open? --yes--> ask it to come to the front; exit
        ///        | no
        ///   install the safety net: on any error nobody foresaw -->
        ///        note it in the log file, show a calm message, close
        ///        |
        ///   read the settings (the very first run finds MMD by itself)
        ///        |
        ///   show the main window, which first asks about an update that was interrupted,
        ///   then offers interrupted work back (MainForm.OnShown)
        /// </summary>
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dataFolder = Settings.DataFolder;
            using (var only = new SingleInstance(dataFolder))
            {
                if (!only.Claim())
                {
                    only.AskTheOtherToShow();
                    return;
                }

                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Stop(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Stop(e.ExceptionObject as Exception);

                _logFile = new LogFile(dataFolder);
                _workspace = new Workspace(new WindowsFileOps(dataFolder), new WindowsEnvironment(), dataFolder);
                _workspace.Log.FileSink = _logFile.Write;
                _workspace.Start();

                using (var window = new MainForm(_workspace, new WindowsPrompts()))
                {
                    only.WhenAsked = () =>
                    {
                        if (window.IsHandleCreated && !window.IsDisposed) window.BeginInvoke((Action)window.ComeForward);
                    };
                    Application.Run(window);
                    only.WhenAsked = null;
                }

                _logFile.Dispose();
            }
        }

        /// <summary>
        /// The safety net. Whatever went wrong, the user's projects are safe: a project is
        /// only ever swapped in whole, with a backup beside it, and the work in progress
        /// was written down after every change. So this notes what happened, says so
        /// calmly, and closes; the next start offers the work back.
        /// </summary>
        private static void Stop(Exception error)
        {
            if (Interlocked.Exchange(ref _stopping, 1) != 0) return; // once is enough

            try
            {
                string details = error == null ? "" : error.ToString();
                _workspace?.Log.Say(Strings.Get("Problem.Unexpected"), details, Severity.Error);

                string everything = _workspace == null ? details : _workspace.Log.AsText(true);
                var prompts = new WindowsPrompts();
                using (var dialog = new CrashDialog(StopMessage(_workspace, _logFile?.Location), everything, prompts.Copy))
                    dialog.ShowDialog();
            }
            catch (Exception)
            {
                // Even the message could not be shown. Windows' own box needs nothing from this program.
                try
                {
                    MessageBox.Show(Strings.Get("Problem.Unexpected"), AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (Exception)
                {
                    // nothing more can be done
                }
            }
            finally
            {
                _logFile?.Dispose();
                Environment.Exit(1);
            }
        }

        /// <summary>
        /// What the user is told when the program has to close. It is true to what
        /// happened: if project files were being written at that moment, it says that
        /// the next start will ask about them, not that nothing was changed.
        /// </summary>
        internal static string StopMessage(Workspace workspace, string logLocation)
        {
            bool wasSaving = workspace != null && workspace.WasSaving;
            string text = Strings.Get(wasSaving ? "Crash.WhileUpdating" : "Problem.Unexpected")
                          + Environment.NewLine + Environment.NewLine
                          + Strings.Get("Common.WhatToDo", Strings.Get("Problem.Unexpected.Do"));
            if (!string.IsNullOrEmpty(logLocation))
                text += Environment.NewLine + Environment.NewLine + Strings.Get("Crash.Noted", logLocation);
            return text;
        }
    }
}
