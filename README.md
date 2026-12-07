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

> Status: **working end to end on a Galaxy Note 9 (SM-N960F, Android 10) to Windows 11** (2026-12-07).
> The phone registers as a HID device, Windows enumerates a "HID-compliant pen" (integrated pen), and
> phone strokes arrive as `PT_PEN` `WM_POINTER` events with pressure (Windows scales 0..4095 to 0..1024).
> Not yet tried: a real hand-drawn S Pen session, drawing apps, Android/Linux hosts. See [Findings](#findings).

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
- **Stop the S Pen side button opening Samsung menus.** On the phone go to *Settings → Advanced features → S Pen*.
  The app's **S Pen settings** button opens that page directly, as does
  `adb shell am start -n com.samsung.android.service.aircommand/.settings.SPenSettingActivity`.
  Samsung doesn't let other apps open the Air command or Air actions sub-pages directly, so tap through from there:
  - *Air command*: turn off "Open Air command with Pen button" (pressing the button while hovering). You can also turn off the floating Air command icon.
  - *Air actions*: turn off "Hold down Pen button to" (by default it opens the camera).
  - Or check and set them over adb. These are Samsung system settings, verified on a Note 9 with One UI 2 and Android 10:
    ```sh
    adb shell settings list system | grep -E "air_cmd|air_button|spen_air_action"
    adb shell settings put system open_air_cmd_using_spen_btn 0   # button-while-hovering opens Air command
    adb shell settings put system spen_air_action 0               # Air actions (hold button, gestures)
    adb shell settings put system air_button_onoff 0              # floating Air command icon (optional)
    ```
- With several monitors, Windows maps the pen to one screen. Pick which in *Control Panel → Tablet PC Settings → Setup → Pen input*.
- Apps that only use WinTab (older GIMP, some Krita configs) need their Windows Ink / pointer input option switched on.

## Findings

- **Samsung firmware allows it.** `registerApp` succeeds on N960FXXSAFWB3 (Android 10), with no root.
- **Pair after the app is registered.** An older phone-to-PC pairing hides the HID service. Unpair, then pair again
  with the app running. The app reconnects to the last host on start (`OnAppStatusChanged` gives the plugged device).
- **Windows maps it as an integrated pen** to the primary display (`GetPointerDevices`: type 1). Use Tablet PC Settings
  to pick a different monitor.
- **Pen input does not move `GetCursorPos`.** Check with `tools/penwin` (pointer messages) or `tools/rawpen` (raw HID reports) instead.
- **Android host:** a uhid device using this descriptor on the Note 9 (kernel 4.9) is classed as an *indirect* stylus
  (pointer mode, sources 0x6103), not a direct touchscreen pen. That is fine for a tablet-style device, but it differs
  from Windows.
- On Android 10, `adb shell input stylus ...` injects tool type *Unknown*, and the view accepts it for testing.
- The APK is signed with a fixed, **public test key** (`src/SPenDigitizer/spen-debug.keystore`, password `android`),
  so CI and local builds install over each other. Do not use it for a store release.

## Testing without touching the hardware

```powershell
# phone (adb): inject a stylus stroke (pressure 1.0) through the app
adb shell input stylus swipe 600 700 2400 900 800
# phone (adb): virtual HID stylus on the phone itself, with a pressure ramp (Android host test)
adb push tools/virtual-stylus.json /data/local/tmp/ ; adb shell hid /data/local/tmp/virtual-stylus.json
# Windows: Bluetooth radio, pair, unpair, status (WinRT, no UI). Phone confirm can be tapped via adb/uiautomator.
dotnet run --project tools/btpair -- radio on
dotnet run --project tools/btpair -- pair BC:A5:8B:30:F6:33
# Windows: log raw HID pen reports / WM_POINTER pen messages for N seconds
dotnet run --project tools/rawpen -- 15
dotnet run --project tools/penwin -- 15
```

## Next steps

1. Draw by hand with the S Pen in a Windows Ink app (for example Paint, Krita, or Photoshop with Windows Ink) and check pressure and the barrel button.
2. Check latency and report rate (currently at most 250 Hz, with moves coalesced).
3. Active-area (like ShareX capture selector) / aspect-ratio mapping to the monitor (16:9 monitor vs 18.5:9 phone), and monitor selection.
4. Optional X/Y tilt. The Note 9 kernel exposes ABS_TILT_X/Y (-63..63), so check whether `AXIS_TILT` comes through.
5. Look at keeping the app alive while the screen is dimmed.

## License

MIT
