using Microsoft.UI.Xaml;
using CloudmoreEMH.Services;

namespace CloudmoreEMH;

public partial class App : Application
{
    private Window? _window;

    public static App Instance => (App)Current;
    public static AppState State => AppState.Current;
    public static Window? MainWindow => (Current as App)?._window;

    public App()
    {
        AppPaths.StartupTrace("App constructor start");
        InitializeComponent();
        AppPaths.StartupTrace("App InitializeComponent complete");
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) AppPaths.WriteCrashLog("appdomain", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppPaths.WriteCrashLog("task", args.Exception);
            args.SetObserved();
        };
        UnhandledException += (_, args) =>
        {
            AppPaths.WriteCrashLog("unhandled", args.Exception);
        };
        AppPaths.StartupTrace("App handlers installed");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            AppPaths.StartupTrace("OnLaunched start");
            State.LoadInitial();
            AppPaths.StartupTrace($"State loaded: questions={State.Questions.Count}, onboarding={State.Settings.OnboardingCompleted}");
            AppPaths.StartupTrace($"Data root={AppPaths.Root}; papers={AppPaths.PapersFolder}");
            ThemeManager.Apply(State.Settings.AccentColor);
            AppPaths.StartupTrace("Theme applied");
            _window = new MainWindow();
            AppPaths.StartupTrace("MainWindow constructed");
            _window.Activate();
            AppPaths.StartupTrace("MainWindow activated");
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("startup", ex);
            AppPaths.StartupTrace("STARTUP FAILED: " + ex);
            throw;
        }
    }
}
