using System;
using System.IO;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// A real folder tree of empty files inside the Windows temporary folder, for the
    /// few tests that need the real disk. It is deleted again when the test ends.
    /// Nothing outside its own folder is touched.
    /// </summary>
    public sealed class FakeAssetTree : IDisposable
    {
        public FakeAssetTree()
        {
            Root = Path.Combine(Path.GetTempPath(), "MmdPathUpdaterTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        /// <summary>The top of the tree, e.g. C:\Users\me\AppData\Local\Temp\MmdPathUpdaterTests\1a2b...</summary>
        public string Root { get; }

        public string PathOf(string relative) => Path.Combine(Root, relative);

        /// <summary>Creates a file (and its folders). Returns its full location.</summary>
        public string Add(string relative, byte[] content = null)
        {
            string full = PathOf(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, content ?? new byte[0]);
            return full;
        }

        /// <summary>Moves a folder or file inside the tree, as a user reorganising would.</summary>
        public void Move(string fromRelative, string toRelative)
        {
            string from = PathOf(fromRelative);
            string to = PathOf(toRelative);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
            catch (IOException)
            {
                // A leftover temporary folder is harmless; never fail a test because of clean-up.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
