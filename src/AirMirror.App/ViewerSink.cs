using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AirMirror.Core.Session;

namespace AirMirror.App;

/// <summary>
/// The window that shows the iPhone's picture, like scrcpy's. Pictures arrive on the receiver's reader thread; only
/// the newest one is kept, so a slow moment on screen never builds up a delay behind it.
/// </summary>
public sealed class ViewerSink : IFrameSink
{
    private readonly Dispatcher _ui;
    private readonly Action<string> _log;
    private readonly object _gate = new();
    private byte[]? _buf;
    private int _w, _h;
    private bool _dirty, _scheduled;
    private ViewerWindow? _win;                 // UI thread only

    public event Action? ClosedByUser;

    public ViewerSink(Dispatcher ui, Action<string> log) { _ui = ui; _log = log; }

    public void Present(ReadOnlySpan<byte> bgra, int width, int height)
    {
        lock (_gate)
        {
            int need = width * height * 4;
            if (bgra.Length < need) return;
            if (_buf is null || _buf.Length != need) _buf = new byte[need];
            bgra[..need].CopyTo(_buf);
            _w = width; _h = height; _dirty = true;
            if (_scheduled) return;
            _scheduled = true;
        }
        _ui.BeginInvoke(DispatcherPriority.Render, Flush);
    }

    private void Flush()
    {
        lock (_gate)
        {
            _scheduled = false;
            if (!_dirty || _win is null || _buf is null) return;
            _dirty = false;
            _win.Show(_buf, _w, _h);
        }
    }

    public void Open() => _ui.BeginInvoke(() =>
    {
        if (_win is null)
        {
            _win = new ViewerWindow();
            _win.UserClosed += () => { _win = null; ClosedByUser?.Invoke(); };
        }
        int w, h; lock (_gate) { w = _w; h = _h; }
        _win.Prepare(w, h);
        _win.Show();
        _win.Activate();
        Flush();
    });

    public void Close() => _ui.BeginInvoke(() =>
    {
        lock (_gate) { _dirty = false; _w = _h = 0; }
        ViewerWindow? w = _win; _win = null;
        w?.CloseQuietly();
    });

    // Hooks used only by the built-in self-test (they let it check that a picture really reached the window).
    internal bool IsOpen => _ui.Invoke(() => _win is not null);
    internal int PixelAt(int x, int y) => _ui.Invoke(() => _win?.PixelAt(x, y) ?? -1);
    internal void CloseLikeUser() => _ui.Invoke(() => _win?.Close());

    public void ShowOrFocus() => _ui.BeginInvoke(() => { if (_win is null) return; if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal; _win.Activate(); });
    public void ToggleFullscreen() => _ui.BeginInvoke(() => { _win?.ToggleFullscreen(); _win?.Activate(); });
}

internal sealed class ViewerWindow : Window
{
    private readonly Image _image = new() { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private WriteableBitmap? _bitmap;
    private bool _quiet, _full, _sized;
    private WindowStyle _prevStyle; private WindowState _prevState; private ResizeMode _prevResize;

    public event Action? UserClosed;

    public ViewerWindow()
    {
        Title = "Air Mirror";
        Background = Brushes.Black;
        Content = _image;
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MinWidth = 220; MinHeight = 160;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) { ToggleFullscreen(); e.Handled = true; }
            else if (e.Key == Key.Escape && _full) { ToggleFullscreen(); e.Handled = true; }
        };
        MouseDoubleClick += (_, _) => ToggleFullscreen();
        Closed += (_, _) => { if (!_quiet) UserClosed?.Invoke(); };
        ContentRendered += (_, _) =>
        {
            if (SizeToContent != SizeToContent.Manual) { SizeToContent = SizeToContent.Manual; _image.Width = double.NaN; _image.Height = double.NaN; }
        };
    }

    /// <summary>Sizes the window to the picture's shape the first time, within 90% of the screen's height.</summary>
    public void Prepare(int w, int h)
    {
        if (_sized || w <= 0 || h <= 0) return;
        _sized = true;
        double maxH = SystemParameters.WorkArea.Height * 0.9, maxW = SystemParameters.WorkArea.Width * 0.9;
        double scale = Math.Min(1.0, Math.Min(maxH / h, maxW / w));
        _image.Width = w * scale; _image.Height = h * scale;
        SizeToContent = SizeToContent.WidthAndHeight;
    }

    public void Show(byte[] bgra, int w, int h)
    {
        if (_bitmap is null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
        {
            _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null);
            _image.Source = _bitmap;
        }
        _bitmap.WritePixels(new Int32Rect(0, 0, w, h), bgra, w * 4, 0);
    }

    public int PixelAt(int x, int y)
    {
        if (_bitmap is null || x >= _bitmap.PixelWidth || y >= _bitmap.PixelHeight) return -1;
        var px = new byte[4];
        _bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
        return px[2] << 16 | px[1] << 8 | px[0];
    }

    public bool IsFullscreen => _full;

    public void ToggleFullscreen()
    {
        if (!_full)
        {
            _prevStyle = WindowStyle; _prevState = WindowState; _prevResize = ResizeMode;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = _prevStyle; ResizeMode = _prevResize; WindowState = _prevState;
        }
        _full = !_full;
    }

    public void CloseQuietly() { _quiet = true; Close(); }
}

/// <summary>Makes a window's title bar black on Windows 10 (20H1) and later. Purely cosmetic; ignored where unsupported.</summary>
internal static class DarkTitleBar
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void Apply(Window w)
    {
        try
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            int on = 1, black = 0x000000, white = 0xE8E8E8;
            DwmSetWindowAttribute(h, 20, ref on, sizeof(int));      // DWMWA_USE_IMMERSIVE_DARK_MODE
            DwmSetWindowAttribute(h, 35, ref black, sizeof(int));   // DWMWA_CAPTION_COLOR (Windows 11)
            DwmSetWindowAttribute(h, 36, ref white, sizeof(int));   // DWMWA_TEXT_COLOR
        }
        catch (Exception) { /* cosmetic only */ }
    }
}
