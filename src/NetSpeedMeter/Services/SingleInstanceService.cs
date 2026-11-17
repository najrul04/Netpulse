using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using NetSpeedMeter.Helpers;

namespace NetSpeedMeter.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\" + AppPaths.ChannelIdentifier + ".SingleInstance";
    // The kernel object keeps its old name so a newer copy can still wake an older running one.
    private const string ShowEventName = @"Local\" + AppPaths.ChannelIdentifier + ".ShowOverlay";
    private const uint SecurityDescriptorRevision = 1;
    private static readonly TimeSpan PreviousInstanceExitTimeout = TimeSpan.FromSeconds(10);

    private Mutex? _mutex;
    private WaitHandle? _showEvent;
    private RegisteredWaitHandle? _showRegistration;

    /// <summary>Raised on a thread-pool thread when a second copy asks this one to show its window and bar.</summary>
    public event EventHandler? ShowRequested;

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

        _showEvent = CreateShowEvent();
        _showRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => ShowRequested?.Invoke(this, EventArgs.Empty),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
        return true;
    }

    public static void SignalRunningInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var showEvent))
            {
                using (showEvent)
                {
                    NativeWindowHelper.AllowAnyProcessToTakeForeground();
                    showEvent.Set();
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Only an older build's elevated copy, whose event is admin-only, ends up here; the second copy simply exits.
        }
    }

    public void Dispose()
    {
        _showRegistration?.Unregister(null);
        _showEvent?.Dispose();
        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }
    }

    /// <summary>
    /// An elevated copy (Start with Windows runs one through the logon task) would otherwise create the event with
    /// an admin-only access list, and a normal Start menu launch could not wake it, so nothing would appear.
    /// This grants the signed-in user and SYSTEM access and labels the event medium integrity, so a normal copy
    /// of the same user can open and set it.
    /// </summary>
    private static WaitHandle CreateShowEvent()
    {
        var handle = TryCreateEventOpenToCurrentUser();
        return handle is null
            ? new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName)
            : new NativeEventWaitHandle(handle);
    }

    private static SafeWaitHandle? TryCreateEventOpenToCurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User?.Value;
        if (userSid is null)
        {
            return null;
        }

        var sddl = $"D:(A;;GA;;;{userSid})(A;;GA;;;SY)S:(ML;;NW;;;ME)";
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(sddl, SecurityDescriptorRevision, out var descriptor, IntPtr.Zero))
        {
            return null;
        }

        try
        {
            var attributes = new SecurityAttributes
            {
                Length = Marshal.SizeOf<SecurityAttributes>(),
                SecurityDescriptor = descriptor,
                InheritHandle = false,
            };
            var handle = CreateEvent(ref attributes, manualReset: false, initialState: false, ShowEventName);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return null;
            }

            return handle;
        }
        finally
        {
            LocalFree(descriptor);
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

    /// <summary>Wraps an event created through Win32 so the thread pool can wait on it like any other handle.</summary>
    private sealed class NativeEventWaitHandle : WaitHandle
    {
        public NativeEventWaitHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Length;
        public IntPtr SecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        public bool InheritHandle;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateEventW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateEvent(
        ref SecurityAttributes attributes,
        [MarshalAs(UnmanagedType.Bool)] bool manualReset,
        [MarshalAs(UnmanagedType.Bool)] bool initialState,
        string name);

    [DllImport("advapi32.dll", EntryPoint = "ConvertStringSecurityDescriptorToSecurityDescriptorW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(
        string stringSecurityDescriptor,
        uint revision,
        out IntPtr securityDescriptor,
        IntPtr securityDescriptorSize);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
