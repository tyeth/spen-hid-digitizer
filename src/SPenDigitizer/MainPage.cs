using SPenDigitizer.Controls;
using SPenDigitizer.Services;

namespace SPenDigitizer;

/// <summary>
/// Thin control strip on top, the rest of the screen is the drawing surface.
/// Written in C# (no XAML) to keep the project small.
/// </summary>
public class MainPage : ContentPage
{
    readonly IPenHidService _hid;
    readonly Label _status = new() { TextColor = Colors.White, VerticalOptions = LayoutOptions.Center, FontSize = 12 };
    readonly Picker _hosts = new() { Title = "Paired host", WidthRequest = 220, TextColor = Colors.White, TitleColor = Colors.Gray };

    public MainPage(IPenHidService hid)
    {
        _hid = hid;
        BackgroundColor = Colors.Black;
        _hid.StatusChanged += (_, s) => MainThread.BeginInvokeOnMainThread(() => _status.Text = s);

        var start = Btn("Start", async () => await _hid.StartAsync());
        var discoverable = Btn("Discoverable", () => _hid.RequestDiscoverable());
        var refresh = Btn("Refresh", RefreshHosts);
        var connect = Btn("Connect", () =>
        {
            if (_hosts.SelectedItem is HostDevice h) _hid.Connect(h.Address);
        });
        var disconnect = Btn("Disconnect", () => _hid.Disconnect());
        var spenSettings = Btn("S Pen settings", () => DeviceSettings.OpenSPenSettings());
        var btSettings = Btn("BT settings", () => DeviceSettings.OpenBluetoothSettings());

        var bar = new HorizontalStackLayout
        {
            Spacing = 6,
            Padding = new Thickness(6, 2),
            Children = { start, discoverable, _hosts, refresh, connect, disconnect, spenSettings, btSettings, _status },
        };

        var surface = new PenSurface { BackgroundColor = Color.FromArgb("#111418") };

        var grid = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) },
        };
        grid.Add(bar, 0, 0);
        grid.Add(surface, 0, 1);
        Content = grid;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _hid.StartAsync();
        RefreshHosts();
    }

    void RefreshHosts()
    {
        _hosts.ItemsSource = _hid.GetBondedHosts().ToList();
        _hosts.ItemDisplayBinding = new Binding(nameof(HostDevice.Name));
    }

    static Button Btn(string text, Action onClick)
    {
        var b = new Button
        {
            Text = text,
            TextColor = Colors.Black,
            BackgroundColor = Color.FromArgb("#90CAF9"),
            FontSize = 12,
            Padding = new Thickness(8, 2),
            HeightRequest = 36,
        };
        b.Clicked += (_, _) => onClick();
        return b;
    }
}
