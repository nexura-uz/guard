using Microsoft.Win32;

namespace NexuraGuard
{
    public enum Category { Process, Startup, Task, PcFile, Usb }

    /// <summary>What a scan covers.</summary>
    public enum ScanMode { All, PcOnly, UsbOnly, Drive }

    public enum FindingKind
    {
        KillProcess,
        RegValue,
        StartupFile,
        ScheduledTask,
        PcFile,
        UsbFile,
        ExplorerFix,
        RestoreFiles
    }

    /// <summary>One suspicious item found by the scanner. The scan never changes anything.</summary>
    public class Finding
    {
        public Category Category;
        public FindingKind Kind;

        /// <summary>Shown in the list: a path, a registry value or a task name.</summary>
        public string Title;
        public string ReasonKey;
        public string[] ReasonArgs;

        /// <summary>High confidence = checked by default.</summary>
        public bool High;
        /// <summary>Locked rows stay checked (restoring hidden files is not destructive).</summary>
        public bool Locked;
        public bool Checked;

        /// <summary>File path, used for the "Open folder" action and for quarantine.</summary>
        public string Path;
        /// <summary>USB drive root such as "E:\".</summary>
        public string Drive;
        public int Pid;

        public RegistryHive Hive;
        public RegistryView View;
        public string SubKey;
        public string ValueName;
        public string ValueData;
        public RegistryValueKind ValueKind;

        /// <summary>Task path relative to the Tasks folder, for example "\Foo\Bar".</summary>
        public string TaskName;
    }
}
