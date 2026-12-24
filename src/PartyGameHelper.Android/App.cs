using Microsoft.AspNetCore.Components.WebView.Maui;

namespace PartyGameHelper.Android;

public sealed class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var ground = Color.FromArgb("#0B3447");
        var view = new BlazorWebView { HostPage = "wwwroot/index.html", BackgroundColor = ground };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(PartyGameHelper.UI.Shell) });

        var page = new ContentPage { Content = view, BackgroundColor = ground };
        page.Loaded += (_, _) => DeviceDisplay.Current.KeepScreenOn = true;
        return new Window(page) { Title = "PartyGameHelper" };
    }
}
