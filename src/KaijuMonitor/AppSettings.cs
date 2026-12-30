using System;
using System.IO;
using System.Text.Json;

namespace KaijuMonitor;

/// <summary>User settings, stored in %LOCALAPPDATA%\KaijuThermals\settings.json. Edit it by hand to tune thresholds.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KaijuThermals", "settings.json");

    // Up to 0.1.2 the settings lived next to the exe. Read once if there are no newer ones.
    private static readonly string OldFilePath = Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    // Bottom-right corner of the window: the one that stays put when the numbers panel changes size.
    public double? Right { get; set; }
    public double? Bottom { get; set; }

    // Top-left corner, saved up to 0.1.2. Converted to the above on first start (see MainWindow).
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
            string path = File.Exists(FilePath) ? FilePath : OldFilePath;
            s = File.Exists(path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception)
        {
            s = new AppSettings();
        }
        s.Scale = Math.Clamp(s.Scale, 2, 6);
        s.PollMilliseconds = Math.Clamp(s.PollMilliseconds, 500, 10_000);
        if (!File.Exists(FilePath) && File.Exists(OldFilePath)) s.Save();   // move them over
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception)
        {
            // Can't write there: settings just won't persist.
        }
    }
}
