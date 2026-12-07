using SPenDigitizer.Controls;
using SPenDigitizer.Services;

namespace SPenDigitizer;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureMauiHandlers(handlers =>
            {
#if ANDROID
                handlers.AddHandler<PenSurface, SPenDigitizer.Droid.PenSurfaceHandler>();
#endif
            });

#if ANDROID
        builder.Services.AddSingleton<IPenHidService, SPenDigitizer.Droid.AndroidPenHidService>();
#else
        builder.Services.AddSingleton<IPenHidService, NullPenHidService>();
#endif
        builder.Services.AddSingleton<MainPage>();

        return builder.Build();
    }
}
