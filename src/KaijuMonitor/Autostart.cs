using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using KaijuMonitor.Sensors;
using Microsoft.Win32;

namespace KaijuMonitor;

/// <summary>
/// "Start with Windows". A normal kaiju uses the per-user Run key. One running as administrator (for CPU
/// temperature) uses a scheduled task instead, because Windows can start those elevated without a UAC prompt.
/// Only one of the two exists at a time.
/// </summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "KaijuThermals";

    private const int CreateOrUpdate = 6;     // TASK_CREATE_OR_UPDATE
    private const int InteractiveToken = 3;   // TASK_LOGON_INTERACTIVE_TOKEN

    public static bool IsEnabled => RunKeyPath() is not null || TaskExists();

    /// <summary>Starts the kaiju at login the same way it's running now: normally, or as administrator.</summary>
    public static void Enable()
    {
        if (Privileges.IsElevated)
        {
            CreateTask();
            DeleteRunKey();
        }
        else
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.SetValue(Name, $"\"{Environment.ProcessPath}\"");
        }
    }

    public static void Disable()
    {
        DeleteRunKey();
        if (!TaskExists()) return;

        // Removing the task needs admin rights: no prompt if we have them, one if we don't.
        string schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
        using Process? process = Process.Start(new ProcessStartInfo(schtasks, $"/Delete /TN {Name} /F")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        });
        process?.WaitForExit();
        if (TaskExists()) throw new InvalidOperationException("Windows didn't remove the startup task.");
    }

    /// <summary>Points an existing startup entry at this exe, in case the folder was moved or a new version unzipped.</summary>
    public static void Refresh()
    {
        string? current = Privileges.IsElevated ? TaskPath() : RunKeyPath();
        if (current is not null && !current.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) Enable();
    }

    private static string? RunKeyPath()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        return (key?.GetValue(Name) as string)?.Trim('"');
    }

    private static void DeleteRunKey()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(Name, throwOnMissingValue: false);
    }

    private static bool TaskExists()
    {
        try
        {
            return RootFolder().GetTask(Name) is not null;
        }
        catch (UnauthorizedAccessException)
        {
            return true;    // it's there, we just can't read it
        }
        catch (Exception ex) when (ex is FileNotFoundException or COMException)
        {
            return false;
        }
    }

    private static string? TaskPath()
    {
        try
        {
            return RootFolder().GetTask(Name).Definition.Actions.Item(1).Path as string;
        }
        catch (Exception ex) when (ex is FileNotFoundException or COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void CreateTask()
    {
        string user = WindowsIdentity.GetCurrent().User!.Value;
        string exe = SecurityElement.Escape(Environment.ProcessPath!);

        // Without the explicit settings Windows would stop the kaiju after 3 days, or on battery power,
        // and run it at below-normal priority.
        string xml = $"""
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts Kaiju Thermals at login, as administrator so it can read the CPU temperature. Turn it off from the kaiju's right-click menu.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger><UserId>{user}</UserId><Delay>PT5S</Delay></LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{user}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec><Command>{exe}</Command></Exec>
              </Actions>
            </Task>
            """;

        // Admins and Windows control the task; the user may read it, so a normal kaiju can show the right state.
        string access = $"D:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;FR;;;{user})";
        RootFolder().RegisterTask(Name, xml, CreateOrUpdate, null, null, InteractiveToken, access);
    }

    /// <summary>The Task Scheduler's root folder, through the COM API built into Windows.</summary>
    private static dynamic RootFolder()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        service.Connect();
        return service.GetFolder("\\");
    }
}
