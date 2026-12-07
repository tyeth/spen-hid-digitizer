namespace SPenDigitizer.Services;

/// <summary>Shortcuts to the phone's own settings screens.</summary>
public static class DeviceSettings
{
#if ANDROID
    // Samsung S Pen settings (Air actions, Air command, ...). Exported on One UI 2 / Note 9.
    // Its sub-pages (Air command, Air actions) are not exported, so this is as deep as we can link.
    const string SamsungSPenPackage = "com.samsung.android.service.aircommand";
    const string SamsungSPenActivity = "com.samsung.android.service.aircommand.settings.SPenSettingActivity";
#endif

    /// <summary>Opens Samsung's S Pen settings, falling back to the main Settings app.</summary>
    public static bool OpenSPenSettings()
    {
#if ANDROID
        var intent = new Android.Content.Intent();
        intent.SetClassName(SamsungSPenPackage, SamsungSPenActivity);
        return Start(intent) || Start(new Android.Content.Intent(Android.Provider.Settings.ActionSettings));
#else
        return false;
#endif
    }

    /// <summary>Opens the system Bluetooth settings (pairing, removing old pairings).</summary>
    public static bool OpenBluetoothSettings()
    {
#if ANDROID
        return Start(new Android.Content.Intent(Android.Provider.Settings.ActionBluetoothSettings));
#else
        return false;
#endif
    }

#if ANDROID
    static bool Start(Android.Content.Intent intent)
    {
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity is null) return false;
        try
        {
            activity.StartActivity(intent);
            return true;
        }
        catch (Android.Content.ActivityNotFoundException) { return false; }
        catch (Java.Lang.SecurityException) { return false; }
    }
#endif
}
