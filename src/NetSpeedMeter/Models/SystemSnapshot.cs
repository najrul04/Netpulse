namespace NetSpeedMeter.Models;

public sealed record SystemSnapshot(NetworkSample Network, HardwareSample Hardware)
{
    public static SystemSnapshot Unavailable { get; } = new(NetworkSample.Unavailable, HardwareSample.Unavailable);
}
