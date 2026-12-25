namespace AirMirror.Core.Settings;

/// <summary>
/// A small rolling text log for troubleshooting. Callers must never pass a PIN, device name, device identifier,
/// IP address or MAC address. It keeps the newest ~512 KB and one previous file.
/// </summary>
public sealed class AppLog
{
    private const long MaxBytes = 512 * 1024;
    private readonly string _path;
    private readonly object _lock = new();

    public AppLog(string folder)
    {
        string dir = Path.Combine(folder, "logs");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "air-mirror.log");
    }

    public string Path_ => _path;

    public void Write(string message)
    {
        lock (_lock)
        {
            try
            {
                if (File.Exists(_path) && new FileInfo(_path).Length > MaxBytes)
                    File.Move(_path, _path + ".1", overwrite: true);
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
            catch (IOException) { /* logging must never break the app */ }
            catch (UnauthorizedAccessException) { }
        }
    }

    public string Tail(int maxLines = 200)
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_path)) return "";
                using var fs = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs);
                var q = new Queue<string>();
                string? line;
                while ((line = sr.ReadLine()) is not null) { q.Enqueue(line); if (q.Count > maxLines) q.Dequeue(); }
                return string.Join(Environment.NewLine, q);
            }
            catch (IOException) { return ""; }
        }
    }
}
