using System.Diagnostics;
using System.Net.NetworkInformation;
using NetSpeedMeter.Helpers;
using NetSpeedMeter.Models;

namespace NetSpeedMeter.Services;

public sealed class NetworkSpeedService : IDisposable
{
    private static readonly string[] VirtualAdapterKeywords =
        ["Hyper-V", "VMware", "VirtualBox", "WSL", "Bluetooth", "vEthernet", "Virtual Adapter"];

    private static readonly NetworkInterfaceType[] ExcludedInterfaceTypes =
        [NetworkInterfaceType.Loopback, NetworkInterfaceType.Tunnel];

    private readonly object _countersLock = new();
    private readonly Stopwatch _elapsedSinceLastSample = new();
    private readonly Dictionary<string, AdapterByteCounters> _previousCounters = new(StringComparer.Ordinal);

    private IReadOnlyList<NetworkInterface> _includedAdapters = [];
    private string? _selectedAdapterName;
    private volatile bool _isAdapterListStale = true;

    public NetworkSpeedService()
    {
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
    }

    public NetworkSample Sample()
    {
        lock (_countersLock)
        {
            if (_isAdapterListStale)
            {
                _isAdapterListStale = false;
                _includedAdapters = EnumerateIncludedAdapters(_selectedAdapterName);
            }

            var elapsedSeconds = _elapsedSinceLastSample.Elapsed.TotalSeconds;
            var isFirstSample = !_elapsedSinceLastSample.IsRunning;
            _elapsedSinceLastSample.Restart();

            var (receivedBytes, sentBytes) = CollectByteDeltas();
            if (isFirstSample || elapsedSeconds <= 0d)
            {
                return NetworkSample.Idle;
            }

            return new NetworkSample(
                CalculateBytesPerSecond(receivedBytes, elapsedSeconds),
                CalculateBytesPerSecond(sentBytes, elapsedSeconds));
        }
    }

    /// <summary>Forgets previous counters so a resume from sleep or display change cannot produce a fake spike.</summary>
    public void ResetBaseline()
    {
        lock (_countersLock)
        {
            _previousCounters.Clear();
            _elapsedSinceLastSample.Reset();
            _isAdapterListStale = true;
        }
    }

    public void SelectAdapter(string? adapterName)
    {
        lock (_countersLock)
        {
            if (string.Equals(_selectedAdapterName, adapterName, StringComparison.Ordinal))
            {
                return;
            }

            _selectedAdapterName = adapterName;
        }

        ResetBaseline();
    }

    public static IReadOnlyList<string> GetSelectableAdapterNames() =>
        GetActiveAdapters()
            .Select(adapter => adapter.Name)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
    }

    private (long ReceivedBytes, long SentBytes) CollectByteDeltas()
    {
        long receivedTotal = 0;
        long sentTotal = 0;
        var seenAdapterIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var adapter in _includedAdapters)
        {
            if (!TryReadCounters(adapter, out var current))
            {
                continue;
            }

            seenAdapterIds.Add(adapter.Id);
            if (_previousCounters.TryGetValue(adapter.Id, out var previous))
            {
                // A negative delta means the counter reset or the adapter was re-created; count it as no traffic.
                receivedTotal += Math.Max(0L, current.BytesReceived - previous.BytesReceived);
                sentTotal += Math.Max(0L, current.BytesSent - previous.BytesSent);
            }

            _previousCounters[adapter.Id] = current;
        }

        foreach (var goneAdapterId in _previousCounters.Keys.Where(id => !seenAdapterIds.Contains(id)).ToList())
        {
            _previousCounters.Remove(goneAdapterId);
        }

        return (receivedTotal, sentTotal);
    }

    private static bool TryReadCounters(NetworkInterface adapter, out AdapterByteCounters counters)
    {
        try
        {
            var statistics = adapter.GetIPStatistics();
            counters = new AdapterByteCounters(statistics.BytesReceived, statistics.BytesSent);
            return true;
        }
        catch (Exception exception) when (exception is NetworkInformationException or PlatformNotSupportedException or InvalidOperationException)
        {
            Debug.WriteLine($"[{AppPaths.ApplicationName}] Could not read counters for '{adapter.Name}': {exception.Message}");
            counters = default;
            return false;
        }
    }

    private static double CalculateBytesPerSecond(long bytes, double elapsedSeconds) => bytes / elapsedSeconds;

    private static List<NetworkInterface> EnumerateIncludedAdapters(string? selectedAdapterName)
    {
        var activeAdapters = GetActiveAdapters();
        if (selectedAdapterName is not null)
        {
            return activeAdapters
                .Where(adapter => string.Equals(adapter.Name, selectedAdapterName, StringComparison.Ordinal))
                .ToList();
        }

        return activeAdapters.Where(adapter => !IsVirtualAdapter(adapter)).ToList();
    }

    private static List<NetworkInterface> GetActiveAdapters()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up
                    && !ExcludedInterfaceTypes.Contains(adapter.NetworkInterfaceType))
                .ToList();
        }
        catch (NetworkInformationException exception)
        {
            Debug.WriteLine($"[{AppPaths.ApplicationName}] Could not list network adapters: {exception.Message}");
            return [];
        }
    }

    private static bool IsVirtualAdapter(NetworkInterface adapter) =>
        VirtualAdapterKeywords.Any(keyword =>
            adapter.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || adapter.Description.Contains(keyword, StringComparison.OrdinalIgnoreCase));

    private void OnNetworkAddressChanged(object? sender, EventArgs eventArgs) => _isAdapterListStale = true;

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs eventArgs) => _isAdapterListStale = true;
}
