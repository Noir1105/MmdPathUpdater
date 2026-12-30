using System.Collections.Generic;
using System.Text;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// Makes a database the way MMD Credit Manager writes it: UTF-8 without a mark, Windows
    /// line breaks, two blanks in front of an entry, no line break at the end. All made up.
    /// </summary>
    internal sealed class CreditListBuilder
    {
        public const string Folder = @"C:\Tools\MMD Credit Manager";
        public const string File = Folder + @"\DataBase.xml";
        public const string Exe = Folder + @"\MMD Credit Manager ver2.0.exe";

        private const string Head = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<ArrayOfDataBase xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">";

        private const string Foot = "\r\n</ArrayOfDataBase>";

        private readonly List<string> _entries = new List<string>();

        public static string Entry(string path, string name, string author, string id, string type = "Models", string other = "")
            => "  <DataBase>\r\n" +
               "    <Path>" + path + "</Path>\r\n" +
               "    <Name>" + name + "</Name>\r\n" +
               "    <Type>" + type + "</Type>\r\n" +
               "    <Author>" + author + "</Author>\r\n" +
               "    <Credit>true</Credit>\r\n" +
               "    <Tree>false</Tree>\r\n" +
               "    <ID>" + id + "</ID>\r\n" +
               (other.Length == 0 ? "    <Other />\r\n" : "    <Other>" + other + "</Other>\r\n") +
               "  </DataBase>";

        public CreditListBuilder Add(string path, string name, string author, string id, string type = "Models", string other = "")
            => AddText(Entry(path, name, author, id, type, other));

        public CreditListBuilder AddText(string entry)
        {
            _entries.Add(entry);
            return this;
        }

        public string Text()
        {
            var text = new StringBuilder(Head);
            foreach (string entry in _entries) text.Append("\r\n").Append(entry);
            return text.Append(Foot).ToString();
        }

        public byte[] Build() => new UTF8Encoding(false).GetBytes(Text());

        /// <summary>
        /// The database that goes with <see cref="DanceStory"/>: three items that moved (one into
        /// a folder with another name), the stage that did not, and one nobody can find.
        /// </summary>
        public static CreditListBuilder Dance()
            => new CreditListBuilder()
                .Add(@"D:\Models\Miku", "Miku", "作者A / Author B", "td00001")
                .Add(@"D:\Effects\ikClut", "ikClut", "作者C", "sm00002", "Effects", "借用")
                .Add(@"D:\Stages\Stage", "Stage", "作者D", "nc00003", "Stages")
                .Add(@"D:\Effects\SvSSAO", "SvSSAO", "作者C", "なし", "Effects")
                .Add(@"D:\Gone\Hat", "Hat", "作者E", "im00004", "Accessory");

        /// <summary>The story's disk, with MMD Credit Manager on it.</summary>
        public static FakeFileOps Disk()
            => DanceStory.Disk().AddFile(File, Dance().Build()).AddFile(Exe);
    }
}
