using System;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using KaijuMonitor.Interop;
using KaijuMonitor.Kaiju;
using KaijuMonitor.Sensors;

namespace KaijuMonitor;

public partial class MainWindow : Window
{
    private static readonly Brush CoolBrush = Frozen(0x9C, 0xE2, 0x9C);
    private static readonly Brush WarmBrush = Frozen(0xFF, 0xB7, 0x4D);
    private static readonly Brush HotBrush = Frozen(0xFF, 0x6E, 0x6E);
    private static readonly Brush MissingBrush = Frozen(0x9A, 0x9A, 0x9A);

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly KaijuAnimator _animator;
    private readonly MoodEngine _mood = new();
    private readonly DispatcherTimer _animationTimer;
    private readonly DispatcherTimer _topmostTimer;
    private readonly CancellationTokenSource _stop = new();
    private Thread? _sensorThread;
    private TrayIcon? _tray;
    private IntPtr _hwnd;
    private long _tick;
    private SystemSnapshot? _last;
    private string? _sensorError;
    private bool _exiting;
    private bool _placed;
    private bool _oldPosition;

    public MainWindow()
    {
        InitializeComponent();
        _animator = new KaijuAnimator(SpriteSheet.LoadEmbedded());

        ApplyScale();
        StatsPanel.Visibility = _settings.ShowNumbers ? Visibility.Visible : Visibility.Collapsed;
        MoodText.Text = "waking up...";
        StatsText.Text = "reading sensors";
        KaijuImage.Source = _animator.Frame(Mood.Chill, false, 0);

        _animationTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(1000.0 / KaijuAnimator.FramesPerSecond),
        };
        _animationTimer.Tick += (_, _) => KaijuImage.Source = _animator.Frame(_mood.Mood, _mood.Stuffed, ++_tick);

