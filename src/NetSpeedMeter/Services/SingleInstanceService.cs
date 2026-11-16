using NetSpeedMeter.Helpers;

namespace NetSpeedMeter.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\" + AppPaths.ChannelIdentifier + ".SingleInstance";
    private const string ShowOverlayEventName = @"Local\" + AppPaths.ChannelIdentifier + ".ShowOverlay";
    private static readonly TimeSpan PreviousInstanceExitTimeout = TimeSpan.FromSeconds(10);

    private Mutex? _mutex;
    private EventWaitHandle? _showOverlayEvent;
    private RegisteredWaitHandle? _showOverlayRegistration;

    /// <summary>Raised on a thread-pool thread when a second copy asks this one to show itself.</summary>
    public event EventHandler? ShowOverlayRequested;

    /// <param name="waitForPreviousInstance">True after "Restart as administrator", while the old copy is still closing.</param>
    public bool TryAcquire(bool waitForPreviousInstance)
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: false, MutexName);
            var acquired = TryWaitForMutex(_mutex, waitForPreviousInstance ? PreviousInstanceExitTimeout : TimeSpan.Zero);
            if (!acquired)
            {
                _mutex.Dispose();
                _mutex = null;
                return false;
            }
        }
        catch (UnauthorizedAccessException)
        {
            // The running copy is elevated and this one is not; it still counts as already running.
            return false;
        }

        _showOverlayEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowOverlayEventName);
        _showOverlayRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showOverlayEvent,
            (_, _) => ShowOverlayRequested?.Invoke(this, EventArgs.Empty),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
        return true;
    }

    public static void SignalRunningInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ShowOverlayEventName, out var showOverlayEvent))
            {
                using (showOverlayEvent)
                {
                    showOverlayEvent.Set();
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // An elevated copy cannot be signalled from a normal one; the second copy simply exits.
        }
    }

    public void Dispose()
    {
        _showOverlayRegistration?.Unregister(null);
        _showOverlayEvent?.Dispose();
        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }

    private static bool TryWaitForMutex(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            // The previous owner exited without releasing; ownership passes to this copy.
            return true;
        }
    }
}
