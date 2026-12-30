using System.Text;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using Xunit;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// Files for tests that only care about which locations are in them. Meant for "using static".
    /// </summary>
    internal static class Made
    {
        /// <summary>A project with these models.</summary>
        public static byte[] Pmm(params string[] models)
        {
            var pmm = new PmmBuilder();
            foreach (string model in models) pmm.Models.Add(new PmmBuilder.Model { Name = PathText.FileName(model), Path = model });
            return pmm.Build();
        }

        /// <summary>A .mcmp file with an item for each of these folders.</summary>
        public static byte[] Items(params string[] folders)
        {
            var items = new CreditProjectBuilder();
            foreach (string folder in folders) items.Add(folder, PathText.FileName(folder), "Old", "a", "b");
            return items.Build();
        }

        /// <summary>A database with an entry for each of these folders.</summary>
        public static byte[] Entries(params string[] folders)
        {
            var list = new CreditListBuilder();
            foreach (string folder in folders) list.Add(folder, PathText.FileName(folder), "a", "b");
            return list.Build();
        }

        /// <summary>
        /// Changes a location in one of the program's own files. This is how a test gets a server into
        /// the notes of an update: earlier versions wrote such notes, this one never does.
        /// </summary>
        public static void Rewrite(FakeFileOps disk, string file, string from, string to)
        {
            string text = Encoding.UTF8.GetString(disk.Get(file)), old = from.Replace(@"\", @"\\");
            Assert.Contains(old, text);
            disk.AddFile(file, Encoding.UTF8.GetBytes(text.Replace(old, to.Replace(@"\", @"\\"))));
        }

        /// <summary>For Started: MMD Credit Manager is known, and its database is to be updated too.</summary>
        public static void WithDatabase(Settings settings)
        {
            settings.CreditManagerFolder = CreditListBuilder.Folder;
            settings.UpdateDatabase = true;
        }
    }
}
