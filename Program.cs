using Avalonia;

namespace OppoPodsManager;

internal static class Program
{
    internal const string SingleInstanceMutexName = @"Local\OppoPodsManager.SingleInstance";
    internal const string ShowWindowEventName = @"Local\OppoPodsManager.ShowMainWindow";

    private static void Main(string[] args)
    {
        using var singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
#if WINDOWS
            if (!App.IsMinimizedStartup())
            {
                try
                {
                    if (EventWaitHandle.TryOpenExisting(ShowWindowEventName, out var showEvent))
                    {
                        using (showEvent)
                            showEvent.Set();
                    }
                }
                catch
                {
                }
            }
#endif
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder
        .Configure<App>()
        .UsePlatformDetect()
        .LogToTrace();
}
