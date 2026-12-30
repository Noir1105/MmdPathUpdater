using System;
using System.Collections.Generic;
using System.Linq;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// What the program last saw of the files and folders it shows, to be compared with the
    /// disk when the window comes back to the front. It is a copy, so the comparing can be
    /// done in the background while the user goes on working: with a network drive that is
    /// not connected, each question can take Windows many seconds.
    /// </summary>
    public sealed class DiskLook
    {
        private readonly IFileOps _ops;
        private readonly List<KeyValuePair<string, string>> _files;
        private readonly List<KeyValuePair<string, bool>> _folders, _empty;

        /// <param name="files">Each file with its stamp (see <see cref="IFileOps.Stamp"/>).</param>
        /// <param name="folders">Which folders were there, and which of them were empty.</param>
        internal DiskLook(IFileOps ops, IEnumerable<KeyValuePair<string, string>> files, FolderFacts folders)
        {
            _ops = ops;
            _files = files.ToList();
            _folders = folders.SeenThere();
            _empty = folders.SeenEmpty();
        }

        /// <summary>True when something is not as it was. Stops at the first difference.</summary>
        public bool AnythingChanged()
            => _files.Any(f => _ops.Stamp(f.Key) != f.Value) || _folders.Any(f => _ops.FolderExists(f.Key) != f.Value)
               || _empty.Any(f => _ops.IsEmptyFolder(f.Key) != f.Value);
    }
}
