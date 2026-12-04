using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WSR.WiiCompiled;

internal static class ProcessTreeMemoryUsage
{
    private const uint SnapshotAllProcesses = 0x00000002;
    private const int ErrorNoMoreFiles = 18;

    public static (ulong WorkingSetBytes, ulong PrivateBytes) GetCurrentProcessTreeUsage()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Process-tree memory reporting requires Windows.");
        }

        var processesByParent = GetProcessesByParent();
        var processIds = new HashSet<uint> { (uint)Environment.ProcessId };
        var pending = new Queue<uint>();
        pending.Enqueue((uint)Environment.ProcessId);
        while (pending.TryDequeue(out var parentId))
        {
            if (!processesByParent.TryGetValue(parentId, out var children))
            {
                continue;
            }

            foreach (var childId in children)
            {
                if (processIds.Add(childId))
                {
                    pending.Enqueue(childId);
                }
            }
        }

        ulong workingSetBytes = 0;
        ulong privateBytes = 0;
        foreach (var processId in processIds)
        {
            try
            {
                using var process = Process.GetProcessById(checked((int)processId));
                if (!process.HasExited)
                {
                    workingSetBytes = checked(workingSetBytes + (ulong)process.WorkingSet64);
                    privateBytes = checked(privateBytes + (ulong)process.PrivateMemorySize64);
                }
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        return (workingSetBytes, privateBytes);
    }

    private static Dictionary<uint, List<uint>> GetProcessesByParent()
    {
        var snapshot = CreateToolhelp32Snapshot(SnapshotAllProcesses, 0);
        if (snapshot == new IntPtr(-1))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not enumerate Windows processes.");
        }

        try
        {
            var entry = new ProcessEntry32
            {
                Size = (uint)Marshal.SizeOf<ProcessEntry32>()
            };
            if (!Process32FirstW(snapshot, ref entry))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read the Windows process list.");
            }

            var processesByParent = new Dictionary<uint, List<uint>>();
            do
            {
                if (!processesByParent.TryGetValue(entry.ParentProcessId, out var children))
                {
                    children = [];
                    processesByParent.Add(entry.ParentProcessId, children);
                }

                children.Add(entry.ProcessId);
                entry.Size = (uint)Marshal.SizeOf<ProcessEntry32>();
            }
            while (Process32NextW(snapshot, ref entry));

            var error = Marshal.GetLastWin32Error();
            if (error != ErrorNoMoreFiles)
            {
                throw new Win32Exception(error, "Could not finish reading the Windows process list.");
            }

            return processesByParent;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int BasePriority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }
}
