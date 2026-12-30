using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.Paths
{
    /// <summary>One change that "Apply fixes" would make.</summary>
    public sealed class PreviewLine
    {
        internal PreviewLine(string where, string oldLocation, string newLocation, int places)
        {
            Where = where;
            Old = oldLocation;
            New = newLocation;
            Places = places;
        }

        /// <summary>Where in the project the location is stored, or what kind of file it is.</summary>
        public string Where { get; }

        /// <summary>The location in the project now.</summary>
        public string Old { get; }

        /// <summary>The location it would be changed to.</summary>
        public string New { get; }

        /// <summary>How many places in this project the line stands for.</summary>
        public int Places { get; }
    }

    /// <summary>Everything "Apply fixes" would change in one file: a project, or a list of MMD Credit Manager.</summary>
    public sealed class PreviewProject
    {
        internal PreviewProject(string filePath, ProjectFile project = null)
        {
            FilePath = filePath;
            Project = project;
        }

        /// <summary>Null for a list of MMD Credit Manager.</summary>
        public ProjectFile Project { get; }

        public string FilePath { get; }

        public string FileName => PathText.FileName(FilePath);

        /// <summary>How many locations inside the file would be rewritten.</summary>
        public int Locations => PerPlace.Count;

        /// <summary>One line per different file: short, and enough to see where things are going.</summary>
        public List<PreviewLine> PerFile { get; } = new List<PreviewLine>();

        /// <summary>One line per place in the project: everything, for a careful check.</summary>
        public List<PreviewLine> PerPlace { get; } = new List<PreviewLine>();
    }

    /// <summary>
    /// Works out what "Apply fixes" would change, without changing anything, so the
    /// user can look it over first.
    /// It is made from the very list that saving uses, so the two cannot disagree.
    /// </summary>
    public static class Preview
    {
        public static List<PreviewProject> Build(RelocationSession session)
        {
            Dictionary<ProjectFile, Dictionary<PathField, string>> changes = session.ChangeList();
            var result = new List<PreviewProject>();

            foreach (ProjectFile project in session.Projects) // the order the user sees them in
            {
                if (!changes.TryGetValue(project, out Dictionary<PathField, string> wanted) || wanted.Count == 0) continue;
                var preview = new PreviewProject(project.FilePath, project);

                var perFile = new Dictionary<string, int>(StringComparer.Ordinal); // old location -> index in PerFile
                var counts = new List<int>();
                foreach (PathField field in project.Fields) // the order they are stored in
                {
                    if (!wanted.TryGetValue(field, out string newLocation)) continue;
                    preview.PerPlace.Add(new PreviewLine(Describe.Where(field), field.Text, newLocation, 1));

                    string key = PathText.Key(field.Text);
                    if (perFile.TryGetValue(key, out int index))
                    {
                        counts[index]++;
                    }
                    else
                    {
                        perFile[key] = counts.Count;
                        counts.Add(1);
                        preview.PerFile.Add(new PreviewLine(Strings.Of(field.Kind), field.Text, newLocation, 1));
                    }
                }

                for (int i = 0; i < counts.Count; i++)
                {
                    PreviewLine line = preview.PerFile[i];
                    if (counts[i] > 1) preview.PerFile[i] = new PreviewLine(line.Where, line.Old, line.New, counts[i]);
                }

                result.Add(preview);
            }

            return result;
        }

        /// <summary>What would change in a list of MMD Credit Manager: one line for each item that moved.</summary>
        internal static PreviewProject Of(string file, IEnumerable<IO.CreditMove> moves)
        {
            var preview = new PreviewProject(file);
            preview.PerPlace.AddRange(moves.Select(m => new PreviewLine(m.Name, m.OldFolder, m.NewFolder, 1)));
            preview.PerFile.AddRange(preview.PerPlace);
            return preview;
        }

        /// <summary>The preview as plain text, for the "Copy list" button.</summary>
        public static string AsText(IEnumerable<PreviewProject> projects, bool everyPlace)
        {
            var text = new StringBuilder();
            foreach (PreviewProject project in projects)
            {
                if (text.Length > 0) text.AppendLine();
                text.AppendLine(Strings.Get("Preview.Project", project.FilePath, project.Locations));

                foreach (PreviewLine line in everyPlace ? project.PerPlace : project.PerFile)
                {
                    text.Append("  ").Append(line.Where);
                    if (!everyPlace && line.Places > 1) text.Append("  x").Append(line.Places);
                    text.AppendLine();
                    text.Append("      ").AppendLine(line.Old);
                    text.Append("   -> ").AppendLine(line.New);
                }
            }

            return text.ToString();
        }

        /// <summary>How many locations would be rewritten in all.</summary>
        public static int TotalLocations(IEnumerable<PreviewProject> projects) => projects.Sum(p => p.Locations);
    }
}
