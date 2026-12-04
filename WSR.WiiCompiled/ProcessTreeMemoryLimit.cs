using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WSR.WiiCompiled;

internal sealed class ProcessTreeMemoryLimit : IDisposable
{
    public const ulong LimitBytes = 8UL * 1024 * 1024 * 1024;

    private const uint JobObjectLimitJobMemory = 0x00000200;
    private const uint JobObjectLimitKillOnJobClose = 0x00002000;
    private const string JobObjectName = @"Local\WSR.WiiCompiled.NativePreview";
    private const int JobObjectExtendedLimitInformationClass = 9;
    private const int JobObjectBasicProcessIdList = 3;
    private const int ProcessIdCapacity = 1024;

    private readonly SafeJobObjectHandle _job;

    private ProcessTreeMemoryLimit(SafeJobObjectHandle job)
    {
        _job = job;
    }

    public static ProcessTreeMemoryLimit AttachToCurrentProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The native preview memory limit requires Windows.");
        }

        if (UIntPtr.Size < sizeof(ulong))
        {
            throw new PlatformNotSupportedException("The 8 GB native preview memory limit requires a 64-bit process.");
        }

        var job = CreateJobObjectW(IntPtr.Zero, JobObjectName);
        if (job.IsInvalid)
        {
            job.Dispose();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the native preview memory limit.");
        }

        var limits = new JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new JobObjectBasicLimitInformation
            {
                LimitFlags = JobObjectLimitJobMemory | JobObjectLimitKillOnJobClose
            },
            JobMemoryLimit = new UIntPtr(LimitBytes)
        };
        if (!SetInformationJobObject(
                job,
                JobObjectExtendedLimitInformationClass,
                ref limits,
                (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>()))
        {
            var error = Marshal.GetLastWin32Error();
            job.Dispose();
            throw new Win32Exception(error, "Could not set the 8 GB native preview memory cap.");
        }

        if (!AssignProcessToJobObject(job, GetCurrentProcess()))
        {
            var error = Marshal.GetLastWin32Error();
            job.Dispose();
            throw new Win32Exception(error, "Could not apply the 8 GB native preview memory cap.");
        }

        return new ProcessTreeMemoryLimit(job);
    }

    public ulong GetPrivateMemoryUsage()
    {
        var bufferSize = sizeof(uint) * 2 + ProcessIdCapacity * IntPtr.Size;
        var buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            Marshal.WriteInt32(buffer, 0, 0);
            Marshal.WriteInt32(buffer, sizeof(uint), ProcessIdCapacity);
            if (!QueryInformationJobObject(
                    _job,
                    JobObjectBasicProcessIdList,
                    buffer,
                    (uint)bufferSize,
                    out _))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not query native preview memory usage.");
            }

            var processCount = Math.Min(
                Marshal.ReadInt32(buffer, sizeof(uint)),
                ProcessIdCapacity);
            ulong totalBytes = 0;
            for (var index = 0; index < processCount; index++)
            {
                var processId = Marshal.ReadIntPtr(buffer, sizeof(uint) * 2 + index * IntPtr.Size).ToInt32();
                try
                {
                    using var process = Process.GetProcessById(processId);
                    if (!process.HasExited)
                    {
                        totalBytes = checked(totalBytes + (ulong)process.PrivateMemorySize64);
                    }
                }
                catch (ArgumentException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }

            return totalBytes;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose() => _job.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeJobObjectHandle CreateJobObjectW(IntPtr jobAttributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(
        SafeJobObjectHandle job,
        int informationClass,
        ref JobObjectExtendedLimitInformation information,
        uint informationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool QueryInformationJobObject(
        SafeJobObjectHandle job,
        int informationClass,
        IntPtr information,
        uint informationLength,
        out uint returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeJobObjectHandle job, IntPtr process);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    private sealed class SafeJobObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeJobObjectHandle() : base(ownsHandle: true)
        {
        }

        protected override bool ReleaseHandle() => CloseHandle(handle);
    }
}
