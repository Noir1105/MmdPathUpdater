using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Goes through folders and everything inside them, each real folder once.
    ///
    /// A folder can be a link to another folder. Links are followed, because some
    /// people keep part of their library behind one, but only after all ordinary
    /// folders, and only into folders not seen yet. So a file is always met under its
    /// real location first and never twice, and links that point in a circle do no harm.
    ///
    ///   ordinary folders left? --yes--> seen before? --no--> hand it out, note what is inside
    ///        | no
    ///   links left? --yes--> points to a folder above itself? --yes--> leave it
    ///                                                         --no--> go on from where it points
    /// </summary>
    public sealed class FolderWalk
    {
        /// <summary>Deeper than any sensible folder tree.</summary>
        private const int MaxDepth = 40;

        private readonly IFileOps _ops;
        private readonly Func<string, bool> _skip;
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);

        private struct Place
        {
            public string Folder; // as the user sees it
            public string Real;   // where it really is
            public int Depth;
        }

        /// <param name="skip">Folders to leave out, with everything in them. Null for none.</param>
        public FolderWalk(IFileOps ops, Func<string, bool> skip = null)
        {
            _ops = ops;
            _skip = skip;
        }

        /// <summary>
        /// The given folders and all folders inside them, in name order. Folders handed out
        /// by an earlier call are not handed out again.
        /// </summary>
        public IEnumerable<string> Folders(IEnumerable<string> roots)
        {
            var waiting = new Stack<Place>();
            var links = new Queue<Place>();
            foreach (string root in roots.Reverse()) // the stack turns the order round
                waiting.Push(new Place { Folder = root, Real = _ops.RealFolder(root) });

            while (waiting.Count > 0 || links.Count > 0)
            {
                Place place;
                if (waiting.Count > 0)
                {
                    place = waiting.Pop();
                }
                else
                {
                    place = links.Dequeue();
                    string target = _ops.RealFolder(place.Folder);
                    if (PathText.Key(place.Real).StartsWith(PathText.Key(target) + "\\", StringComparison.Ordinal)) continue;
                    place.Real = target;
                }

                if (!_seen.Add(PathText.Key(place.Real))) continue;
                yield return place.Folder;

                if (place.Depth >= MaxDepth) continue;
                foreach (string sub in _ops.ListFolders(place.Folder).OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    if (_skip != null && _skip(sub)) continue;
                    var inside = new Place
                    {
                        Folder = sub,
                        Real = PathText.Join(place.Real, PathText.FileName(sub)),
                        Depth = place.Depth + 1
                    };
                    if (_ops.IsFolderLink(sub)) links.Enqueue(inside);
                    else waiting.Push(inside);
                }
            }
        }
    }
}
