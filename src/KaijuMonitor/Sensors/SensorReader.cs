using System;
using System.Collections.Generic;
using System.Linq;
using KaijuMonitor.Interop;
using LibreHardwareMonitor.Hardware;

namespace KaijuMonitor.Sensors;

/// <summary>
/// Reads CPU/GPU sensors through LibreHardwareMonitorLib and RAM through Win32.
/// Not thread-safe: create and use it on a single background thread.
/// </summary>
public sealed class SensorReader : IDisposable
{
    // Preferred CPU temperature sensors, best first (Intel uses "CPU Package", AMD "Core (Tctl/Tdie)").
    private static readonly string[] CpuTempNames =
    {
        "CPU Package", "Core (Tctl/Tdie)", "Core (Tctl)", "Tctl/Tdie", "Tdie", "Core Max", "Core Average",
    };

    private readonly Computer _computer;

    public SensorReader()
    {
        _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
        _computer.Open();
    }

    public SystemSnapshot Read()
    {
        IHardware? cpu = null;
        IHardware? gpu = null;
        int gpuRank = int.MaxValue;
        foreach (IHardware hw in _computer.Hardware)
        {
            if (hw.HardwareType == HardwareType.Cpu)
            {
                cpu ??= hw;
            }
            else if (GpuRank(hw.HardwareType) is int rank && rank < gpuRank)
            {
                gpu = hw;
                gpuRank = rank;
            }
        }

        Refresh(cpu);
        Refresh(gpu);

        (float? cpuTemp, string? cpuTempSensor) = cpu is null ? (null, null) : PickCpuTemp(cpu);
        float? cpuLoad = cpu is null ? null : Find(cpu, SensorType.Load, "CPU Total");

        float? gpuTemp = null, gpuHotSpot = null, gpuLoad = null;
        if (gpu is not null)
        {
            gpuTemp = Find(gpu, SensorType.Temperature, "GPU Core")
                      ?? AllSensors(gpu)
                          .Where(s => s.SensorType == SensorType.Temperature
                                      && !s.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)
                                      && !s.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase))
                          .Select(s => Valid(s.Value)).FirstOrDefault(v => v.HasValue);
            gpuHotSpot = Find(gpu, SensorType.Temperature, "GPU Hot Spot");
            gpuLoad = Find(gpu, SensorType.Load, "GPU Core")
                      ?? AllSensors(gpu).Where(s => s.SensorType == SensorType.Load)
                          .Select(s => Valid(s.Value)).FirstOrDefault(v => v.HasValue);
        }

        var mem = new Native.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        Native.GlobalMemoryStatusEx(ref mem);
        const double GiB = 1024d * 1024 * 1024;
        double totalGb = mem.ullTotalPhys / GiB;
        double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / GiB;

        return new SystemSnapshot(
            cpu?.Name, cpuTemp, cpuTempSensor, cpuLoad,
            gpu?.Name, gpuTemp, gpuHotSpot, gpuLoad,
            mem.dwMemoryLoad, usedGb, totalGb,
            DateTime.Now);
    }

    public void Dispose() => _computer.Close();

    private static int? GpuRank(HardwareType type) => type switch
    {
        HardwareType.GpuNvidia => 0,
        HardwareType.GpuAmd => 1,
        HardwareType.GpuIntel => 2,
        _ => null,
    };

    private static void Refresh(IHardware? hw)
    {
        if (hw is null) return;
        hw.Update();
        foreach (IHardware sub in hw.SubHardware) sub.Update();
    }

    private static IEnumerable<ISensor> AllSensors(IHardware hw) =>
        hw.Sensors.Concat(hw.SubHardware.SelectMany(s => s.Sensors));

    private static (float?, string?) PickCpuTemp(IHardware cpu)
    {
        var temps = AllSensors(cpu)
            .Where(s => s.SensorType == SensorType.Temperature
                        // Intel's "Distance to TjMax" sensors are temperatures too, but not the one we want.
                        && !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
            .Select(s => (Sensor: s, Value: Valid(s.Value)))
            .Where(t => t.Value.HasValue)
            .ToList();

        foreach (string name in CpuTempNames)
        {
            var hit = temps.FirstOrDefault(t => t.Sensor.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (hit.Sensor is not null) return (hit.Value, hit.Sensor.Name);
        }

        if (temps.Count == 0) return (null, null);
        var hottest = temps.MaxBy(t => t.Value!.Value);
        return (hottest.Value, hottest.Sensor.Name);
    }

    private static float? Find(IHardware hw, SensorType type, string name) =>
        AllSensors(hw)
            .Where(s => s.SensorType == type && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            .Select(s => Valid(s.Value))
            .FirstOrDefault(v => v.HasValue);

    /// <summary>Sensors report 0 or NaN when the driver can't read them; treat that as missing.</summary>
    private static float? Valid(float? v) =>
        v is float f && !float.IsNaN(f) && f > 0f && f < 150f ? f : null;
}
