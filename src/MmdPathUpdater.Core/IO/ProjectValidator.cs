using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Answers one question: "is this changed project file safe to open?"
    ///
    /// The same checks run twice for every save: on the new contents while they are
    /// still only in memory, and again on what was actually written to disk. In short,
    /// the file must read completely, and it must be byte-for-byte the same as the
    /// original except for the locations that were meant to change.
    ///
    /// The answers are technical notes for the log file. What the user reads is
    /// decided by whoever calls this (SafeWriter), in plain words.
    /// </summary>
    public static class ProjectValidator
    {
        /// <summary>
        /// Compares changed contents with the original. Returns an empty list when every
        /// check passes; otherwise one note per failed check.
        /// </summary>
        public static List<string> Check(ProjectFile project, byte[] original, byte[] changed,
                                         IReadOnlyDictionary<PathField, string> changes)
        {
            var failures = new List<string>();
            if (original == null || changed == null || changes == null)
            {
                failures.Add("nothing to compare");
                return failures;
            }

            if (project.Type == ProjectType.Pmm) CheckPmm(project, original, changed, changes, failures);
            else CheckEmm(project, original, changed, changes, failures);
            return failures;
        }

        // ---- .pmm ----------------------------------------------------------------------

        private static void CheckPmm(ProjectFile project, byte[] original, byte[] changed,
                                     IReadOnlyDictionary<PathField, string> changes, List<string> failures)
        {
            var before = new PmmFile(project.FilePath, project.Encoding);
            before.Parse(original);
            if (!before.CanBeChanged)
            {
                failures.Add("the original does not read: " + before.LoadProblem.Detail);
                return;
            }

            // 1. Reads back completely, with the same number of models and accessories.
            var after = new PmmFile(project.FilePath, project.Encoding);
            after.Parse(changed);
            if (!after.CanBeChanged)
            {
                failures.Add("does not read back: " + after.LoadProblem.Detail);
                return;
            }

            if (after.ModelCount != before.ModelCount || after.AccessoryCount != before.AccessoryCount)
                failures.Add("the number of models or accessories changed");

            // 2. Same size.
            if (changed.Length != original.Length)
                failures.Add("the size changed from " + original.Length + " to " + changed.Length);

            if (!before.SlotOffsets.SequenceEqual(after.SlotOffsets))
                failures.Add("the slots are not where they were");

            var known = new HashSet<int>(before.SlotOffsets);
            var touched = new HashSet<int>();
            foreach (PathField field in changes.Keys)
            {
                if (!known.Contains(field.Offset)) failures.Add("'" + field.Label + "' is not a slot of this file");
                else touched.Add(field.Offset);
            }

            if (failures.Count > 0) return;

            // 3. Every byte outside the changed slots is identical.
            long stray = PmmFile.FirstDifferenceOutsideSlots(original, changed, touched);
            if (stray >= 0) failures.Add("a byte outside the changed slots differs, at position " + stray);

            // 4. Every changed slot holds exactly the intended location, then zeros.
            foreach (KeyValuePair<PathField, string> change in changes)
            {
                PathField field = change.Key;
                if (!ProjectFile.TryEncode(project.Encoding, change.Value, out byte[] expected, out _)
                    || expected.Length == 0 || expected.Length > ProjectFile.MaxPathBytes)
                {
                    failures.Add("'" + field.Label + "': the intended location cannot be stored");
                    continue;
                }

                for (int i = 0; i < PmmFile.SlotSize; i++)
                {
                    byte wanted = i < expected.Length ? expected[i] : (byte)0;
                    if (changed[field.Offset + i] == wanted) continue;
                    failures.Add("'" + field.Label + "' does not hold the intended location");
                    break;
                }
            }

            if (after.Fields.Count != before.Fields.Count)
                failures.Add("the number of locations changed");
        }

        // ---- .emm ----------------------------------------------------------------------

        private static void CheckEmm(ProjectFile project, byte[] original, byte[] changed,
                                     IReadOnlyDictionary<PathField, string> changes, List<string> failures)
        {
            var before = new EmmFile(project.FilePath, project.Encoding);
            before.Parse(original);
            if (!before.CanBeChanged)
            {
                failures.Add("the original does not read: " + before.LoadProblem.Detail);
                return;
            }

            // 1. The structure MikuMikuEffect expects (no empty value, sections in place).
            var after = new EmmFile(project.FilePath, project.Encoding);
            after.Parse(changed);
            if (!after.CanBeChanged)
            {
                failures.Add("does not read back: " + after.LoadProblem.Detail);
                return;
            }

            // 2. Same number of lines.
            List<EmmFile.LineSpan> oldLines = EmmFile.SplitLines(original);
            List<EmmFile.LineSpan> newLines = EmmFile.SplitLines(changed);
            if (oldLines.Count != newLines.Count)
            {
                failures.Add("the number of lines changed from " + oldLines.Count + " to " + newLines.Count);
                return;
            }

            var changeOnLine = new Dictionary<int, KeyValuePair<PathField, string>>();
            foreach (KeyValuePair<PathField, string> change in changes)
            {
                PathField field = change.Key;
                bool belongs = field.Line >= 0 && field.Line < oldLines.Count && !changeOnLine.ContainsKey(field.Line)
                               && field.Offset >= oldLines[field.Line].Start
                               && field.Offset + field.Length <= oldLines[field.Line].End;
                if (!belongs) failures.Add("'" + field.Label + "' is not a value of this file");
                else changeOnLine[field.Line] = change;
            }

            if (failures.Count > 0) return;

            var readBack = new Dictionary<int, PathField>();
            foreach (PathField field in after.Fields) readBack[field.Line] = field;

            for (int i = 0; i < oldLines.Count; i++)
            {
                // A line here includes its line break, so those are compared too.
                int oldStart = oldLines[i].Start;
                int oldNext = i + 1 < oldLines.Count ? oldLines[i + 1].Start : original.Length;
                int newStart = newLines[i].Start;
                int newNext = i + 1 < newLines.Count ? newLines[i + 1].Start : changed.Length;

                if (!changeOnLine.TryGetValue(i, out KeyValuePair<PathField, string> change))
                {
                    // 2. Every unchanged line is identical.
                    if (oldNext - oldStart != newNext - newStart
                        || !Same(original, oldStart, changed, newStart, oldNext - oldStart))
                    {
                        failures.Add("line " + (i + 1) + " changed, but was not meant to");
                        return; // everything after this would be reported too; one note is enough
                    }

                    continue;
                }

                // 3. A changed line is the old line with exactly the value replaced.
                PathField slot = change.Key;
                if (!ProjectFile.TryEncode(project.Encoding, change.Value, out byte[] expected, out _) || expected.Length == 0)
                {
                    failures.Add("line " + (i + 1) + ": the intended location cannot be stored");
                    continue;
                }

                int head = slot.Offset - oldStart;                 // "Pmd1 = "
                int tailStart = slot.Offset + slot.Length;         // what follows the value, with the line break
                int tail = oldNext - tailStart;
                bool asIntended =
                    newNext - newStart == head + expected.Length + tail
                    && Same(original, oldStart, changed, newStart, head)
                    && Same(expected, 0, changed, newStart + head, expected.Length)
                    && Same(original, tailStart, changed, newStart + head + expected.Length, tail);
                if (!asIntended)
                {
                    failures.Add("line " + (i + 1) + " does not hold the intended location");
                    continue;
                }

                if (newLines[i].End - newLines[i].Start > EmmFile.MaxLineBytes)
                    failures.Add("line " + (i + 1) + " is longer than MikuMikuEffect reads");

                if (!readBack.TryGetValue(i, out PathField read) || !string.Equals(read.Text, change.Value, StringComparison.Ordinal))
                    failures.Add("line " + (i + 1) + " does not read back as the intended location");
            }

            if (after.Fields.Count != before.Fields.Count)
                failures.Add("the number of locations changed");
        }

        private static bool Same(byte[] a, int aStart, byte[] b, int bStart, int count)
        {
            if (count < 0 || aStart < 0 || bStart < 0 || aStart + count > a.Length || bStart + count > b.Length) return false;
            for (int i = 0; i < count; i++)
                if (a[aStart + i] != b[bStart + i]) return false;
            return true;
        }

        // ---- A .pmm together with its .emm ---------------------------------------------

        /// <summary>
        /// The effect file lists the models and accessories its settings belong to. Each
        /// should also be in the project, by location or, failing that, by file name.
        /// Returns a warning naming the ones that are not, or null when all is well.
        /// </summary>
        public static Problem CheckPair(ProjectFile pmm, ProjectFile emm)
        {
            if (pmm == null || emm == null || !pmm.CanBeChanged || !emm.CanBeChanged) return null;

            var locations = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PathField field in pmm.Fields)
            {
                if (field.Kind != PathKind.Model && field.Kind != PathKind.Accessory) continue;
                locations.Add(PathText.Key(field.Text));
                names.Add(PathText.FileName(field.Text));
            }

            var unknown = new List<string>();
            foreach (PathField field in emm.Fields)
            {
                // In an effect file only the [Object] section holds models and accessories.
                if (field.Kind != PathKind.Model && field.Kind != PathKind.Accessory) continue;
                if (locations.Contains(PathText.Key(field.Text)) || names.Contains(PathText.FileName(field.Text))) continue;
                unknown.Add(field.Label + " = " + field.Text);
            }

            return unknown.Count == 0
                ? null
                : Problem.Warning(ProblemCode.UnknownModelInEffects, emm.FilePath, string.Join("; ", unknown), unknown.Count);
        }

        /// <summary>Runs <see cref="CheckPair"/> for every .pmm that has its .emm loaded as well.</summary>
        public static List<Problem> CheckPairs(IEnumerable<ProjectFile> projects)
        {
            var problems = new List<Problem>();
            var byName = new Dictionary<string, ProjectFile>(StringComparer.Ordinal);
            List<ProjectFile> all = projects.Where(p => p != null).ToList();

            foreach (ProjectFile project in all)
                if (project.Type == ProjectType.Pmm) byName[PairKey(project)] = project;

            foreach (ProjectFile project in all)
            {
                if (project.Type != ProjectType.Emm || !byName.TryGetValue(PairKey(project), out ProjectFile pmm)) continue;
                Problem problem = CheckPair(pmm, project);
                if (problem != null) problems.Add(problem);
            }

            return problems;
        }

        /// <summary>A .pmm and a .emm belong together when they sit in the same folder under the same name.</summary>
        private static string PairKey(ProjectFile project)
            => PathText.Key(Path.Combine(project.Folder ?? "", Path.GetFileNameWithoutExtension(project.FilePath) ?? ""));
    }
}
