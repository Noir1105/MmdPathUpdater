using System;
using System.Collections.Generic;
using MmdPathUpdater.IO;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// A pretend PC: which programs are running and what Windows remembers. Tests use
    /// it so that the real PC (its running programs, its registry) is never asked.
    /// </summary>
    public sealed class FakeEnvironment : IEnvironmentSource
    {
        public readonly List<string> Running = new List<string>();
        public readonly List<string> OpenCommands = new List<string>();
        public readonly List<string> RecentlyRun = new List<string>();

        /// <summary>Makes every question fail, as when Windows refuses to answer.</summary>
        public bool Refuses;

        /// <summary>Which kinds of file the program asked about.</summary>
        public readonly List<string> AskedAbout = new List<string>();

        public IEnumerable<string> RunningPrograms(string name)
        {
            if (Refuses) throw new UnauthorizedAccessException("not allowed to look");
            return Running.FindAll(p => p.EndsWith("\\" + name + ".exe", StringComparison.OrdinalIgnoreCase));
        }

        public bool IsRunning(string name)
        {
            if (Refuses) throw new InvalidOperationException("not allowed to look");
            return Running.Exists(p => p.EndsWith("\\" + name + ".exe", StringComparison.OrdinalIgnoreCase));
        }

        public IEnumerable<string> OpenCommandsFor(string extension)
        {
            AskedAbout.Add(extension);
            if (Refuses) throw new System.Security.SecurityException("not allowed to look");
            return OpenCommands;
        }

        public IEnumerable<string> RecentlyRunPrograms()
        {
            if (Refuses) throw new System.IO.IOException("not allowed to look");
            return RecentlyRun;
        }

        /// <summary>What programs say their version is, by file name.</summary>
        public readonly Dictionary<string, string> Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string FileVersion(string program)
        {
            if (Refuses) throw new System.IO.IOException("not allowed to look");
            return Versions.TryGetValue(System.IO.Path.GetFileName(program), out string version) ? version : null;
        }
    }
}
