using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using KaijuMonitor.Interop;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace KaijuMonitor.Sensors;

public static class Privileges
{
    public static bool IsElevated { get; } =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>LibreHardwareMonitor 0.9.6+ reads CPU temperatures through the separately installed PawnIO driver.</summary>
    /// <remarks>
    /// Don't look at the PawnIO service key: PawnIO's uninstaller leaves it behind. Its entry under
    /// "Installed apps" is what LibreHardwareMonitor checks too; the device covers any other kind of install.
    /// </remarks>
    public static bool IsPawnIoInstalled()
    {
        using RegistryKey? app = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
        return app is not null || PawnIoDeviceExists();
    }

    private static bool PawnIoDeviceExists()
    {
        const int ErrorAccessDenied = 5;   // it's there, but we aren't admin
        using SafeFileHandle device = Native.CreateFile(@"\\?\GLOBALROOT\Device\PawnIO",
            Native.GENERIC_READ, Native.FILE_SHARE_READ_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        return !device.IsInvalid || Marshal.GetLastWin32Error() == ErrorAccessDenied;
    }
}
