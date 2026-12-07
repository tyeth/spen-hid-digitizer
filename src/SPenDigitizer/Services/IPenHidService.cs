using SPenDigitizer.Hid;

namespace SPenDigitizer.Services;

public record HostDevice(string Name, string Address);

/// <summary>Turns stylus samples into HID pen reports sent to a paired host.</summary>
public interface IPenHidService
{
    event EventHandler<string>? StatusChanged;
    string Status { get; }
    bool IsConnected { get; }

    /// <summary>Registers the HID device app with the OS. Safe to call repeatedly.</summary>
    Task<bool> StartAsync();
    void Stop();

    void RequestDiscoverable();
    IReadOnlyList<HostDevice> GetBondedHosts();
    bool Connect(string address);
    void Disconnect();

    /// <summary>Queue a pen state. Called from the UI thread at input rate.</summary>
    void Submit(in PenState state);
}

/// <summary>No-op implementation for non-Android targets.</summary>
public sealed class NullPenHidService : IPenHidService
{
    public event EventHandler<string>? StatusChanged { add { } remove { } }
    public string Status => "HID device mode is only supported on Android";
    public bool IsConnected => false;
    public Task<bool> StartAsync() => Task.FromResult(false);
    public void Stop() { }
    public void RequestDiscoverable() { }
    public IReadOnlyList<HostDevice> GetBondedHosts() => Array.Empty<HostDevice>();
    public bool Connect(string address) => false;
    public void Disconnect() { }
    public void Submit(in PenState state) { }
}
