using System;
using KaijuMonitor.Sensors;

namespace KaijuMonitor.Kaiju;

public enum Mood
{
    Sleepy,
    Chill,
    Busy,
    Warm,
    Hot,
}

/// <summary>Turns sensor readings into a mood, with smoothing and hysteresis so the kaiju doesn't flicker.</summary>
public sealed class MoodEngine
{
    private const float Hysteresis = 3f;       // °C below a threshold before cooling down a level
    private const double LoadSmoothing = 0.4;  // EMA weight of the newest load sample
    private static readonly TimeSpan SleepAfter = TimeSpan.FromSeconds(20);

    private int _cpuHeat;
    private int _gpuHeat;
    private double? _cpuLoad;
    private double? _gpuLoad;
    private DateTime? _quietSince;

    public Mood Mood { get; private set; } = Mood.Chill;
    public bool Stuffed { get; private set; }

    public void Update(SystemSnapshot s, AppSettings t)
    {
        _cpuHeat = HeatLevel(s.CpuTemp, t.CpuWarm, t.CpuHot, _cpuHeat);
        _gpuHeat = HeatLevel(s.GpuTemp, t.GpuWarm, t.GpuHot, _gpuHeat);
        _cpuLoad = Smooth(_cpuLoad, s.CpuLoad);
        _gpuLoad = Smooth(_gpuLoad, s.GpuLoad);
        Stuffed = s.RamLoad >= t.RamStuffed;

        int heat = Math.Max(_cpuHeat, _gpuHeat);
        double load = Math.Max(_cpuLoad ?? 0, _gpuLoad ?? 0);

        bool quiet = heat == 0 && (_cpuLoad ?? 100) < 8 && (_gpuLoad ?? 0) < 10;
        if (!quiet) _quietSince = null;
        else _quietSince ??= s.TakenAt;

        Mood = heat switch
        {
            2 => Mood.Hot,
            1 => Mood.Warm,
            _ when _quietSince is DateTime since && s.TakenAt - since >= SleepAfter => Mood.Sleepy,
            _ when load >= 45 => Mood.Busy,
            _ => Mood.Chill,
        };
    }

    public static string Describe(Mood mood, bool stuffed) => (mood, stuffed) switch
    {
        (Mood.Hot, _) => "TOO HOT! RAAAWR",
        (_, true) => "cheeks full of RAM!",
        (Mood.Warm, _) => "getting toasty...",
        (Mood.Busy, _) => "stomp stomp! working",
        (Mood.Sleepy, _) => "zzz... all cool",
        _ => "chillin'",
    };

    private static int HeatLevel(float? temp, float warm, float hot, int current)
    {
        if (temp is not float t) return 0;
        int target = t >= hot ? 2 : t >= warm ? 1 : 0;
        if (target >= current) return target;
        // Cooling down: only drop a level once we're clearly below the threshold.
        if (current == 2 && t >= hot - Hysteresis) return 2;
        if (current >= 1 && target == 0 && t >= warm - Hysteresis) return 1;
        return target;
    }

    private static double? Smooth(double? previous, float? sample) =>
        sample is not float v ? previous : previous is double p ? p + LoadSmoothing * (v - p) : v;
}
