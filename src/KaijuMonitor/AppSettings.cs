using System;
using System.IO;
using System.Text.Json;

namespace KaijuMonitor;

/// <summary>User settings, stored as settings.json next to the executable. Edit it by hand to tune thresholds.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public double? Left { get; set; }
    public double? Top { get; set; }
    public int Scale { get; set; } = 3;
    public bool ShowNumbers { get; set; } = true;
    public bool ClickThrough { get; set; }
    public int PollMilliseconds { get; set; } = 1500;

    // Mood thresholds (°C / %). Defaults suit most desktop CPUs and GPUs.
    public float CpuWarm { get; set; } = 70;
    public float CpuHot { get; set; } = 82;
    public float GpuWarm { get; set; } = 75;
    public float GpuHot { get; set; } = 88;
    public float RamStuffed { get; set; } = 85;

    public static AppSettings Load()
    {
        AppSettings s;
        try
        {
            s = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception)
        {
            s = new AppSettings();
        }
        s.Scale = Math.Clamp(s.Scale, 2, 6);
        s.PollMilliseconds = Math.Clamp(s.PollMilliseconds, 500, 10_000);
        return s;
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception)
        {
            // Read-only install folder: settings just won't persist.
        }
    }
}
