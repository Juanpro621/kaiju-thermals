using System;
using System.ComponentModel;
using System.Diagnostics;
using KaijuMonitor.Interop;
using KaijuMonitor.Kaiju;
using KaijuMonitor.Sensors;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace KaijuMonitor;

/// <summary>Notification-area icon and the menu shared by the tray and a right-click on the kaiju.</summary>
internal sealed class TrayIcon : IDisposable
{
    private static readonly int[] Scales = { 2, 3, 4, 5, 6 };

    private readonly MainWindow _window;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly Drawing.Icon _iconImage;
    private readonly IntPtr _iconHandle;

    public TrayIcon(MainWindow window, KaijuAnimator animator)
    {
        _window = window;
        (_iconImage, _iconHandle) = BuildIcon(animator);
        _menu = BuildMenu();
        _icon = new WinForms.NotifyIcon
        {
            Icon = _iconImage,
            Text = "Kaiju Monitor",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) _window.ToggleVisible();
        };
    }

    public void ShowMenuAtCursor()
    {
        _menu.Show(WinForms.Cursor.Position);
        // The kaiju's window never takes focus, so the menu wouldn't have it either and would never notice
        // a click elsewhere. Give the menu focus: losing it is what closes it.
        Native.SetForegroundWindow(_menu.Handle);
    }

    public void SetText(SystemSnapshot s)
    {
        static string T(float? v) => v is float f ? $"{f:0}°C" : "--";
        string text = $"Kaiju · CPU {T(s.CpuTemp)} · GPU {T(s.GpuTemp)} · RAM {s.RamLoad:0}%";
        _icon.Text = text.Length > 127 ? text[..127] : text;   // NotifyIcon limit
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _iconImage.Dispose();
        Native.DestroyIcon(_iconHandle);
    }

    private WinForms.ContextMenuStrip BuildMenu()
    {
        AppSettings settings = _window.Settings;
        var menu = new WinForms.ContextMenuStrip();

        menu.Items.Add("Show / hide kaiju", null, (_, _) => _window.ToggleVisible());

        var numbers = new WinForms.ToolStripMenuItem("Show numbers") { CheckOnClick = true, Checked = settings.ShowNumbers };
        numbers.CheckedChanged += (_, _) => _window.SetShowNumbers(numbers.Checked);
        menu.Items.Add(numbers);

        var clickThrough = new WinForms.ToolStripMenuItem("Click-through (lock in place)")
        {
            CheckOnClick = true,
            Checked = settings.ClickThrough,
        };
        clickThrough.CheckedChanged += (_, _) => _window.SetClickThrough(clickThrough.Checked);
        menu.Items.Add(clickThrough);

        var size = new WinForms.ToolStripMenuItem("Size");
        foreach (int scale in Scales)
        {
            var item = new WinForms.ToolStripMenuItem($"{scale}x") { Checked = settings.Scale == scale };
            item.Click += (_, _) =>
            {
                foreach (WinForms.ToolStripMenuItem other in size.DropDownItems) other.Checked = false;
                item.Checked = true;
                _window.SetScale(scale);
            };
            size.DropDownItems.Add(item);
        }
        menu.Items.Add(size);
        menu.Items.Add("Reset position", null, (_, _) => _window.ResetPosition());

        menu.Items.Add(new WinForms.ToolStripSeparator());
        var cpuTemp = new WinForms.ToolStripMenuItem();
        cpuTemp.Click += (_, _) => EnableCpuTemp();
        menu.Items.Add(cpuTemp);
        UpdateCpuTempItem(cpuTemp);
        menu.Opening += (_, _) => UpdateCpuTempItem(cpuTemp);

        var autostart = new WinForms.ToolStripMenuItem();
        autostart.Click += (_, _) => ToggleAutostart();
        menu.Items.Add(autostart);
        UpdateAutostartItem(autostart);
        menu.Opening += (_, _) => UpdateAutostartItem(autostart);

        menu.Items.Add("Exit", null, (_, _) => _window.ExitApp());
        return menu;
    }

    private static void UpdateAutostartItem(WinForms.ToolStripMenuItem item)
    {
        item.Checked = Autostart.IsEnabled;
        item.Text = Privileges.IsElevated ? "Start with Windows (as administrator, no prompt)" : "Start with Windows";
    }

    private static void ToggleAutostart()
    {
        try
        {
            if (Autostart.IsEnabled) Autostart.Disable();
            else Autostart.Enable();
        }
        catch (Win32Exception)
        {
            // User said no to the UAC prompt; nothing changed.
        }
        catch (Exception ex)
        {
            WinForms.MessageBox.Show($"Couldn't change the startup setting.\n\n{ex.Message}", "Kaiju Thermals");
        }
    }

    private static void UpdateCpuTempItem(WinForms.ToolStripMenuItem item)
    {
        bool installed = Privileges.IsPawnIoInstalled();
        item.Available = !installed || !Privileges.IsElevated;
        item.Text = installed
            ? "Enable CPU temperature (restart as administrator)"
            : "Enable CPU temperature (installs the PawnIO driver)...";
    }

    /// <summary>Restarts elevated; the new instance installs PawnIO first if it's missing (see App).</summary>
    private void EnableCpuTemp()
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true,
            Verb = "runas",
            Arguments = "--restarted --enable-cpu-temp",
        };
        try
        {
            Process.Start(psi);
            _window.ExitApp();
        }
        catch (Win32Exception)
        {
            // User said no to the UAC prompt; keep running as we are.
        }
    }

    private static (Drawing.Icon, IntPtr) BuildIcon(KaijuAnimator animator)
    {
        uint[] px = animator.HeadPixels(out int size);
        const int scale = 2;
        using var bmp = new Drawing.Bitmap(size * scale, size * scale, Drawing.Imaging.PixelFormat.Format32bppArgb);
        for (int y = 0; y < size * scale; y++)
        {
            for (int x = 0; x < size * scale; x++)
            {
                bmp.SetPixel(x, y, Drawing.Color.FromArgb(unchecked((int)px[(y / scale) * size + x / scale])));
            }
        }
        IntPtr handle = bmp.GetHicon();
        return (Drawing.Icon.FromHandle(handle), handle);
    }
}
