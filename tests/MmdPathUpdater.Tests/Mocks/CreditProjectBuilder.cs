using System.Collections.Generic;
using System.Text;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// Makes a project file of MMD Credit Manager (.mcmp) the way that program writes it.
    /// All made up.
    /// </summary>
    internal sealed class CreditProjectBuilder
    {
        /// <summary>Not beside the project: these files may be anywhere.</summary>
        public const string Folder = @"C:\Videos\Credits";
        public const string File = Folder + @"\dance.mcmp";

        private const string Head = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
            "<ArrayOfEMMData xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">";

        private readonly List<string> _items = new List<string>();

        public CreditProjectBuilder Add(string path, string fileName, string type, string author, string id)
        {
            _items.Add("  <EMMData>\r\n" +
                       (path.Length == 0 ? "    <Path />\r\n" : "    <Path>" + path + "</Path>\r\n") +
                       "    <ButtonText>...</ButtonText>\r\n" +
                       "    <FileName>" + fileName + "</FileName>\r\n" +
                       "    <Type>" + type + "</Type>\r\n" +
                       (author.Length == 0 ? "    <Author />\r\n" : "    <Author>" + author + "</Author>\r\n") +
                       "    <Credit>true</Credit>\r\n" +
                       "    <Tree>false</Tree>\r\n" +
                       "    <Other />\r\n" +
                       "    <ID>" + id + "</ID>\r\n" +
                       "    <EMMPath>\r\n" +
                       "      <string>dance.emm</string>\r\n" +
                       "    </EMMPath>\r\n" +
                       "    <IDButtonIsAble>false</IDButtonIsAble>\r\n" +
                       "    <PathButtonIsAble>true</PathButtonIsAble>\r\n" +
                       "    <IsRowVisible>Visible</IsRowVisible>\r\n" +
                       "  </EMMData>");
            return this;
        }

        public string Text()
        {
            var text = new StringBuilder(Head);
            foreach (string item in _items) text.Append("\r\n").Append(item);
            return text.Append("\r\n</ArrayOfEMMData>").ToString();
        }

        public byte[] Build() => new UTF8Encoding(false).GetBytes(Text());

        /// <summary>
        /// What goes with <see cref="DanceStory"/>: an effect that moved, a model whose folder has
        /// another name now, a stage that did not move, one nobody can find, and one without a folder.
        /// </summary>
        public static CreditProjectBuilder Dance()
            => new CreditProjectBuilder()
                .Add(@"D:\Effects\ikClut", "ikClut", "Effects", "作者C", "sm00002")
                .Add(@"D:\Models\Miku", "Miku", "Models", "作者A / Author B", "td00001")
                .Add(@"D:\Stages\Stage", "Stage", "Stages", "作者D", "nc00003")
                .Add(@"D:\Gone\Hat", "Hat", "Gone", "作者E", "im00004")
                .Add("", "Handmade", "", "", "");

        /// <summary>The same after everything was brought up to date.</summary>
        public static string DanceAfterwards()
            => Dance().Text().Replace(@"D:\Effects\ikClut", @"E:\MMD\Effects\ikClut").Replace(@"D:\Models\Miku", @"E:\MMD\Characters\Miku")
                      .Replace("<Type>Models<", "<Type>Characters<");
    }
}
