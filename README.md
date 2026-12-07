# S Pen HID Digitizer

Turn a Samsung Galaxy Note 9 (or any Android 9+ phone/tablet with an active stylus) into a
**Bluetooth HID pen digitizer** — X/Y, tip switch, in-range (hover), barrel button and
4096-level pressure — with **no root and no software on the PC**.

The phone registers itself through Android's `BluetoothHidDevice` API (API 28+) with a HID
report descriptor that follows Microsoft's
[digitizer descriptor rules](https://learn.microsoft.com/en-us/windows-hardware/design/component-guidelines/supporting-usages-in-digitizer-report-descriptors).
To Windows it looks like any other pen, so pressure arrives through Windows Ink. The same
descriptor matches the [Android stylus HID reference](https://source.android.com/docs/core/interaction/accessories/stylus),
so Android and Linux hosts should work too.

> Status: **untested scaffold**. The code is written but has not yet been built or run on hardware.
> See [Hand-off / next steps](#hand-off--next-steps).

## Layout

```
src/SPenDigitizer/                .NET MAUI app (Android target)
  Hid/PenReportDescriptor.cs      HID descriptor + 7-byte report packing (platform-agnostic)
  Services/IPenHidService.cs      service interface (+ no-op for non-Android)
  Controls/PenSurface.cs          MAUI view that fills the screen
  MainPage.cs                     control strip + pen surface
  Platforms/Android/
    AndroidPenHidService.cs       BluetoothHidDevice registration, connect, report sender thread
    PenInputView.cs               native View: S Pen touch + hover MotionEvents -> PenState
    PenSurfaceHandler.cs          MAUI handler mapping PenSurface -> PenInputView
    MainActivity.cs               landscape, immersive, keep-screen-on, BT permissions
tests/SPenDigitizer.Tests/        xUnit tests for the descriptor (no MAUI workload needed)
.github/workflows/build.yml       CI: unit tests + APK build (artifact: SPenDigitizer-apk)
```

Why a native view rather than Blazor Hybrid? The input surface has to see raw `MotionEvent`s
(tool type, pressure, hover, stylus buttons) with minimum latency. A WebView adds a hop, and
Samsung's S Pen pressure through `PointerEvent` is inconsistent. The rest of the UI can move to
Blazor later if wanted.

## HID report

Report ID 1, 7-byte payload:

| Byte | Field |
|---|---|
| 0 | bit0 Tip Switch, bit1 Barrel Switch, bit2 Invert, bit3 Eraser, bit4 In Range, bits5-7 padding |
| 1-2 | X, 0..32767, little-endian (physical max = screen long side, 1/100 inch) |
| 3-4 | Y, 0..32767 (physical max = screen short side) |
| 5-6 | Tip Pressure, 0..4095 |

Top-level usage is Digitizer/Pen (0x0D/0x02, "integrated pen"). `PenReportDescriptor.Build(..., integratedPen: false)`
switches to Digitizer/Digitizer (0x0D/0x01, "external pen") if Windows treats it oddly.

## Build

Requirements: .NET 10 SDK, `dotnet workload install maui-android`, Android SDK (API 36 platform), JDK 17.

```sh
dotnet test tests/SPenDigitizer.Tests
dotnet build src/SPenDigitizer -t:InstallAndroidDependencies -f net10.0-android -p:AcceptAndroidSdkLicenses=True
dotnet build src/SPenDigitizer -t:Run -f net10.0-android        # deploy to a USB-connected phone
dotnet publish src/SPenDigitizer -c Release -f net10.0-android   # sideloadable *-Signed.apk
```

CI builds the APK on every push. Download it from the workflow run's artifacts.

## Using it

1. Install and open the app on the phone. Grant Bluetooth permission if asked. The status line should read **Registered**.
2. If the PC was ever paired with the phone before, **remove that pairing on both sides first**. Windows caches
   the old service list and won't notice the new HID service.
3. Tap **Discoverable**, then on Windows go to *Settings → Bluetooth & devices → Add device → Bluetooth* and pick the phone.
4. Once paired, the status should read **Connected to <PC>**. Next time, the app reconnects on start. You can also pick
   the PC under *Paired host* and tap **Connect**.
5. Draw with the S Pen. Hover moves the cursor, touching draws with pressure, and the side button is the barrel button
   (right click by default in Windows).

Tips:
- Turn off **Air Command** / Air actions on the phone (Settings → Advanced features → S Pen) so the side button doesn't
  open Samsung's menu while hovering.
- With several monitors, Windows maps the pen to one screen. Pick which in *Control Panel → Tablet PC Settings → Setup → Pen input*.
- Apps that only use WinTab (older GIMP, some Krita configs) need their Windows Ink / pointer input option switched on.

## Hand-off / next steps

Nothing here has been compiled or run yet. In order:

1. **Build.** Get `dotnet build -f net10.0-android` green. Fix any Xamarin.Android binding name/signature mismatches,
   most likely in `AndroidPenHidService.cs`: `BluetoothHidDevice.Callback` overrides, `RegisterApp` and `ReplyReport` argument types,
   and `ProfileType` 19.
2. **Run `dotnet test`.** These tests check the descriptor structure.
3. **On the phone:** confirm `registerApp` succeeds. Some Samsung firmware ships with the HID Device profile disabled. If `GetProfileProxy`
   returns false or `OnAppStatusChanged(registered:false)` fires, note the phone's Android version and One UI build. Check logcat tag `SPenDigitizer`.
4. **Pair with Windows 11.** The device should appear under *Device Manager → Human Interface Devices* as a "HID-compliant pen".
   Test pressure in Paint, Krita (Windows Ink mode) or <https://patrickhlauke.github.io/getting-touch-to-work-on-the-web/tests/pointer-events/pointer-pressure.html>.
5. If Windows enumerates the device but ignores the pen: try `integratedPen: false`. Then try adding X/Y Tilt (0x3D/0x3E) or a
   Scan Time usage. Compare against Microsoft's sample pen descriptor.
6. Nice-to-haves: an "active area" selector (map a sub-rectangle or match the monitor aspect ratio), a relative mouse mode
   for the finger, a second top-level collection for keyboard shortcuts (undo/brush size) on screen buttons, and
   optional USB/Wi-Fi transport.

## License

MIT
