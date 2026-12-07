using Android.Bluetooth;
using Android.Content;
using Android.Runtime;
using Java.Util.Concurrent;
using SPenDigitizer.Hid;
using SPenDigitizer.Services;

namespace SPenDigitizer.Droid;

/// <summary>
/// Registers the phone as a Bluetooth HID *device* (pen digitizer) using
/// android.bluetooth.BluetoothHidDevice (API 28+, no root). A paired host
/// (Windows, Android, Linux...) then sees a standard HID pen.
/// </summary>
public sealed class AndroidPenHidService : Java.Lang.Object, IPenHidService, IBluetoothProfileServiceListener
{
    // BluetoothProfile.HID_DEVICE
    const ProfileType HidDeviceProfile = (ProfileType)19;
    // BluetoothHidDevice.SUBCLASS1_NONE (0x00) | SUBCLASS2_DIGITIZER_TABLET (0x05)
    const sbyte SdpSubclass = 0x05;
    // BluetoothHidDevice.REPORT_TYPE_INPUT
    const sbyte ReportTypeInput = 1;
    // Minimum gap between reports. BT classic HID comfortably does ~250 Hz of 8-byte reports.
    static readonly TimeSpan MinReportInterval = TimeSpan.FromMilliseconds(4);

    readonly IExecutorService _executor = Executors.NewSingleThreadExecutor()!;
    readonly HidCallback _callback;
    readonly object _gate = new();
    readonly LinkedList<PenState> _queue = new();
    readonly Thread _sender;

    BluetoothAdapter? _adapter;
    BluetoothHidDevice? _hid;
    BluetoothDevice? _host;
    bool _registered;
    bool _proxyRequested;
    TaskCompletionSource<bool>? _startTcs;
    byte[] _lastPayload = PenReportDescriptor.Pack(PenState.OutOfRange);
    string _status = "Not started";
    long _reports, _failed, _dropped;

    public AndroidPenHidService()
    {
        _callback = new HidCallback(this);
        _sender = new Thread(SendLoop) { IsBackground = true, Name = "hid-pen-sender" };
        _sender.Start();
    }

    public event EventHandler<string>? StatusChanged;
    public string Status => _status;
    public bool IsConnected => _host is not null;

    void SetStatus(string s)
    {
        _status = s;
        Android.Util.Log.Info("SPenDigitizer", s);
        StatusChanged?.Invoke(this, s);
    }

    // ---------------------------------------------------------------- lifecycle

    public Task<bool> StartAsync()
    {
        if (_registered) return Task.FromResult(true);
        if (_startTcs is { Task.IsCompleted: false }) return _startTcs.Task;

        try
        {
            var ctx = Android.App.Application.Context;
            var manager = (BluetoothManager?)ctx.GetSystemService(Context.BluetoothService);
            _adapter = manager?.Adapter;
            if (_adapter is null) { SetStatus("No Bluetooth adapter"); return Task.FromResult(false); }
            if (!_adapter.IsEnabled) { SetStatus("Turn Bluetooth on, then tap Start"); return Task.FromResult(false); }

            _startTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            if (_hid is not null)
                Register();
            else if (!_proxyRequested)
            {
                _proxyRequested = _adapter.GetProfileProxy(ctx, this, HidDeviceProfile);
                if (!_proxyRequested) { SetStatus("HID device profile not available on this phone"); _startTcs.TrySetResult(false); }
                else SetStatus("Connecting to HID device profile…");
            }
            return _startTcs.Task;
        }
        catch (Java.Lang.SecurityException)
        {
            SetStatus("Bluetooth permission needed - grant it, then tap Start");
            return Task.FromResult(false);
        }
    }

