using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using KaijuMonitor.Sensors;

namespace KaijuMonitor;

public partial class App : Application
{
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Used by the installer, which waits for this before it starts the kaiju.
        if (Array.IndexOf(e.Args, "--install-driver") >= 0)
        {
            InstallCpuTempDriver();
            Shutdown();
            return;
        }

        // "--restarted" is passed when we relaunch ourselves elevated: give the old
        // instance a few seconds to exit and release the mutex.
        bool restarted = Array.IndexOf(e.Args, "--restarted") >= 0;
        _singleInstance = new Mutex(false, @"Local\KaijuMonitor.SingleInstance");
        bool owned;
        try
        {
            owned = _singleInstance.WaitOne(restarted ? TimeSpan.FromSeconds(10) : TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            owned = true;
        }

        if (!owned)
        {
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        bool enableCpuTemp = Array.IndexOf(e.Args, "--enable-cpu-temp") >= 0;
        if (enableCpuTemp) InstallCpuTempDriver();
        UpdateAutostart(enableCpuTemp, turnOn: Array.IndexOf(e.Args, "--start-with-windows") >= 0);

        new MainWindow().Show();
    }

    /// <summary>
    /// Keeps "Start with Windows" pointing at this exe, and makes it start as administrator once the user
    /// has turned on CPU temperature. Only turns it on if the user ticked it in the installer.
    /// </summary>
    private static void UpdateAutostart(bool enableCpuTemp, bool turnOn)
    {
        try
        {
            bool cpuTempOn = Privileges.IsElevated && Privileges.IsPawnIoInstalled();
            if (turnOn || (enableCpuTemp && cpuTempOn && Autostart.IsEnabled)) Autostart.Enable();
            else Autostart.Refresh();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);   // not worth stopping the kaiju for
        }
    }

    /// <summary>Second half of the "Enable CPU temperature" menu item, after the restart as administrator.</summary>
    private static void InstallCpuTempDriver()
    {
        if (!Privileges.IsElevated || Privileges.IsPawnIoInstalled()) return;

        string? problem = null;
        try
        {
            PawnIoSetup.Run();
        }
        catch (Exception ex)
        {
            problem = ex.Message;
        }

        if (Privileges.IsPawnIoInstalled()) return;
        MessageBox.Show(
            "The PawnIO driver wasn't installed, so CPU temperature stays off. Everything else works as usual." +
            (problem is null ? "" : $"\n\n{problem}"),
            "Kaiju Thermals", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_singleInstance != null)
        {
            try { _singleInstance.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstance.Dispose();
        }
        base.OnExit(e);
    }
}
