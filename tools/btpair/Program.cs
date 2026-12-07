using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

class P {
  static async Task<int> Main(string[] a) {
    if (a[0] == "radio") {
      var acc = await Windows.Devices.Radios.Radio.RequestAccessAsync();
      var radios = await Windows.Devices.Radios.Radio.GetRadiosAsync();
      foreach (var r0 in radios.Where(r => r.Kind == Windows.Devices.Radios.RadioKind.Bluetooth)) {
        Console.WriteLine($"radio {r0.Name} state={r0.State} access={acc}");
        if (a.Length > 1 && a[1] == "on" && r0.State != Windows.Devices.Radios.RadioState.On) {
          Console.WriteLine($"set on: {await r0.SetStateAsync(Windows.Devices.Radios.RadioState.On)}");
        }
      }
      var ad = await BluetoothAdapter.GetDefaultAsync();
      Console.WriteLine(ad == null ? "no adapter" : $"adapter {ad.BluetoothAddress:X12} classic={ad.IsClassicSupported}");
      return 0;
    }
    ulong addr = Convert.ToUInt64(a[1].Replace(":", ""), 16);
    var dev = await BluetoothDevice.FromBluetoothAddressAsync(addr);
    if (dev == null) { Console.WriteLine("device not found"); return 2; }
    var p = dev.DeviceInformation.Pairing;
    Console.WriteLine($"name={dev.Name} id={dev.DeviceId} paired={p.IsPaired} canPair={p.CanPair} conn={dev.ConnectionStatus}");
    switch (a[0]) {
      case "status":
        var svc = await dev.GetRfcommServicesAsync(BluetoothCacheMode.Uncached);
        Console.WriteLine($"rfcomm services: {svc.Services.Count}");
        return 0;
      case "unpair":
        var u = await p.UnpairAsync(); Console.WriteLine($"unpair: {u.Status}"); return 0;
      case "pair":
        var c = p.Custom;
        c.PairingRequested += (s, e) => { Console.WriteLine($"pairing requested kind={e.PairingKind} pin={e.Pin}"); e.Accept(); };
        var r = await c.PairAsync(DevicePairingKinds.ConfirmOnly | DevicePairingKinds.ConfirmPinMatch | DevicePairingKinds.DisplayPin | DevicePairingKinds.ProvidePin, DevicePairingProtectionLevel.Default);
        Console.WriteLine($"pair: {r.Status} level={r.ProtectionLevelUsed}");
        return r.Status == DevicePairingResultStatus.Paired || r.Status == DevicePairingResultStatus.AlreadyPaired ? 0 : 1;
    }
    return 3;
  }
}

