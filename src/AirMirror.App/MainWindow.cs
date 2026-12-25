using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using AirMirror.Core.Session;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

namespace AirMirror.App;

/// <summary>
/// The main window: a WebView2 that draws the interface from the controller's real state and sends button presses
/// back. The page can reach nothing but its own folder, and only messages from that page are accepted.
/// </summary>
internal sealed class MainWindow : Window
{
    public const string HostName = "airmirror.app";
    private static readonly Color Ink = Color.FromRgb(0x0b, 0x0b, 0x0c);

    private readonly AppHost _host;
    private readonly string _uiFolder;
    private readonly WebView2 _web = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0b, 0x0b, 0x0c) };
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task Ready => _ready.Task;
    public WebView2 Web => _web;

    public MainWindow(AppHost host, string uiFolder)
    {
        _host = host;
        _uiFolder = uiFolder;
        Title = AppHost.AppName;
        Width = 1000; Height = 680; MinWidth = 760; MinHeight = 560;
        Background = new SolidColorBrush(Ink);
        Content = _web;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        Loaded += async (_, _) => await InitializeWebAsync();
        host.Controller.StateChanged += OnState;
        Closed += (_, _) => host.Controller.StateChanged -= OnState;
    }

    private async Task InitializeWebAsync()
    {
        try
        {
            string data = Path.Combine(_host.DataFolder, "WebView2");
            var env = await CoreWebView2Environment.CreateAsync(null, data);
            await _web.EnsureCoreWebView2Async(env);
        }
        catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            _host.Log.Write($"WebView2 could not start: {ex.GetType().Name}");
            MessageBox.Show(this,
                "Air Mirror needs the Microsoft WebView2 Runtime to draw its window. It comes with Windows 11 and with Microsoft Edge, " +
                "but this PC doesn't seem to have it.\n\nInstall it from Microsoft (search for \"WebView2 Runtime\"), then open Air Mirror again.",
                AppHost.AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            _ready.TrySetException(ex);
            Close();
            return;
        }

        CoreWebView2 core = _web.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.SetVirtualHostNameToFolderMapping(HostName, _uiFolder, CoreWebView2HostResourceAccessKind.Deny);

        core.NavigationStarting += (_, e) =>
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? u) || !string.Equals(u.Host, HostName, StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
        };
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.WebMessageReceived += OnWebMessage;
        core.ProcessFailed += (_, e) =>
        {
            _host.Log.Write($"web view process failed: {e.ProcessFailedKind}");
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                Dispatcher.BeginInvoke(() => core.Reload());
        };

        core.Navigate($"https://{HostName}/index.html");
    }

    private void OnState(UiState _, string json) =>
        Dispatcher.BeginInvoke(() => Post(json));

    private void Post(string json)
    {
        try { _web.CoreWebView2?.PostWebMessageAsString(json); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _host.Log.Write($"could not update the window: {ex.GetType().Name}");
        }
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Only our own page may talk to the app.
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out Uri? src) || !string.Equals(src.Host, HostName, StringComparison.OrdinalIgnoreCase)) return;

        UiCommand? cmd;
        try { cmd = JsonSerializer.Deserialize<UiCommand>(e.TryGetWebMessageAsString(), UiState.JsonOptions); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return; }
        if (cmd is null || string.IsNullOrEmpty(cmd.Name)) return;

        switch (cmd.Name)
        {
            case "ready":
                Post(_host.Controller.CurrentJson);
                _ready.TrySetResult();
                break;
            case "saveDiagnostics": _ = SaveDiagnosticsAsync(); break;
            case "showViewer": _host.Viewer.ShowOrFocus(); break;
            case "fullscreen": _host.Viewer.ToggleFullscreen(); break;
            default: _host.Controller.Send(cmd); break;
        }
    }

    private async Task SaveDiagnosticsAsync()
    {
        try
        {
            string text = await _host.Controller.BuildDiagnosticsAsync();
            var dlg = new SaveFileDialog
            {
                Title = "Save diagnostics",
                FileName = "air-mirror-diagnostics.txt",
                Filter = "Text file (*.txt)|*.txt",
                OverwritePrompt = true,
            };
            if (dlg.ShowDialog(this) == true) await File.WriteAllTextAsync(dlg.FileName, text, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Couldn't save the file there. Try another folder.", AppHost.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
