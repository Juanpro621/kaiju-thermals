using System;
using System.Threading;
using System.Windows;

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

        new MainWindow().Show();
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
