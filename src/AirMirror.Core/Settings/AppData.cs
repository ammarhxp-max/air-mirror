using System.Text.Json;
using System.Text.Json.Serialization;
using AirMirror.Platform;

namespace AirMirror.Core.Settings;

/// <summary>One change Air Mirror made to this PC, kept so it can be undone. Holds nothing about the iPhone.</summary>
public sealed class ChangeRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>"network-category" or "firewall-rule".</summary>
    public string Kind { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.Now;
    // network-category
    public Guid NetworkId { get; set; }
    /// <summary>The network's own name, kept only so the undo list can say which network it was. Removed on undo.</summary>
    public string? NetworkName { get; set; }
    public NetworkCategory From { get; set; }
    public NetworkCategory To { get; set; }
}

public sealed class AppSettings
{
    /// <summary>True once the person has finished setup. Start is shown instead of Get Started. Every Start re-checks anyway.</summary>
    public bool Onboarded { get; set; }
    public List<ChangeRecord> Changes { get; set; } = new();
}

/// <summary>
/// The small file Air Mirror keeps under the user's own local app-data folder. It stores no keys, no device names,
/// no PINs and no network addresses.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private readonly string _path;
    private readonly object _lock = new();

    public SettingsStore(string folder)
    {
        Directory.CreateDirectory(folder);
        _path = Path.Combine(folder, "settings.json");
    }

    public AppSettings Load()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(_path)) return new AppSettings();
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), Json) ?? new AppSettings();
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                return new AppSettings();      // a damaged file means "set up again", never a crash
            }
        }
    }

    public void Save(AppSettings s)
    {
        lock (_lock)
        {
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(s, Json));
            File.Move(tmp, _path, overwrite: true);
        }
    }

    public void Update(Action<AppSettings> change)
    {
        lock (_lock)
        {
            AppSettings s = Load();
            change(s);
            Save(s);
        }
    }

    public static string DefaultFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Air Mirror");
}
