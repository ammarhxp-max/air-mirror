using System.Text.Json;
using System.Text.Json.Serialization;

namespace AirMirror.Core.Session;

/// <summary>Everything the window needs to draw. It is rebuilt from real state each time; the window never invents any.</summary>
public sealed class UiState
{
    public string Screen { get; set; } = "landing";
    public string AppName { get; set; } = "Air Mirror";
    public string Version { get; set; } = "";
    public bool Onboarded { get; set; }
    public NetworkView Network { get; set; } = new();
    public bool NetworkSkipped { get; set; }
    /// <summary>"allowed", "none" or "blocked".</summary>
    public string Firewall { get; set; } = "none";
    public List<CheckView> Checks { get; set; } = new();
    public bool ChecksOk { get; set; }
    /// <summary>The PIN the iPhone must be given. Only set while the PIN screen is showing.</summary>
    public string? Pin { get; set; }
    public double Fps { get; set; }
    /// <summary>A short line under the main message, e.g. why we are back to waiting.</summary>
    public string? Note { get; set; }
    /// <summary>Set while a Windows approval or other action is in progress, so buttons can show it.</summary>
    public string? Busy { get; set; }
    public string? Error { get; set; }
    public List<string> BusyPorts { get; set; } = new();
    public List<string> Missing { get; set; } = new();
    public List<ChangeView> Changes { get; set; } = new();

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

public sealed class NetworkView
{
    public bool Found { get; set; }
    public string? Name { get; set; }
    /// <summary>"public", "private", "domain" or "unknown".</summary>
    public string Category { get; set; } = "unknown";
}

public sealed class CheckView
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public bool Ok { get; set; }
    public string Detail { get; set; } = "";
}

public sealed class ChangeView
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Button { get; set; } = "";
}

/// <summary>What the window can ask for. Nothing else reaches the controller.</summary>
public sealed class UiCommand
{
    public string Name { get; set; } = "";
    public string? Arg { get; set; }
}
