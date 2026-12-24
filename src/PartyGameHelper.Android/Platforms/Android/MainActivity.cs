using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Activity;
using AndroidX.Core.View;
using PartyGameHelper.UI;

namespace PartyGameHelper.Android;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (IPlatformApplication.Current?.Services.GetService<BackButton>() is { } back)
            OnBackPressedDispatcher.AddCallback(this, new BackCallback(back));
    }

    /// <summary>One step back in the app, or out of it from the page with all games. The app stays open behind the others.</summary>
    internal static async void GoBack(BackButton back)
    {
        try
        {
            if (back.Pressed is { } pressed && await pressed())
                return;
        }
        catch (Exception)
        {
            // The page isn't there to answer, so let the person out.
        }

        Platform.CurrentActivity?.MoveTaskToBack(true);
    }

    private sealed class BackCallback(BackButton back) : OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed() => GoBack(back);
    }

    /// <summary>Always full screen. A swipe from the edge shows the system bars for a moment.</summary>
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (!hasFocus || Window is null || WindowCompat.GetInsetsController(Window, Window.DecorView) is not { } bars)
            return;

        bars.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
        bars.Hide(WindowInsetsCompat.Type.SystemBars());
    }
}
