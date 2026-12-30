using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// "Copy version info": what a problem report needs to know about the PC, one line
    /// each. Only versions and settings; no names and no locations. Always in English,
    /// because it is read by the developer, whatever language the user has chosen.
    /// </summary>
    public static class VersionReport
    {
        private const string EffectLibrary = "MMEffect.dll";

        /// <param name="displayPercent">The display size setting of Windows, 100 for normal.</param>
        public static string Build(IFileOps ops, IEnvironmentSource pc, Settings settings, int displayPercent)
        {
            var text = new StringBuilder();
            text.AppendLine(AppInfo.Name + " " + AppInfo.Version + " (" + Strings.Language + ")");

            if (settings.MmdFolders.Count == 0) text.AppendLine("MikuMikuDance: not set");
            foreach (string folder in settings.MmdFolders)
            {
                text.AppendLine("MikuMikuDance: " + VersionOf(ops, pc, PathText.Join(folder, EnvironmentProbe.MmdProgram)));
                text.AppendLine("MikuMikuEffect: " + VersionOf(ops, pc, PathText.Join(folder, EffectLibrary)));
            }

            text.AppendLine(WindowsName(Environment.OSVersion.Version) + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)"));
            text.AppendLine(RuntimeInformation.FrameworkDescription);
            text.AppendLine("Text setting: " + settings.TextEncoding().CodePage
                            + " (Windows: " + EnvironmentProbe.TextSetting().CodePage + ")");
            text.Append("Display: " + displayPercent + "%");
            return text.ToString();
        }

        /// <summary>Windows 10 and 11 give the same version number; only the build tells them apart.</summary>
        public static string WindowsName(Version version)
        {
            string name;
            if (version.Major == 10) name = version.Build >= 22000 ? "11" : "10";
            else if (version.Major == 6 && version.Minor == 3) name = "8.1";
            else if (version.Major == 6 && version.Minor == 2) name = "8";
            else if (version.Major == 6 && version.Minor == 1) name = "7";
            else name = version.ToString(2);
            return "Windows " + name + ", build " + version.Build;
        }

        private static string VersionOf(IFileOps ops, IEnvironmentSource pc, string file)
        {
            if (!ops.FileExists(file)) return "not found";
            try
            {
                string version = pc.FileVersion(file);
                return string.IsNullOrWhiteSpace(version) ? "found, version unknown" : version;
            }
            catch (Exception)
            {
                return "found, version unknown"; // a report with a gap is better than none
            }
        }
    }
}
