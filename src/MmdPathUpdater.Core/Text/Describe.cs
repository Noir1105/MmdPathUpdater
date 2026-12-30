using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// Puts into words what the lists on the main screen show: one row, one project,
    /// the totals. Kept apart from the screens so the wording can be tested.
    /// </summary>
    public static class Describe
    {
        /// <summary>The status of a file: "Missing", "Fixed (rule)", "Choose one"...</summary>
        public static string Status(PathRow row)
            => row.Status == RowStatus.Fixed ? Strings.Of(row.FixedBy) : Strings.Of(row.Status);

        /// <summary>
        /// What the "New location" column says: the chosen file, how many files could fit,
        /// or why the chosen file cannot be used. Empty when there is nothing to say.
        /// </summary>
        public static string NewLocation(PathRow row)
        {
            switch (row.Status)
            {
                case RowStatus.Fixed:
                    return row.NewPath ?? "";
                case RowStatus.NeedsChoice:
                    return Strings.Get(row.IsFolder ? "Fix.Candidates.Folder" : "Fix.Candidates", row.Candidates.Count);
                case RowStatus.Problem:
                    return row.Problem == null ? "" : Strings.Say(row.Problem);
                default:
                    return "";
            }
        }

        /// <summary>
        /// Extra explanation for a row, shown when the mouse rests on it. Empty for
        /// rows that explain themselves.
        /// </summary>
        public static string Tip(PathRow row)
        {
            if (row.Status == RowStatus.Unknown)
                return row.OnServer ? Strings.Get("Row.OnServer.Tip") : Strings.Get("Row.Unknown.Tip");
            if (row.Problem == null) return "";
            string action = Strings.WhatToDo(row.Problem);
            return Strings.Say(row.Problem) + (action.Length == 0 ? "" : Environment.NewLine + Strings.Get("Common.WhatToDo", action));
        }

        /// <summary>
        /// The status of a project in a few words: that it cannot be read, or how much is
        /// left to do. The whole explanation for one that cannot be read is in
        /// <see cref="ProjectTip"/>; a list has no room for it.
        /// </summary>
        public static string Project(RelocationSession session, ProjectFile project)
            => Project(project, session.Tally()[project]);

        public static string Project(ProjectFile project, ProjectTally tally)
        {
            if (!project.CanBeChanged)
            {
                bool old = project.LoadProblem != null
                           && (project.LoadProblem.Code == ProblemCode.OldFormat || project.LoadProblem.Code == ProblemCode.OldEffectFile);
                return Strings.Get(old ? "Project.CannotRead.Old" : "Project.CannotRead");
            }

            int missing = tally.Missing;
            int done = tally.Fixed;
            if (missing == 0) return Strings.Get(done == 0 ? "Project.Ok" : "Project.Ready");
            return done == 0 ? Strings.Get("Project.Missing", missing) : Strings.Get("Project.Partly", done, missing);
        }

        /// <summary>Why a project cannot be read and what to do about it. Empty for one that can.</summary>
        public static string ProjectTip(ProjectFile project)
        {
            if (project.CanBeChanged || project.LoadProblem == null) return "";
            return Strings.Say(project.LoadProblem) + Environment.NewLine
                   + Strings.Get("Common.WhatToDo", Strings.WhatToDo(project.LoadProblem));
        }

        /// <summary>The status of a .mcmp file: how many of its folders will be updated or cannot be found.</summary>
        public static string Credits(IO.CreditProject file)
        {
            if (file.State == IO.CreditState.NoList) return Strings.Get("Credits.Status.Gone");
            if (file.State == IO.CreditState.CannotRead) return Strings.Get("Project.CannotRead");
            if (file.NotFound.Count == 0)
                return file.Moves.Count == 0 ? (file.NotChecked.Count == 0 ? Strings.Get("Credits.Status.Ok") : Strings.Of(RowStatus.Unknown)) : Strings.Get("Credits.Status.Update", file.Moves.Count);
            return file.Moves.Count == 0
                ? Strings.Get("Credits.Status.NotFound", file.NotFound.Count)
                : Strings.Get("Credits.Status.Both", file.Moves.Count, file.NotFound.Count);
        }

        /// <summary>Which folders of a .mcmp file cannot be found, or why it cannot be read. Empty when there is nothing to add.</summary>
        public static string CreditsTip(IO.CreditProject file)
        {
            const int listed = 10;
            if (file.State == IO.CreditState.CannotRead) return Strings.Get("Credits.CannotRead");
            if (file.NotFound.Count == 0) return "";
            string folders = string.Join(Environment.NewLine, file.NotFound.Take(listed));
            if (file.NotFound.Count > listed) folders += Environment.NewLine + Strings.Get("Common.More", file.NotFound.Count - listed);
            return Strings.Get("Credits.Status.NotFound.Tip", folders);
        }

        /// <summary>The line of totals under the lists.</summary>
        /// <param name="folders">The folders of .mcmp files that are in the list too.</param>
        public static string Summary(RelocationSession session, IReadOnlyList<PathRow> folders = null)
        {
            List<PathRow> rows = session.Rows.Concat(folders ?? new PathRow[0]).ToList();
            if (session.Projects.Count == 0 && rows.Count == 0) return Strings.Get("Fix.Summary.Empty");

            int wereMissing = 0, stillMissing = 0, done = 0;
            foreach (PathRow row in rows)
            {
                if (row.Status == RowStatus.Fixed) done++;
                if (row.WasMissing) wereMissing++;
                if (row.NeedsAttention) stillMissing++;
            }

            return Strings.Get("Fix.Summary", rows.Count, wereMissing, done, stillMissing);
        }

        /// <summary>
        /// Where in a project a location is stored, in the user's language where that is
        /// possible: "Model 2: Miku" for a .pmm, "[Effect@LightMap] Pmd3" for a .emm
        /// (those are the effect file's own words and stay as they are).
        /// </summary>
        public static string Where(PathField field)
        {
            string label = field.Label ?? "";

            if (field.Owner.Type == ProjectType.Emm)
            {
                int at = label.IndexOf(" in [", StringComparison.Ordinal);
                return at > 0 && label.EndsWith("]", StringComparison.Ordinal)
                    ? label.Substring(at + 4) + " " + label.Substring(0, at)
                    : label;
            }

            // The reader labels slots in English ("Model 2: Miku"). Swap the first word for the user's.
            string kind = Strings.Of(field.Kind);
            int space = label.IndexOf(' ');
            int colon = label.IndexOf(": ", StringComparison.Ordinal);
            return space > 0 && colon > space ? kind + label.Substring(space) : kind;
        }
    }
}
