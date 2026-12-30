using System.Collections.Generic;
using System.Text;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// Makes pretend .emm files for tests, laid out the way MikuMikuEffect writes them:
    /// "key = value" lines, Windows line breaks, and an empty line after every section.
    /// All locations used with it are invented; no real asset is involved.
    /// </summary>
    public sealed class EmmBuilder
    {
        private readonly List<string> _lines = new List<string>();
        private readonly Encoding _encoding;
        private string _lineBreak = "\r\n";
        private bool _sectionOpen;

        public EmmBuilder(Encoding encoding = null)
        {
            _encoding = encoding ?? Encoding.GetEncoding(932);
        }

        /// <summary>A small but complete file: two objects, one main effect with subsets, one extra tab.</summary>
        public static EmmBuilder Typical(Encoding encoding = null)
        {
            return new EmmBuilder(encoding)
                .Section("Info").Line("Version", "3")
                .Section("Object")
                    .Line("Acs1", @"C:\MMD\Effects\AutoLuminous\AutoLuminous.x")
                    .Line("Pmd2", @"C:\MMD\Models\Sample\sample.pmx")
                .Section("Effect")
                    .Line("Default", "none")
                    .Line("Pmd2", @"C:\MMD\Effects\Shader\full.fx")
                    .Line("Pmd2.show", "true")
                    .Line("Pmd2[0]", @"C:\MMD\Effects\Shader\skin.fx")
                    .Line("Pmd2[1]", "none")
                    .Line("Pmd2[2].show", "false")
                .Section("Effect@LightMap")
                    .Line("Owner", "Acs1")
                    .Line("Acs1.show", "false")
                    .Line("Pmd2", @"C:\MMD\Effects\Shader\shadow.fxsub")
                    .Line("Pmd2.show", "true");
        }

        public EmmBuilder Section(string name)
        {
            if (_sectionOpen) _lines.Add("");
            _lines.Add("[" + name + "]");
            _sectionOpen = true;
            return this;
        }

        public EmmBuilder Line(string key, string value)
        {
            _lines.Add(key + " = " + value);
            return this;
        }

        /// <summary>Adds a line exactly as given, for building broken files.</summary>
        public EmmBuilder Raw(string line)
        {
            _lines.Add(line);
            return this;
        }

        /// <summary>Uses bare LF line breaks, as files that passed through git sometimes have.</summary>
        public EmmBuilder WithUnixLineBreaks()
        {
            _lineBreak = "\n";
            return this;
        }

        public string BuildText()
        {
            var text = new StringBuilder();
            foreach (string line in _lines) text.Append(line).Append(_lineBreak);
            if (_sectionOpen) text.Append(_lineBreak); // empty line after the last section too
            return text.ToString();
        }

        public byte[] Build() => _encoding.GetBytes(BuildText());
    }
}