        // Fullscreen apps and the taskbar can push us down; re-assert topmost now and then.
        _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _topmostTimer.Tick += (_, _) => Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            ApplyWindowStyles();
        };
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
        Closing += (_, e) =>
        {
            if (_exiting) return;
            e.Cancel = true;                       // e.g. Alt+F4: shut down properly instead
            Dispatcher.InvokeAsync(ExitApp);
        };
    }

    // ---------------------------------------------------------------- lifecycle

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PlaceWindow();
        _placed = true;
        _tray = new TrayIcon(this, _animator);
        _animationTimer.Start();
        _topmostTimer.Start();
        StartSensorThread();
    }

    /// <summary>
    /// The window sizes itself to its content (numbers, hint, scale). Grow up and to the left so the
    /// bottom-right corner stays put; otherwise it creeps off the screen edge and under the taskbar.
    /// </summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_placed || _oldPosition || e.PreviousSize.Width == 0) return;
        Left -= e.NewSize.Width - e.PreviousSize.Width;
        Top -= e.NewSize.Height - e.PreviousSize.Height;
    }

    private void SavePosition()
    {
        _settings.Right = Left + ActualWidth;
        _settings.Bottom = Top + ActualHeight;
        _settings.Left = _settings.Top = null;
        _oldPosition = false;
        _settings.Save();
    }

    internal void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        _settings.Save();
        _animationTimer.Stop();
        _topmostTimer.Stop();
        _stop.Cancel();
        _sensorThread?.Join(TimeSpan.FromSeconds(3));
        _tray?.Dispose();
        Close();
        Application.Current.Shutdown();
    }

    private void StartSensorThread()
    {
        CancellationToken token = _stop.Token;
        _sensorThread = new Thread(() =>
        {
            SensorReader? reader = null;
            try
            {
                reader = new SensorReader();
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        SystemSnapshot snapshot = reader.Read();
                        Dispatcher.InvokeAsync(() => OnSnapshot(snapshot));
                    }
                    catch (Exception ex)
                    {
                        Dispatcher.InvokeAsync(() => _sensorError = ex.Message);
                    }
                    token.WaitHandle.WaitOne(_settings.PollMilliseconds);
                }
            }
            catch (Exception ex)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    _sensorError = ex.Message;
                    MoodText.Text = "can't read sensors :(";
                    StatsText.Text = ex.Message;
                });
            }
            finally
            {
                reader?.Dispose();
            }
        })
        {
            IsBackground = true,
            Name = "Kaiju sensors",
        };
        _sensorThread.Start();
    }

    // ---------------------------------------------------------------- sensor updates

    private void OnSnapshot(SystemSnapshot s)
    {
        _last = s;
        _sensorError = null;
        _mood.Update(s, _settings);

        MoodText.Text = MoodEngine.Describe(_mood.Mood, _mood.Stuffed);

        StatsText.Inlines.Clear();
        AddLine("CPU ", s.CpuTemp, _settings.CpuWarm, _settings.CpuHot, s.CpuLoad);
        StatsText.Inlines.Add(new LineBreak());
        AddLine("GPU ", s.GpuTemp, _settings.GpuWarm, _settings.GpuHot, s.GpuLoad);
        StatsText.Inlines.Add(new LineBreak());
        StatsText.Inlines.Add(new Run("RAM "));
        StatsText.Inlines.Add(new Run($"{s.RamLoad,3:0}%")
        {
            Foreground = s.RamLoad >= _settings.RamStuffed ? WarmBrush : CoolBrush,
        });
        StatsText.Inlines.Add(new Run(string.Format(CultureInfo.InvariantCulture, " {0:0.0}/{1:0} GB", s.RamUsedGb, s.RamTotalGb)));

        string? hint = CpuTempHint(s);
        HintText.Text = hint ?? "";
        HintText.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;

        string details = BuildDetails(s);
        KaijuImage.ToolTip = details;
        _tray?.SetText(s);
        if (_oldPosition) Dispatcher.InvokeAsync(() => { if (_oldPosition) SavePosition(); }, DispatcherPriority.Background);
    }

    private void AddLine(string label, float? temp, float warm, float hot, float? load)
    {
        StatsText.Inlines.Add(new Run(label));
        StatsText.Inlines.Add(temp is float t
            ? new Run($"{t,3:0}°C") { Foreground = t >= hot ? HotBrush : t >= warm ? WarmBrush : CoolBrush }
            : new Run(" --°C") { Foreground = MissingBrush });
        StatsText.Inlines.Add(new Run(load is float l ? $" {l,3:0}%" : "   --"));
    }

    private static string? CpuTempHint(SystemSnapshot s)
    {
        if (s.CpuTemp is not null) return null;
        return Privileges.IsElevated && Privileges.IsPawnIoInstalled()
            ? "no CPU temp sensor"
            : "CPU temp off: right-click me";
    }

    private string BuildDetails(SystemSnapshot s)
    {
        string F(float? v, string unit) => v is float f ? f.ToString("0.#", CultureInfo.InvariantCulture) + unit : "n/a";
        return $"{s.CpuName ?? "CPU"}\n" +
               $"  temp {F(s.CpuTemp, " °C")}{(s.CpuTempSensor is null ? "" : $" ({s.CpuTempSensor})")}, load {F(s.CpuLoad, "%")}\n" +
               $"{s.GpuName ?? "GPU"}\n" +
               $"  core {F(s.GpuTemp, " °C")}, hot spot {F(s.GpuHotSpot, " °C")}, load {F(s.GpuLoad, "%")}\n" +
               string.Format(CultureInfo.InvariantCulture, "RAM {0:0.0} of {1:0.0} GB ({2:0}%)\n", s.RamUsedGb, s.RamTotalGb, s.RamLoad) +
               $"Mood: {_mood.Mood}{(_mood.Stuffed ? " + stuffed" : "")}" +
               (Privileges.IsElevated ? "  ·  running as admin" : "") +
               (_sensorError is null ? "" : $"\nLast error: {_sensorError}");
    }

    // ---------------------------------------------------------------- window behaviour

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        DragMove();
        SavePosition();
    }

    private void Root_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        _tray?.ShowMenuAtCursor();
        e.Handled = true;
    }

    private void ApplyScale()
    {
        KaijuImage.Width = PixelCanvas.Width * _settings.Scale;
        KaijuImage.Height = PixelCanvas.Height * _settings.Scale;
    }

    private void ApplyWindowStyles()
    {
        if (_hwnd == IntPtr.Zero) return;
        long ex = (long)Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;   // no Alt+Tab entry, never steals focus
        ex = _settings.ClickThrough ? ex | Native.WS_EX_TRANSPARENT : ex & ~Native.WS_EX_TRANSPARENT;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(ex));
    }

    private void PlaceWindow()
    {
        Rect area = SystemParameters.WorkArea;
        double left = _settings.Left ?? (_settings.Right ?? area.Right - 24) - ActualWidth;
        double top = _settings.Top ?? (_settings.Bottom ?? area.Bottom - 24) - ActualHeight;
        // An old top-left position was saved with all numbers showing, so it only fits once they do again:
        // until then grow down and to the right, then switch to the bottom-right corner.
        _oldPosition = _settings.Left is not null;

        // Saved spot may be on a monitor that's no longer connected.
        double vsLeft = SystemParameters.VirtualScreenLeft, vsTop = SystemParameters.VirtualScreenTop;
        double vsRight = vsLeft + SystemParameters.VirtualScreenWidth, vsBottom = vsTop + SystemParameters.VirtualScreenHeight;
        if (left < vsLeft || top < vsTop || left + 40 > vsRight || top + 40 > vsBottom)
        {
            left = area.Right - ActualWidth - 24;
            top = area.Bottom - ActualHeight - 24;
        }
        Left = left;
        Top = top;
    }

    // ---------------------------------------------------------------- called from the tray menu

    internal AppSettings Settings => _settings;

    internal void ToggleVisible()
    {
        if (IsVisible) { Hide(); _animationTimer.Stop(); }
        else { Show(); _animationTimer.Start(); }
    }

    internal void SetShowNumbers(bool show)
    {
        _settings.ShowNumbers = show;
        StatsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _settings.Save();
    }

    internal void SetClickThrough(bool on)
    {
        _settings.ClickThrough = on;
        ApplyWindowStyles();
        _settings.Save();
    }

    internal void SetScale(int scale)
    {
        _settings.Scale = scale;
        ApplyScale();       // OnSizeChanged keeps the bottom-right corner anchored
        _settings.Save();
    }

    internal void ResetPosition()
    {
        _settings.Left = _settings.Top = _settings.Right = _settings.Bottom = null;
        PlaceWindow();
        _settings.Save();
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