    public void Stop()
    {
        try
        {
            if (_hid is not null)
            {
                if (_host is not null) _hid.Disconnect(_host);
                if (_registered) _hid.UnregisterApp();
                _adapter?.CloseProfileProxy(HidDeviceProfile, _hid);
            }
        }
        catch (Exception ex) { Android.Util.Log.Warn("SPenDigitizer", ex.ToString()); }
        _hid = null; _host = null; _registered = false; _proxyRequested = false;
        SetStatus("Stopped");
    }

    void Register()
    {
        var dm = Android.App.Application.Context.Resources!.DisplayMetrics!;
        // Physical size in 1/100 inch, long side = X (app is locked to landscape).
        float wIn = Math.Max(dm.WidthPixels / dm.Xdpi, dm.HeightPixels / dm.Ydpi);
        float hIn = Math.Min(dm.WidthPixels / dm.Xdpi, dm.HeightPixels / dm.Ydpi);
        var descriptor = PenReportDescriptor.Build((ushort)(wIn * 100), (ushort)(hIn * 100));

        var sdp = new BluetoothHidDeviceAppSdpSettings(
            "S Pen Digitizer",
            "Pressure-sensitive pen digitizer",
            "SPenDigitizer",
            SdpSubclass,
            descriptor);

        bool ok = _hid!.RegisterApp(sdp, null, null, _executor, _callback);
        if (!ok)
        {
            SetStatus("registerApp failed - another HID app may be registered");
            _startTcs?.TrySetResult(false);
        }
        else SetStatus("Registering HID app…");
    }

    // IBluetoothProfileServiceListener
    public void OnServiceConnected(ProfileType profile, IBluetoothProfile? proxy)
    {
        if (profile != HidDeviceProfile || proxy is null) return;
        _hid = proxy.JavaCast<BluetoothHidDevice>();
        try { Register(); }
        catch (Java.Lang.SecurityException)
        {
            SetStatus("Bluetooth permission needed - grant it, then tap Start");
            _startTcs?.TrySetResult(false);
        }
    }

    public void OnServiceDisconnected(ProfileType profile)
    {
        if (profile != HidDeviceProfile) return;
        _hid = null; _host = null; _registered = false; _proxyRequested = false;
        SetStatus("HID profile service disconnected");
    }

    // ---------------------------------------------------------------- hosts

