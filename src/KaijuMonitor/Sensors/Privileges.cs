using System.Security.Principal;
using Microsoft.Win32;

namespace KaijuMonitor.Sensors;

public static class Privileges
{
    public static bool IsElevated { get; } =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>LibreHardwareMonitor 0.9.6+ reads CPU temperatures through the separately installed PawnIO driver.</summary>
    public static bool IsPawnIoInstalled()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
        return key is not null;
    }
}
