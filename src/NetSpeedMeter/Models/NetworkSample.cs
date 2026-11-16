namespace NetSpeedMeter.Models;

public sealed record NetworkSample(double? DownloadBytesPerSecond, double? UploadBytesPerSecond)
{
    public static NetworkSample Unavailable { get; } = new(null, null);

    public static NetworkSample Idle { get; } = new(0d, 0d);
}
