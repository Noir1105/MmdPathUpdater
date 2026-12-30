// The order in which MMD looks for a file was learned from the hatoghx/pmm-editor
// documentation (MIT), which records tests against MMD 9.32. See THIRD-PARTY-NOTICES.md.

using System;
using System.Collections.Generic;
using MmdPathUpdater.IO;

namespace MmdPathUpdater.Paths
{
    public enum FindResult
    {
        /// <summary>MMD would find the file.</summary>
        Found,

        /// <summary>MMD would not find the file.</summary>
        Missing,

        /// <summary>Cannot tell: the location is relative to the MMD folder, and that folder is not known.</summary>
        Unknown,

        /// <summary>Not looked at, because it is on a server. See <see cref="NetworkPlaces"/>.</summary>
        NotChecked,

        /// <summary>Nothing to check: an empty slot, or media that is switched off in the project.</summary>
        Ignored
    }

    /// <summary>
    /// Answers "would MMD find this file?".
    /// It only looks; it never changes anything.
    /// </summary>
    public sealed class MmdPathResolver
    {
        private readonly IFileOps _ops;
        private readonly List<string> _mmdFolders = new List<string>();

        public MmdPathResolver(IFileOps ops, IEnumerable<string> mmdFolders = null)
        {
            _ops = ops;
            SetMmdFolders(mmdFolders);
        }

        /// <summary>The folders that hold MikuMikuDance.exe. May be empty.</summary>
        public IReadOnlyList<string> MmdFolders => _mmdFolders;

        public void SetMmdFolders(IEnumerable<string> folders)
        {
            _mmdFolders.Clear();
            if (folders == null) return;
            foreach (string folder in folders)
            {
                string tidy = PathText.Normalize(folder);
                if (tidy.Length > 0 && NetworkPlaces.MayLookAt(tidy) && !_mmdFolders.Exists(f => PathText.Same(f, tidy))) _mmdFolders.Add(tidy);
            }
        }

        /// <param name="location">The location as stored in the project.</param>
        /// <param name="inUse">False for media that is switched off in the project.</param>
        /// <param name="projectFolder">The folder the project file is in.</param>
        /// <param name="foundAt">Where the file actually is, when found.</param>
        /// <param name="isEffect">
        /// True for an effect named in a .emm. MikuMikuEffect loads those, not MMD, so MMD's
        /// fallbacks do not count: the file is where the .emm says (a relative location starts
        /// at the folder of MikuMikuDance.exe), or it is missing.
        /// </param>
        public FindResult Check(string location, bool inUse, string projectFolder, out string foundAt, bool isEffect = false)
        {
            foundAt = null;
            string text = PathText.Normalize(location);
            if (text.Length == 0 || !inUse) return FindResult.Ignored;

            if (PathText.IsFull(text) || !NetworkPlaces.MayLookAt(text))
            {
                if (Exists(text, out foundAt)) return FindResult.Found;
                if (!isEffect && TryMmdLookups(text, projectFolder, out foundAt)) return FindResult.Found;
                return NetworkPlaces.MayLookAt(text) ? FindResult.Missing : FindResult.NotChecked;
            }

            if (isEffect)
            {
                foreach (string mmd in _mmdFolders)
                    if (Exists(PathText.Join(mmd, text), out foundAt)) return FindResult.Found;
            }
            else if (TryMmdLookups(text, projectFolder, out foundAt)) return FindResult.Found;

            // A relative location can only be judged once we know where MMD is.
            return _mmdFolders.Count == 0 ? FindResult.Unknown : FindResult.Missing;
        }

        /// <summary>The places MMD itself falls back to, in MMD's order.</summary>
        private bool TryMmdLookups(string text, string projectFolder, out string foundAt)
        {
            string[] parts = PathText.Split(text);

            // 1. Anything mentioning "UserFile": look under MMD's own UserFile, then beside the project.
            int userFile = Array.FindIndex(parts, p => string.Equals(p, "UserFile", StringComparison.OrdinalIgnoreCase));
            if (userFile >= 0)
            {
                string tail = string.Join("\\", parts, userFile, parts.Length - userFile);
                foreach (string mmd in _mmdFolders)
                    if (Exists(PathText.Join(mmd, tail), out foundAt)) return true;
                if (!string.IsNullOrEmpty(projectFolder) && Exists(PathText.Join(projectFolder, tail), out foundAt)) return true;
            }

            // 2. A relative location: under the MMD folder, then beside the project.
            if (!PathText.IsFull(text))
            {
                foreach (string mmd in _mmdFolders)
                    if (Exists(PathText.Join(mmd, text), out foundAt)) return true;
                if (!string.IsNullOrEmpty(projectFolder) && Exists(PathText.Join(projectFolder, text), out foundAt)) return true;
            }

            // 3. Old-style files only: the same file name in MMD's standard folders.
            string standardFolder = null;
            switch (PathText.Extension(text))
            {
                case ".pmd": standardFolder = "Model"; break;
                case ".x":
                case ".vac": standardFolder = "Accessory"; break;
                case ".wav": standardFolder = "Wave"; break;
            }

            if (standardFolder != null)
            {
                string name = PathText.FileName(text);
                foreach (string mmd in _mmdFolders)
                    if (Exists(PathText.Join(mmd, "UserFile\\" + standardFolder + "\\" + name), out foundAt)) return true;
            }

            foundAt = null;
            return false;
        }

        private bool Exists(string candidate, out string foundAt)
        {
            if (NetworkPlaces.MayLookAt(candidate) && _ops.FileExists(candidate))
            {
                foundAt = candidate;
                return true;
            }

            foundAt = null;
            return false;
        }
    }
}
