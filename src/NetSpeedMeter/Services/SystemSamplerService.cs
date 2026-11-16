using System.Diagnostics;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Services;

/// <summary>
/// One timer for every reading. Sampling runs on a thread-pool thread; a tick that arrives while
/// the previous sample is still running is skipped rather than queued.
/// </summary>
public sealed class SystemSamplerService : IDisposable
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private readonly NetworkSpeedService _networkSpeedService;
    private readonly HardwareMonitorService _hardwareMonitorService;
    private readonly SynchronizationContext _uiContext;
    private Timer? _timer;
    private int _isSampling;

    public SystemSamplerService(
        NetworkSpeedService networkSpeedService,
        HardwareMonitorService hardwareMonitorService,
        SynchronizationContext uiContext)
    {
        _networkSpeedService = networkSpeedService;
        _hardwareMonitorService = hardwareMonitorService;
        _uiContext = uiContext;
    }

    /// <summary>Raised on the UI thread.</summary>
    public event EventHandler<SystemSnapshot>? SnapshotProduced;

    public void Start(int intervalMilliseconds) =>
        _timer = new Timer(OnTimerTick, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(intervalMilliseconds));

    public void ChangeInterval(int intervalMilliseconds) =>
        _timer?.Change(TimeSpan.FromMilliseconds(intervalMilliseconds), TimeSpan.FromMilliseconds(intervalMilliseconds));

    /// <summary>Waits for an in-flight sample, so the hardware library is never closed mid-read.</summary>
    public void Dispose()
    {
        var timer = Interlocked.Exchange(ref _timer, null);
        if (timer is null)
        {
            return;
        }

        using var callbacksFinished = new ManualResetEvent(false);
        if (timer.Dispose(callbacksFinished))
        {
            callbacksFinished.WaitOne(StopTimeout);
        }

        SpinWait.SpinUntil(() => Volatile.Read(ref _isSampling) == 0, StopTimeout);
    }

    private void OnTimerTick(object? state)
    {
        if (Interlocked.CompareExchange(ref _isSampling, 1, 0) != 0)
        {
            return;
        }

        try
        {
            var snapshot = new SystemSnapshot(
                SampleSafely(_networkSpeedService.Sample, NetworkSample.Unavailable),
                SampleSafely(_hardwareMonitorService.Sample, HardwareSample.Unavailable));
            _uiContext.Post(_ => SnapshotProduced?.Invoke(this, snapshot), null);
        }
        finally
        {
            Volatile.Write(ref _isSampling, 0);
        }
    }

    private static T SampleSafely<T>(Func<T> sample, T fallback)
    {
        try
        {
            return sample();
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"[{AppPaths.ApplicationName}] Sampling failed: {exception}");
            return fallback;
        }
    }
}
