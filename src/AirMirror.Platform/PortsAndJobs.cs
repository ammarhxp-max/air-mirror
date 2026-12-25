using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace AirMirror.Platform;

/// <summary>Where the pieces of an installed Air Mirror live. Everything is relative to the app folder: no personal paths.</summary>
public static class AppPaths
{
    public const string ReceiverFolder = "receiver";
    public const string ReceiverExeName = "airmirror-receiver.exe";
    public const string HelperExeName = "AirMirror.Helper.exe";

    public static string ReceiverExe(string baseDir) => Path.Combine(baseDir, ReceiverFolder, ReceiverExeName);
    public static string HelperExe(string baseDir) => Path.Combine(baseDir, HelperExeName);
}

/// <summary>The fixed ports the receiver listens on (same numbers UxPlay uses with -p).</summary>
public static class ReceiverPorts
{
    public static readonly int[] Tcp = { 7000, 7001, 7100 };
    public static readonly int[] Udp = { 6000, 6001, 7011 };

    /// <summary>Returns the ports another program already holds, so Start can say so instead of failing mysteriously.</summary>
    public static IReadOnlyList<string> Busy()
    {
        var busy = new List<string>();
        IPGlobalProperties props = IPGlobalProperties.GetIPGlobalProperties();
        var tcp = props.GetActiveTcpListeners().Select(e => e.Port).ToHashSet();
        var udp = props.GetActiveUdpListeners().Select(e => e.Port).ToHashSet();
        foreach (int p in Tcp) if (tcp.Contains(p)) busy.Add($"TCP {p}");
        foreach (int p in Udp) if (udp.Contains(p)) busy.Add($"UDP {p}");
        return busy;
    }
}

/// <summary>Runs the elevated helper. Windows shows its own UAC prompt; this code never sees or handles the password.</summary>
public static class Elevation
{
    public const int ExitOk = 0, ExitBadArguments = 2, ExitFailed = 3, ExitNotFound = 4;
    /// <summary>Returned when the person declined the Windows prompt.</summary>
    public const int Declined = -1;

    public static int RunHelper(string helperExe, params string[] args)
    {
        if (!File.Exists(helperExe)) throw new FileNotFoundException("Helper not found.", helperExe);
        var psi = new ProcessStartInfo(helperExe)
        {
            UseShellExecute = true,
            Verb = "runas",
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (string a in args) psi.ArgumentList.Add(a);
        try
        {
            using Process? p = Process.Start(psi);
            if (p is null) return ExitFailed;
            p.WaitForExit(60_000);
            return p.HasExited ? p.ExitCode : ExitFailed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) // ERROR_CANCELLED
        {
            return Declined;
        }
    }
}

/// <summary>
/// A Windows job object that ends the receiver if Air Mirror itself dies, so a crash never leaves a receiver
/// running on the network after the window is gone.
/// </summary>
public sealed class ChildProcessJob : IDisposable
{
    private IntPtr _job;

    public ChildProcessJob()
    {
        _job = CreateJobObject(IntPtr.Zero, null);
        if (_job == IntPtr.Zero) throw new Win32Exception();
        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        int size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
        IntPtr mem = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(info, mem, false);
            if (!SetInformationJobObject(_job, JobObjectExtendedLimitInformation, mem, (uint)size)) throw new Win32Exception();
        }
        finally { Marshal.FreeHGlobal(mem); }
    }

    public void Assign(Process p)
    {
        if (!AssignProcessToJobObject(_job, p.Handle)) throw new Win32Exception();
    }

    public void Dispose()
    {
        if (_job != IntPtr.Zero) { CloseHandle(_job); _job = IntPtr.Zero; }
    }

    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
    private const int JobObjectExtendedLimitInformation = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr attrs, string? name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
