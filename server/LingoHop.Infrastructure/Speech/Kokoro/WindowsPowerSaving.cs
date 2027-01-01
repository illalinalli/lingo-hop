using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LingoHop.Infrastructure.Speech.Kokoro;

/// <summary>
/// On a laptop, Windows slows down programs in the background to save power. The server is in the
/// background whenever the browser is in front, and the voice then takes seconds between sentences.
/// </summary>
internal static class WindowsPowerSaving
{
    private const int ProcessPowerThrottling = 4;
    private const uint Version = 1;
    private const uint ExecutionSpeed = 1;

    /// <summary>Asks Windows to run this process at full speed. Does nothing on other systems.</summary>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public static void TurnOffForThisProcess()
    {
        // The first version of Windows 10 that knows this setting.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 16299))
        {
            return;
        }

        // Named in the control mask but not in the state mask: decided by us, and decided as off.
        var state = new PowerThrottlingState { Version = Version, ControlMask = ExecutionSpeed, StateMask = 0 };
        using var process = Process.GetCurrentProcess();
        if (!SetProcessInformation(
                process.Handle, ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<PowerThrottlingState>()))
        {
            throw new Win32Exception();
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(
        IntPtr process, int informationClass, ref PowerThrottlingState information, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }
}