    public void RequestDiscoverable()
    {
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity is null) return;
        var intent = new Intent(BluetoothAdapter.ActionRequestDiscoverable);
        intent.PutExtra(BluetoothAdapter.ExtraDiscoverableDuration, 120);
        activity.StartActivity(intent);
        SetStatus("Discoverable for 2 min - pair from the PC's Bluetooth settings");
    }

    public IReadOnlyList<HostDevice> GetBondedHosts()
    {
        try
        {
            return _adapter?.BondedDevices?
                .Select(d => new HostDevice($"{d.Name ?? "?"} ({d.Address})", d.Address ?? ""))
                .Where(h => h.Address.Length > 0)
                .ToList() ?? new List<HostDevice>();
        }
        catch (Java.Lang.SecurityException) { return Array.Empty<HostDevice>(); }
    }

    public bool Connect(string address)
    {
        if (_hid is null || _adapter is null || !_registered) { SetStatus("Not registered yet - tap Start"); return false; }
        var dev = _adapter.GetRemoteDevice(address);
        bool ok = dev is not null && _hid.Connect(dev);
        SetStatus(ok ? $"Connecting to {dev?.Name}…" : "Connect failed");
        return ok;
    }

    public void Disconnect()
    {
        if (_hid is not null && _host is not null) _hid.Disconnect(_host);
    }

    // ---------------------------------------------------------------- reports

    public void Submit(in PenState state)
    {
        lock (_gate)
        {
            // Coalesce moves: if the newest queued state has the same buttons/tip/range,
            // overwrite it. Transitions (pen down/up, button) are always kept in order.
            if (_queue.Last is { } last && SameFlags(last.Value, state))
                last.Value = state;
            else
                _queue.AddLast(state);

            while (_queue.Count > 32) _queue.RemoveFirst();
            Monitor.Pulse(_gate);
        }
    }

    static bool SameFlags(in PenState a, in PenState b) =>
        a.Tip == b.Tip && a.Barrel == b.Barrel && a.Eraser == b.Eraser && a.Invert == b.Invert && a.InRange == b.InRange;

    void SendLoop()
    {
        var lastSend = DateTime.MinValue;
        while (true)
        {
            PenState s;
            lock (_gate)
            {
                while (_queue.Count == 0) Monitor.Wait(_gate);
                s = _queue.First!.Value;
                _queue.RemoveFirst();
            }

            var wait = MinReportInterval - (DateTime.UtcNow - lastSend);
            if (wait > TimeSpan.Zero) Thread.Sleep(wait);

            var payload = PenReportDescriptor.Pack(s);
            _lastPayload = payload;
            var hid = _hid; var host = _host;
            if (hid is null || host is null)
            {
                if (++_dropped % 200 == 1) Android.Util.Log.Debug("SPenDigitizer", $"dropping report: hid={hid is not null} host={host is not null}");
            }
            else
            {
                try
                {
                    bool sent = hid.SendReport(host, PenReportDescriptor.ReportId, payload);
                    _reports++;
                    if (!sent) { _failed++; Android.Util.Log.Warn("SPenDigitizer", $"sendReport returned false ({_failed}/{_reports})"); }
                    else if (_reports % 100 == 1) Android.Util.Log.Debug("SPenDigitizer", $"report #{_reports} {Convert.ToHexString(payload)}");
                }
                catch (Exception ex) { Android.Util.Log.Warn("SPenDigitizer", ex.Message); }
            }
            lastSend = DateTime.UtcNow;
        }
    }

    // ---------------------------------------------------------------- callback

    sealed class HidCallback : BluetoothHidDevice.Callback
    {
        readonly AndroidPenHidService _svc;
        public HidCallback(AndroidPenHidService svc) => _svc = svc;

        public override void OnAppStatusChanged(BluetoothDevice? pluggedDevice, bool registered)
        {
            _svc._registered = registered;
            if (!registered)
            {
                _svc.SetStatus("HID app unregistered");
                _svc._startTcs?.TrySetResult(false);
                return;
            }

            _svc.SetStatus("Registered - pair/connect from the PC, or pick a host and Connect");
            _svc._startTcs?.TrySetResult(true);

            // pluggedDevice = host we were last virtually-cabled to; reconnect automatically.
            if (pluggedDevice is not null)
            {
                try { _svc._hid?.Connect(pluggedDevice); } catch (Java.Lang.SecurityException) { }
            }
        }

        public override void OnConnectionStateChanged(BluetoothDevice? device, ProfileState state)
        {
            string name = "host";
            try { name = device?.Name ?? device?.Address ?? "host"; } catch (Java.Lang.SecurityException) { }

            switch (state)
            {
                case ProfileState.Connected:
                    _svc._host = device;
                    _svc.SetStatus($"Connected to {name}");
                    break;
                case ProfileState.Connecting:
                    _svc.SetStatus($"Connecting to {name}…");
                    break;
                case ProfileState.Disconnected:
                    if (_svc._host?.Address == device?.Address) _svc._host = null;
                    _svc.SetStatus($"Disconnected from {name}");
                    break;
            }
        }

        public override void OnGetReport(BluetoothDevice? device, sbyte type, sbyte id, int bufferSize)
        {
            // Hosts (Windows in particular) may poll the input report once after connecting.
            if (device is null || _svc._hid is null) return;
            if (type == ReportTypeInput && id == PenReportDescriptor.ReportId)
                _svc._hid.ReplyReport(device, type, id, _svc._lastPayload);
            else
                _svc._hid.ReportError(device, 2 /* ERROR_RSP_INVALID_RPT_ID */);
        }
    }
}
