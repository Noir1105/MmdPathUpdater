using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MmdPathUpdater.IO;

namespace MmdPathUpdater.Paths
{
    public enum FindKind
    {
        NotFound,

        /// <summary>One file fits, or one fits clearly better than the others.</summary>
        Match,

        /// <summary>Several files fit equally well; the user has to choose.</summary>
        Choose
    }

    public sealed class IndexResult
    {
        public IndexResult(FindKind kind, IReadOnlyList<string> candidates)
        {
            Kind = kind;
            Candidates = candidates;
        }

        public FindKind Kind { get; }

        /// <summary>Possible files, best first. Empty when nothing was found.</summary>
        public IReadOnlyList<string> Candidates { get; }

        public string Best => Candidates.Count > 0 ? Candidates[0] : null;
    }

    /// <summary>
    /// The "phone book": file name -> where files with that name are, built by walking
    /// the user's asset folders once.
    ///
    /// Only names that are being looked for are remembered, so memory stays small
    /// even for a very large library. Folders that cannot be opened are skipped.
    /// </summary>
    public sealed class FileIndex
    {
        private readonly IFileOps _ops;
        private readonly Dictionary<string, List<string>> _byName =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> _foldersByName =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public FileIndex(IFileOps ops)
        {
            _ops = ops;
        }

        /// <summary>How many files were looked at in total.</summary>
        public int FilesSeen { get; private set; }

        public bool IsEmpty => _byName.Count == 0;

        public void Clear()
        {
            _byName.Clear();
            _foldersByName.Clear();
            FilesSeen = 0;
        }

        /// <summary>
        /// Walks the folders and remembers where files with the wanted names are.
        /// Can be called again with more folders; results add up.
        /// </summary>
        /// <param name="folders">The folders to walk, including everything inside them.</param>
        /// <param name="wantedLocations">The missing locations. Only their file names are used.</param>
        /// <param name="cancel">Lets the user stop a long walk.</param>
        /// <param name="progress">Called now and then with the number of files seen so far.</param>
        /// <param name="wantedFolders">Missing folders, looked for by name in the same walk.</param>
        public void Build(IEnumerable<string> folders, IEnumerable<string> wantedLocations,
                          CancellationToken cancel = default(CancellationToken), Action<int> progress = null, IEnumerable<string> wantedFolders = null)
        {
            HashSet<string> wanted = Names(wantedLocations), wantedToo = Names(wantedFolders);
            if (wanted.Count + wantedToo.Count == 0) return;

            List<string> roots = (folders ?? new string[0]).Select(PathText.Display)
                .Where(f => f.Length > 0 && _ops.FolderExists(f)).ToList();

            foreach (string folder in new FolderWalk(_ops).Folders(roots))
            {
                cancel.ThrowIfCancellationRequested();
                if (wantedToo.Contains(PathText.FileName(folder))) Note(_foldersByName, folder);

                foreach (string file in _ops.ListFiles(folder))
                {
                    FilesSeen++;
                    if (progress != null && FilesSeen % 500 == 0) progress(FilesSeen);

                    if (wanted.Contains(PathText.FileName(file))) Note(_byName, file);
                }
            }

            progress?.Invoke(FilesSeen);
        }

        private static HashSet<string> Names(IEnumerable<string> locations)
            => new HashSet<string>((locations ?? new string[0]).Select(PathText.FileName).Where(n => n.Length > 0), StringComparer.OrdinalIgnoreCase);

        private static void Note(Dictionary<string, List<string>> byName, string location)
        {
            string name = PathText.FileName(location), tidy = PathText.Normalize(location);
            if (!byName.TryGetValue(name, out List<string> places)) byName[name] = places = new List<string>();
            if (!places.Exists(p => PathText.Same(p, tidy))) places.Add(tidy);
        }

        /// <summary>
        /// Looks up a missing file by name. When several files share the name, the one whose
        /// folders look most like the old location wins; an exact tie is left to the user.
        /// </summary>
        public IndexResult Find(string oldLocation)
        {
            if (!_byName.TryGetValue(PathText.FileName(oldLocation), out List<string> places))
                return new IndexResult(FindKind.NotFound, new string[0]);

            // Found by an earlier search and moved since: no longer a place to offer.
            places.RemoveAll(p => !_ops.FileExists(p));
            return Best(oldLocation, places);
        }

        /// <summary>
        /// The same for a folder. One that lies inside another of the same name is passed over, as
        /// long as it does not fit better: unpacking often gives "Miku\Miku", and the item is all of it.
        /// </summary>
        public IndexResult FindFolder(string oldFolder)
        {
            if (!_foldersByName.TryGetValue(PathText.FileName(oldFolder), out List<string> known))
                return new IndexResult(FindKind.NotFound, new string[0]);

            string[] old = PathText.Split(oldFolder);
            Func<string, int> score = p => PathText.MatchingTrailingParts(old, PathText.Split(p));
            List<string> places = known.Where(p => !PathText.Same(p, oldFolder) && _ops.FolderExists(PathText.Display(p))).ToList();
            places = places.Where(p => !places.Exists(outer => PathText.IsInside(p, outer) && score(outer) >= score(p))).ToList();
            return Best(oldFolder, places);
        }

        private static IndexResult Best(string oldLocation, List<string> places)
        {
            if (places.Count == 0) return new IndexResult(FindKind.NotFound, new string[0]);

            if (places.Count == 1) return new IndexResult(FindKind.Match, places.ToArray());

            string[] oldParts = PathText.Split(oldLocation);
            var scored = places
                .Select(p => new { Place = p, Score = PathText.MatchingTrailingParts(oldParts, PathText.Split(p)) })
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Place, StringComparer.OrdinalIgnoreCase)
                .ToList();

            bool clearWinner = scored[0].Score > scored[1].Score;
            return new IndexResult(clearWinner ? FindKind.Match : FindKind.Choose,
                                   scored.Select(x => x.Place).ToArray());
        }
    }
}
