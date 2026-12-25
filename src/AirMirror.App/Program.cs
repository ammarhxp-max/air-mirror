using System.IO;
using System.Windows;

namespace AirMirror.App;

public static class Program
{
    private const string MutexName = @"Local\AirMirror.App.Single";
    private const string ActivateEventName = @"Local\AirMirror.App.Activate";

    [STAThread]
    public static int Main(string[] args)
    {
        // --self-test <result-file>: start the window against a throw-away data folder, check that it draws and
        // answers its own buttons, write the result to the file, and exit. It never starts a receiver.
        string? selfTestFile = null;
        int st = Array.IndexOf(args, "--self-test");
        if (st >= 0) selfTestFile = st + 1 < args.Length ? args[st + 1] : "air-mirror-self-test.txt";

        using var mutex = new Mutex(true, selfTestFile is null ? MutexName : MutexName + ".selftest", out bool first);
        if (!first)
        {
            // Already running: ask that window to come forward instead of opening a second one.
            try { using var ev = EventWaitHandle.OpenExisting(ActivateEventName); ev.Set(); } catch (Exception) { }
            return 0;
        }

        string baseDir = AppContext.BaseDirectory;
        string dataFolder = selfTestFile is null
            ? Core.Settings.SettingsStore.DefaultFolder()
            : Path.Combine(Path.GetTempPath(), "airmirror-selftest-" + Guid.NewGuid().ToString("N"));

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        using var host = new AppHost(app.Dispatcher, dataFolder, baseDir);
        app.DispatcherUnhandledException += (_, e) =>
        {
            host.Log.Write($"unexpected error: {e.Exception.GetType().Name}: {e.Exception.Message}");
            e.Handled = true;
        };

        var window = new MainWindow(host, Path.Combine(baseDir, "ui"));

        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        var watcher = new Thread(() =>
        {
            while (activate.WaitOne())
                app.Dispatcher.BeginInvoke(() =>
                {
                    if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                    window.Activate();
                });
        }) { IsBackground = true, Name = "activate-watcher" };
        if (selfTestFile is null) watcher.Start();

        int exit = 0;
        if (selfTestFile is not null)
            app.Startup += async (_, _) => exit = await SelfTest.RunAsync(app, window, host, selfTestFile);

        app.Run(window);

        if (selfTestFile is not null) { try { Directory.Delete(dataFolder, true); } catch (IOException) { } }
        return exit;
    }
}
