using Microsoft.Maui.Handlers;
using SPenDigitizer.Controls;
using SPenDigitizer.Services;

namespace SPenDigitizer.Droid;

public class PenSurfaceHandler : ViewHandler<PenSurface, PenInputView>
{
    public static readonly IPropertyMapper<PenSurface, PenSurfaceHandler> Mapper =
        new PropertyMapper<PenSurface, PenSurfaceHandler>(ViewMapper);

    public PenSurfaceHandler() : base(Mapper) { }

    protected override PenInputView CreatePlatformView()
    {
        var hid = MauiContext!.Services.GetRequiredService<IPenHidService>();
        return new PenInputView(Context, hid);
    }
}
