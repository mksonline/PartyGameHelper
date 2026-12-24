using Microsoft.AspNetCore.Components.WebView.Maui;
using PartyGameHelper.UI;

namespace PartyGameHelper.Android;

public sealed class App(BackButton back) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var ground = Color.FromArgb("#0B3447");
        var view = new BlazorWebView { HostPage = "wwwroot/index.html", BackgroundColor = ground };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(PartyGameHelper.UI.Shell) });

        var page = new GamePage(back) { Content = view, BackgroundColor = ground };
        page.Loaded += (_, _) => DeviceDisplay.Current.KeepScreenOn = true;
        return new Window(page) { Title = "PartyGameHelper" };
    }
}

/// <summary>Older versions of Android bring the back button here. Newer ones bring it to <see cref="MainActivity"/>.</summary>
public sealed class GamePage(BackButton back) : ContentPage
{
    protected override bool OnBackButtonPressed()
    {
        MainActivity.GoBack(back);
        return true;
    }
}
