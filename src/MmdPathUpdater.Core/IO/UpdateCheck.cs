using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    public enum UpdateAnswer
    {
        /// <summary>This is the newest version.</summary>
        UpToDate,

        /// <summary>A newer version has been released.</summary>
        Newer,

        /// <summary>The project page could not be asked, or its answer was not understood.</summary>
        Failed
    }

    /// <summary>
    /// "Check for updates" on the About page, and the same question at the start of the
    /// program for a user who turned that on in Settings. It asks
    /// one thing ("what is the newest release?") and sends nothing about the user or their files.
    ///
    ///   ask the project page --> could not be reached? ------------> Failed
    ///        |
    ///   find the version name in the answer --> none? --------------> Failed
    ///        |
    ///   newer than this program? --yes--> Newer      --no--> UpToDate
    /// </summary>
    public static class UpdateCheck
    {
        private static readonly Regex Tag = new Regex(
            "\"tag_name\"\\s*:\\s*\"[vV]?([0-9][0-9A-Za-z.\\-]{0,40})\"", RegexOptions.CultureInvariant);

        /// <param name="address">Where the newest release is described.</param>
        /// <param name="current">The version of this program.</param>
        /// <param name="fetch">Gets the text at an address; may throw. Replaced in tests, so no test uses the network.</param>
        /// <param name="newest">The newest version's number, when one was found.</param>
        public static UpdateAnswer Look(string address, string current, Func<string, string> fetch, out string newest)
        {
            newest = null;
            if (string.IsNullOrWhiteSpace(address) || fetch == null) return UpdateAnswer.Failed;

            string answer;
            try
            {
                answer = fetch(address);
            }
            catch (Exception)
            {
                return UpdateAnswer.Failed; // no connection, a time-out, a page that is gone: all the same to the user
            }

            newest = VersionIn(answer);
            if (newest == null) return UpdateAnswer.Failed;
            return AppInfo.IsNewer(newest, current) ? UpdateAnswer.Newer : UpdateAnswer.UpToDate;
        }

        /// <summary>
        /// Gets the text at a web address: the real "fetch" for <see cref="Look"/>. It asks
        /// for that one page and says only which program is asking. Throws when the page
        /// cannot be had; Look turns that into "Failed".
        /// </summary>
        public static string Download(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri page) || page.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("not a secure web address", nameof(address));

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; // older Windows does not offer it by itself

            var request = (HttpWebRequest)WebRequest.Create(page);
            request.UserAgent = AppInfo.Name.Replace(" ", "");
            request.Accept = "application/json";
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            request.AllowAutoRedirect = true;

            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (var reader = new StreamReader(stream ?? Stream.Null, Encoding.UTF8))
            {
                // A release description is a few thousand letters. Far more than that is not one.
                var text = new char[256 * 1024];
                int length = reader.ReadBlock(text, 0, text.Length);
                return new string(text, 0, length);
            }
        }

        /// <summary>The version named in a release description, without its leading "v". Null when there is none.</summary>
        public static string VersionIn(string releaseDescription)
        {
            if (string.IsNullOrEmpty(releaseDescription)) return null;
            Match match = Tag.Match(releaseDescription);
            return match.Success ? match.Groups[1].Value : null;
        }
    }
}
