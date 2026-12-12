using System;
using System.Runtime.InteropServices;

namespace NexuraGuard
{
    /// <summary>Reads .lnk targets with the WScript.Shell COM object (late-bound, no interop assembly).</summary>
    public static class Lnk
    {
        public static bool Read(string path, out string target, out string arguments)
        {
            target = "";
            arguments = "";
            object shell = null;
            object link = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return false;
                shell = Activator.CreateInstance(t);
                dynamic sh = shell;
                link = sh.CreateShortcut(path);
                dynamic lk = link;
                string tp = lk.TargetPath;
                string ar = lk.Arguments;
                target = tp ?? "";
                arguments = ar ?? "";
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { if (link != null) Marshal.FinalReleaseComObject(link); } catch { }
                try { if (shell != null) Marshal.FinalReleaseComObject(shell); } catch { }
            }
        }
    }
}
