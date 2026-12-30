using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// What is known about the folders of .mcmp files beyond the folder rules: the new place the
    /// user or a search chose for one, places the user threw out with "Clear fix", and places a
    /// search found that fit equally well.
    /// </summary>
    public sealed class FolderChoices
    {
        private readonly Dictionary<string, SavedFix> _chosen = new Dictionary<string, SavedFix>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _refused = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<string>> _offered = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        internal void Choose(string old, string place, FixedBy by)
        {
            string key = PathText.Key(old);
            _chosen[key] = new SavedFix { OriginalPath = PathText.Display(old), NewPath = PathText.Display(place), By = by.ToString() };
            _offered.Remove(key);
            if (_refused.TryGetValue(key, out List<string> places)) places.RemoveAll(p => PathText.Same(p, place));
        }

        internal void Refuse(string old, string place)
        {
            string key = PathText.Key(old);
            _chosen.Remove(key);
            if (!_refused.TryGetValue(key, out List<string> places)) _refused[key] = places = new List<string>();
            if (!places.Exists(p => PathText.Same(p, place))) places.Add(PathText.Display(place));
        }

        internal void Offer(string old, IReadOnlyList<string> places) => _offered[PathText.Key(old)] = places;

        internal IReadOnlyList<string> OfferedFor(string old)
            => _offered.TryGetValue(PathText.Key(old), out IReadOnlyList<string> places) ? places : new string[0];

        internal string ChosenFor(string old) => _chosen.TryGetValue(PathText.Key(old), out SavedFix fix) ? fix.NewPath : null;

        internal FixedBy ChosenBy(string old)
            => _chosen.TryGetValue(PathText.Key(old), out SavedFix fix) && Enum.TryParse(fix.By, out FixedBy by) ? by : FixedBy.None;

        internal bool IsRefused(string old, string place)
            => _refused.TryGetValue(PathText.Key(old), out List<string> places) && places.Exists(p => PathText.Same(p, place));

        /// <summary>The user asks for these rules by name: they may propose again what was thrown out before.</summary>
        internal void AllowAgain(IEnumerable<MappingRule> rules)
        {
            foreach (MappingRule rule in rules)
            foreach (KeyValuePair<string, List<string>> refused in _refused)
            {
                string place = rule.ApplyToFolder(refused.Key);
                if (place != null) refused.Value.RemoveAll(p => PathText.Same(p, place));
            }
        }

        // ---- Kept with the session --------------------------------------------------------

        internal List<SavedFix> Chosen() => _chosen.Values.ToList();

        internal List<SavedFix> Refused()
            => _refused.SelectMany(r => r.Value.Select(place => new SavedFix { OriginalPath = r.Key, NewPath = place })).ToList();

        internal void Restore(IEnumerable<SavedFix> chosen, IEnumerable<SavedFix> refused)
        {
            foreach (SavedFix fix in Whole(refused)) Refuse(fix.OriginalPath, fix.NewPath);
            foreach (SavedFix fix in Whole(chosen).Where(f => NetworkPlaces.MayLookAt(f.NewPath))) Choose(fix.OriginalPath, fix.NewPath, Enum.TryParse(fix.By, out FixedBy by) ? by : FixedBy.You);
        }

        private static IEnumerable<SavedFix> Whole(IEnumerable<SavedFix> fixes)
            => (fixes ?? new SavedFix[0]).Where(f => f != null && !string.IsNullOrWhiteSpace(f.OriginalPath) && !string.IsNullOrWhiteSpace(f.NewPath));

        // ---- Shown among the files --------------------------------------------------------

        /// <summary>
        /// The folders of the .mcmp files as rows for the list of files, so that everything that works
        /// for a missing file works for them. Left out are those that a file in the list already stands
        /// for: once that file is fixed, its folder follows by itself.
        /// </summary>
        internal List<PathRow> Rows(IEnumerable<CreditProject> files, IEnumerable<PathRow> projectRows, IReadOnlyList<MappingRule> rules)
        {
            HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal), done = new HashSet<string>(StringComparer.Ordinal);
            foreach (PathRow row in projectRows)
            {
                if (!PathText.IsFull(row.OriginalPath)) continue;
                HashSet<string> above = row.NeedsAttention ? missing : row.Status == RowStatus.Fixed ? done : null;
                if (above == null) continue;
                string[] parts = PathText.Split(PathText.Key(row.OriginalPath));
                for (int keep = parts.Length - 1; keep > 0; keep--)
                    if (!above.Add(PathText.Join(parts.Take(keep)))) break; // and so are those above it
            }

            var rows = new Dictionary<string, PathRow>(StringComparer.Ordinal);
            var inOrder = new List<PathRow>();
            void Put(string old, string now, bool onServer = false)
            {
                string key = PathText.Key(old);
                if (!rows.TryGetValue(key, out PathRow row))
                {
                    if ((now == null ? missing : done).Contains(key) && !_chosen.ContainsKey(key)) return;
                    rows[key] = row = new PathRow("folder|" + key, PathText.Display(old), PathKind.Folder, false) { WasMissing = true, NewPath = now };
                    inOrder.Add(row);
                    row.Candidates = now == null ? OfferedFor(old) : new string[0];
                    row.Status = now != null ? RowStatus.Fixed : row.Candidates.Count > 0 ? RowStatus.NeedsChoice : onServer ? RowStatus.Unknown : RowStatus.Missing;
                    row.OnServer = onServer;
                    if (now != null)
                        row.FixedBy = PathText.Same(ChosenFor(old), now) ? ChosenBy(old)
                            : rules.Any(r => r.On && PathText.Same(r.ApplyToFolder(old), now)) ? FixedBy.Rule : FixedBy.None;
                }

                row.Items++;
            }

            foreach (CreditProject file in files)
            {
                foreach (string old in file.NotFound) Put(old, null);
                foreach (string old in file.NotChecked) Put(old, null, onServer: true);
                foreach (CreditMove move in file.Moves) Put(move.OldFolder, move.NewFolder);
            }

            return inOrder;
        }
    }
}
