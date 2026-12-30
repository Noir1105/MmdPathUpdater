using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Which folders are there, and which of those are empty. Each is looked at once and then
    /// remembered, because many items share a folder and every small action compares them again.
    /// </summary>
    internal sealed class FolderFacts
    {
        private readonly IFileOps _ops;
        private readonly Dictionary<string, bool> _there = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, bool> _empty = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public FolderFacts(IFileOps ops)
        {
            _ops = ops;
        }

        public bool IsThere(string folder) => Ask(_there, folder, _ops.FolderExists);

        /// <summary>True when only the folder itself was left behind.</summary>
        public bool IsEmpty(string folder) => Ask(_empty, folder, _ops.IsEmptyFolder);

        private static bool Ask(Dictionary<string, bool> known, string folder, Func<string, bool> look)
        {
            string place = PathText.Display(folder);
            if (!known.TryGetValue(place, out bool answer)) known[place] = answer = look(place);
            return answer;
        }

        public void Forget(string folder)
        {
            _there.Remove(PathText.Display(folder));
            _empty.Remove(PathText.Display(folder));
        }

        public void Forget()
        {
            _there.Clear();
            _empty.Clear();
        }

        /// <summary>For <see cref="DiskLook"/>: copies of what is known.</summary>
        public List<KeyValuePair<string, bool>> SeenThere() => _there.ToList();

        public List<KeyValuePair<string, bool>> SeenEmpty() => _empty.ToList();
    }
}
