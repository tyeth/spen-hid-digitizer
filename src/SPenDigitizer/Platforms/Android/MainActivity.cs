using Android;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.App;
using AndroidX.Core.View;
using SPenDigitizer.Services;

namespace SPenDigitizer.Droid;

[Activity(
    Theme = "@style/Maui.MainTheme.NoActionBar",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    // Landscape: long side of the screen = X axis, matching a typical monitor.
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        HideSystemBars();

        if (Build.VERSION.SdkInt >= BuildVersionCodes.S)
        {
            ActivityCompat.RequestPermissions(this,
                new[] { Manifest.Permission.BluetoothConnect, Manifest.Permission.BluetoothAdvertise }, 1);
        }
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (grantResults.All(r => r == Permission.Granted))
            _ = IPlatformApplication.Current?.Services.GetService<IPenHidService>()?.StartAsync();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) HideSystemBars();
    }

    protected override void OnDestroy()
    {
        if (IsFinishing)
            IPlatformApplication.Current?.Services.GetService<IPenHidService>()?.Stop();
        base.OnDestroy();
    }

    void HideSystemBars()
    {
        if (Window is null) return;
        WindowCompat.SetDecorFitsSystemWindows(Window, false);
        var controller = WindowCompat.GetInsetsController(Window, Window.DecorView);
        if (controller is null) return;
        controller.Hide(WindowInsetsCompat.Type.SystemBars());
        controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
    }
}
