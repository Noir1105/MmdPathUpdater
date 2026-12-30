using System.Text;
using MmdPathUpdater.Formats;
using Xunit;

namespace MmdPathUpdater.Tests
{
    public class ProjectFileTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        [Fact]
        public void Fingerprint_is_the_same_for_the_same_bytes_and_differs_otherwise()
        {
            byte[] a = { 1, 2, 3 };
            byte[] b = { 1, 2, 3 };
            byte[] c = { 1, 2, 4 };

            Assert.Equal(ProjectFile.FingerprintOf(a), ProjectFile.FingerprintOf(b));
            Assert.NotEqual(ProjectFile.FingerprintOf(a), ProjectFile.FingerprintOf(c));
        }

        [Fact]
        public void Japanese_text_can_be_stored_and_reads_back_identically()
        {
            const string location = @"C:\MMD\Models\サンプル\サンプル.pmx";

            Assert.True(ProjectFile.TryEncode(Japanese, location, out byte[] bytes, out string bad));
            Assert.Null(bad);
            Assert.Equal(location, ProjectFile.Decode(Japanese, bytes, 0, bytes.Length));
        }

        [Fact]
        public void Characters_MMD_cannot_read_are_reported_and_nothing_is_produced()
        {
            // An emoji and a Korean syllable do not exist in the Japanese character set.
            const string location = "C:\\MMD\\Models\\\U0001F600\\한.pmx";

            Assert.False(ProjectFile.TryEncode(Japanese, location, out byte[] bytes, out string bad));
            Assert.Null(bytes);
            Assert.Contains("\U0001F600", bad);
            Assert.Contains("한", bad);
        }

        [Fact]
        public void A_file_that_is_not_a_project_is_ignored()
        {
            Assert.Null(ProjectFile.Create(@"C:\MMD\readme.txt", Japanese));
        }
    }
}
