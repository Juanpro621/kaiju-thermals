using System;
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

        if (Array.IndexOf(e.Args, "--enable-cpu-temp") >= 0) InstallCpuTempDriver();

        new MainWindow().Show();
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
