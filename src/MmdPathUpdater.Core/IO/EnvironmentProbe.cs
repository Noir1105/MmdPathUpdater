using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// What the program can ask Windows about this PC. Kept behind an interface so the
    /// logic that uses the answers can be tested without touching the real PC.
    /// </summary>
    public interface IEnvironmentSource
    {
        /// <summary>Full locations of running programs with this name (given without ".exe").</summary>
        IEnumerable<string> RunningPrograms(string name);

        /// <summary>True when a program with this name (given without ".exe") is running.</summary>
        bool IsRunning(string name);

        /// <summary>The commands Windows would use to open a file of this kind, e.g. ".pmm".</summary>
        IEnumerable<string> OpenCommandsFor(string extension);

        /// <summary>Full locations of programs Windows remembers having run.</summary>
        IEnumerable<string> RecentlyRunPrograms();

        /// <summary>The version a program says it is, such as "9.3.2.0 (64-bit)". Null when it does not say.</summary>
        string FileVersion(string program);
    }

    /// <summary>
    /// Finds out about the PC the program runs on, so the user does not have to set it
    /// up by hand. It only looks; it changes nothing.
    /// </summary>
    public static class EnvironmentProbe
    {
        public const string MmdProgram = "MikuMikuDance.exe";
        private const string MmdProcess = "MikuMikuDance";

        /// <summary>
        /// Looks for folders that hold MikuMikuDance.exe, most reliable source first:
        /// MMD running right now; the program Windows opens .pmm files with; programs
        /// Windows remembers having run; and the folders above each loaded project.
        /// Only folders where MikuMikuDance.exe really exists are returned.
        /// </summary>
        public static List<string> FindMmd(IEnvironmentSource source, IFileOps ops, IEnumerable<string> projectFiles = null)
        {
            var found = new List<string>();

            foreach (string program in Ask(() => source.RunningPrograms(MmdProcess)))
                ConsiderProgram(program, ops, found);

            foreach (string command in Ask(() => source.OpenCommandsFor(".pmm")))
                ConsiderProgram(ProgramIn(command), ops, found);

            foreach (string program in Ask(source.RecentlyRunPrograms))
                ConsiderProgram(program, ops, found);

            // People often keep projects inside the MMD folder (UserFile). Walk up from each one.
            foreach (string project in projectFiles ?? new string[0])
            {
                for (string folder = PathText.Folder(project); folder.Length > 0; folder = PathText.Folder(folder))
                    ConsiderFolder(folder, ops, found);
            }

            return found;
        }

        /// <summary>True when MMD is running, so saving a project there could overwrite fixes.</summary>
        public static bool IsMmdRunning(IEnvironmentSource source)
        {
            try
            {
                return source.IsRunning(MmdProcess);
            }
            catch (Exception)
            {
                return false; // not being able to tell must never get in the way
            }
        }

        /// <summary>
        /// The folder of MMD Credit Manager, among the programs Windows remembers having run.
        /// Its exe has been called "MMD Credit Manager ver2.0.exe" and "MMDCreditManager.exe",
        /// so blanks and version do not count. Only a folder that holds its list. Null when there is none.
        /// </summary>
        public static string FindCreditManager(IEnvironmentSource source, IFileOps ops)
        {
            foreach (string program in Ask(source.RecentlyRunPrograms))
            {
                if (!PathText.FileName(program).Replace(" ", "").StartsWith("MMDCreditManager", StringComparison.OrdinalIgnoreCase)) continue;
                string folder = PathText.Folder(program);
                if (folder.Length > 0 && NetworkPlaces.MayLookAt(folder) && ops.FileExists(PathText.Join(folder, CreditPlan.ListName))) return PathText.Display(folder);
            }

            return null;
        }

        /// <summary>True when any program in that folder is running: whatever its exe is called.</summary>
        public static bool IsCreditManagerRunning(IEnvironmentSource source, IFileOps ops, string folder)
        {
            try
            {
                foreach (string file in ops.ListFiles(folder))
                {
                    if (PathText.Extension(file) != ".exe") continue;
                    string name = PathText.FileName(file);
                    if (source.IsRunning(name.Substring(0, name.Length - 4))) return true;
                }
            }
            catch (Exception)
            {
                // as with MMD: not being able to tell must never get in the way
            }

            return false;
        }

        /// <summary>
        /// The text encoding Windows gives to older programs on this PC. MMD is such a
        /// program, so this is how MMD reads and writes file locations here.
        /// </summary>
        public static Encoding TextSetting() => Encoding.Default;

        /// <summary>Takes the program out of an "open with" command such as: "C:\MMD\MikuMikuDance.exe" "%1"</summary>
        public static string ProgramIn(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return "";
            string text = command.Trim();

            if (text[0] == '"')
            {
                int close = text.IndexOf('"', 1);
                return close > 1 ? text.Substring(1, close - 1) : text.Substring(1);
            }

            int exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exe > 0) return text.Substring(0, exe + 4);

            int space = text.IndexOf(' ');
            return space > 0 ? text.Substring(0, space) : text;
        }

        private static void ConsiderProgram(string program, IFileOps ops, List<string> found)
        {
            if (string.Equals(PathText.FileName(program), MmdProgram, StringComparison.OrdinalIgnoreCase))
                ConsiderFolder(PathText.Folder(program), ops, found);
        }

        private static void ConsiderFolder(string folder, IFileOps ops, List<string> found)
        {
            if (folder.Length == 0 || !NetworkPlaces.MayLookAt(folder) || found.Exists(f => PathText.Same(f, folder))) return;
            if (ops.FileExists(PathText.Join(folder, MmdProgram))) found.Add(PathText.Display(folder));
        }

        /// <summary>One source failing (no permission, odd registry contents) must not stop the others.</summary>
        private static IEnumerable<string> Ask(Func<IEnumerable<string>> question)
        {
            try
            {
                return new List<string>(question() ?? new string[0]);
            }
            catch (Exception)
            {
                return new string[0];
            }
        }
    }

    /// <summary>The real PC: running programs and the Windows registry. Read-only throughout.</summary>
    public sealed class WindowsEnvironment : IEnvironmentSource
    {
        private const string FileExts = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\";

        public IEnumerable<string> RunningPrograms(string name)
        {
            var programs = new List<string>();
            foreach (Process process in Process.GetProcessesByName(name))
            {
                try
                {
                    programs.Add(process.MainModule.FileName);
                }
                catch (Exception)
                {
                    // Windows does not always allow looking inside another program. Skip it.
                }
                finally
                {
                    process.Dispose();
                }
            }

            return programs;
        }

        public bool IsRunning(string name)
        {
            Process[] processes = Process.GetProcessesByName(name);
            foreach (Process process in processes) process.Dispose();
            return processes.Length > 0;
        }

        public IEnumerable<string> OpenCommandsFor(string extension)
        {
            var commands = new List<string>();

            // What the user chose under "Open with... Always".
            AddOpenCommand(commands, ReadText(Registry.CurrentUser, FileExts + extension + @"\UserChoice", "ProgId"));

            // Programs the user has opened such files with before.
            using (RegistryKey list = Registry.CurrentUser.OpenSubKey(FileExts + extension + @"\OpenWithList"))
            {
                if (list != null)
                {
                    foreach (string valueName in list.GetValueNames())
                    {
                        if (valueName == "MRUList") continue;
                        if (list.GetValue(valueName) is string program) AddOpenCommand(commands, @"Applications\" + program);
                    }
                }
            }

            // The classic association.
            AddOpenCommand(commands, ReadText(Registry.ClassesRoot, extension, null));
            return commands;
        }

        public IEnumerable<string> RecentlyRunPrograms()
        {
            var programs = new List<string>();
            CollectProgramNames(programs, @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache");
            CollectProgramNames(programs, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store");
            return programs;
        }

        public string FileVersion(string program)
        {
            if (!NetworkPlaces.MayLookAt(program)) return null;
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(program);
            string version = (info.FileVersion ?? info.ProductVersion ?? "").Replace(", ", ".").Trim();
            string bits = Bits(program);
            if (version.Length == 0) return bits.Length == 0 ? null : "version unknown" + bits;
            return version + bits;
        }

        /// <summary>Whether a program is a 32- or a 64-bit one: written in its header, at the place the header points to.</summary>
        private static string Bits(string program)
        {
            try
            {
                using (var file = new System.IO.FileStream(program, System.IO.FileMode.Open, System.IO.FileAccess.Read,
                                                           System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                using (var reader = new System.IO.BinaryReader(file))
                {
                    file.Position = 0x3C;
                    file.Position = reader.ReadInt32() + 4;
                    ushort machine = reader.ReadUInt16();
                    return machine == 0x8664 ? " (64-bit)" : machine == 0x014C ? " (32-bit)" : "";
                }
            }
            catch (Exception)
            {
                return ""; // in use, or not a program at all
            }
        }

        private static void AddOpenCommand(List<string> commands, string programId)
        {
            if (string.IsNullOrEmpty(programId)) return;
            string command = ReadText(Registry.ClassesRoot, programId + @"\shell\open\command", null);
            if (!string.IsNullOrEmpty(command)) commands.Add(command);
        }

        /// <summary>These lists use the program's full location as the name of each entry.</summary>
        private static void CollectProgramNames(List<string> programs, string keyPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    if (key == null) return;
                    foreach (string name in key.GetValueNames())
                    {
                        int end = name.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                        if (end > 0) programs.Add(name.Substring(0, end + 4));
                    }
                }
            }
            catch (Exception)
            {
                // Not there, or not allowed: this source simply has nothing to say.
            }
        }

        private static string ReadText(RegistryKey root, string keyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(keyPath))
                    return key?.GetValue(valueName) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
