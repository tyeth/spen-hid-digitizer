namespace SPenDigitizer;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var services = activationState?.Context.Services
            ?? throw new InvalidOperationException("No MAUI services available");
        return new Window(services.GetRequiredService<MainPage>()) { Title = "S Pen Digitizer" };
    }
}
