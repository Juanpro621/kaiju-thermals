using System;

namespace KaijuMonitor.Sensors;

/// <summary>One reading of everything the kaiju cares about. Null means "not available".</summary>
public sealed record SystemSnapshot(
    string? CpuName,
    float? CpuTemp,
    string? CpuTempSensor,
    float? CpuLoad,
    string? GpuName,
    float? GpuTemp,
    float? GpuHotSpot,
    float? GpuLoad,
    float RamLoad,
    double RamUsedGb,
    double RamTotalGb,
    DateTime TakenAt);
