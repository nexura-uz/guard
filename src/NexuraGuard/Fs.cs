using System.IO;

namespace NexuraGuard
{
    /// <summary>
    /// File helpers. Paths on USB drives use the \\?\ prefix so that folders with blank or
    /// trailing-space names (the virus's hidden container) can be reached.
    /// </summary>
    public static class Fs
    {
        public static string L(string p)
        {
            if (p.StartsWith(@"\\?\")) return p;
            if (p.StartsWith(@"\\")) return @"\\?\UNC\" + p.Substring(2);
            return @"\\?\" + p;
        }

        public static string S(string p)
        {
            if (p.StartsWith(@"\\?\UNC\")) return @"\\" + p.Substring(8);
            if (p.StartsWith(@"\\?\")) return p.Substring(4);
            return p;
        }

        public static string EnsureSlash(string p)
        {
            return p.EndsWith("\\") ? p : p + "\\";
        }

        public static FileInfo[] Files(DirectoryInfo d)
        {
            try { return d.GetFiles(); } catch { return new FileInfo[0]; }
        }

        public static DirectoryInfo[] Dirs(DirectoryInfo d)
        {
            try { return d.GetDirectories(); } catch { return new DirectoryInfo[0]; }
        }

        public static FileSystemInfo[] Entries(DirectoryInfo d)
        {
            try { return d.GetFileSystemInfos(); } catch { return new FileSystemInfo[0]; }
        }

        public static bool Exists(string p)
        {
            try { return File.Exists(p) || Directory.Exists(p); } catch { return false; }
        }
    }
}
