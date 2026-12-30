using System;
using System.IO;
using System.Linq;

namespace MmdPathUpdater.Paths
{
    /// <summary>
    /// Locations on a server (\\server\share\...) are never opened.
    ///
    /// Asking Windows whether \\server\share\a.pmx exists makes this PC contact that server, and
    /// Windows may sign in there by itself. A project made by someone else can name any server it
    /// likes. A network folder can be used through a drive letter: that is something only the user
    /// of this PC can have set up.
    /// </summary>
    public static class NetworkPlaces
    {
        /// <summary>Ways to write a location that are neither a drive nor a server. Never looked at either.</summary>
        private const string Device = "?";

        /// <summary>The server a location is on. Null for one on this PC, on a drive letter, or a relative one.</summary>
        public static string ServerOf(string location)
        {
            string text = (location ?? "").Trim().Replace('/', '\\');
            if (text.StartsWith("\\??", StringComparison.Ordinal)) return Device; // how Windows itself writes locations, deep inside
            if (!text.StartsWith("\\\\", StringComparison.Ordinal)) return null;

            string rest = text.TrimStart('\\');
            if (rest.StartsWith("?\\", StringComparison.Ordinal) || rest.StartsWith(".\\", StringComparison.Ordinal))
            {
                // The long way of writing it: \\?\C:\..., or \\?\UNC\server\share\... With ".." in it, Windows
                // may go up past the drive and end at a server after all: \\.\C:\..\UNC\server\share\...
                rest = rest.Substring(2).TrimStart('\\');
                if (rest.Split('\\').Any(OnlyDots)) return Device;
                if (rest.Length >= 2 && rest[1] == ':' && char.IsLetter(rest[0])) return null;
                if (!rest.StartsWith("UNC\\", StringComparison.OrdinalIgnoreCase)) return Device;
                rest = rest.Substring(4).TrimStart('\\');
            }

            string[] parts = rest.Split('\\');
            string server = parts[0].Trim();
            return server.Length == 0 || parts.Take(2).Any(OnlyDots) ? Device : server;
        }

        /// <summary>"." and "..", also with the blanks and dots behind them that Windows drops.</summary>
        private static bool OnlyDots(string part) => part.Length > 0 && part.Trim(' ', '.').Length == 0;

        /// <summary>False for a location on a server: it is not opened, and nobody looks whether it is there.</summary>
        public static bool MayLookAt(string location) => ServerOf(location) == null;

        /// <summary>True when a part of the location is "." or "..", so that it may end somewhere else than it seems to.</summary>
        internal static bool GoesUp(string location) => (location ?? "").Split('\\', '/').Any(OnlyDots);
    }

    /// <summary>What the disk says when something on a server is to be opened after all. See <see cref="NetworkPlaces"/>.</summary>
    public sealed class NetworkPlaceException : IOException
    {
        public NetworkPlaceException(string location) : base("On a network location, which is never opened: " + location)
        {
        }
    }
}
