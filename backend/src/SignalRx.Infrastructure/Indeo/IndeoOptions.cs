namespace SignalRx.Infrastructure.Indeo;

/// <summary>The "Indeo" section of the configuration. The README explains how to set it up.</summary>
public class IndeoOptions
{
    /// <summary>A key for the Claude API. Without one, the assistant does not answer.</summary>
    public string? ApiKey { get; init; }

    public string Model { get; init; } = "claude-opus-5-5";

    /// <summary>How many questions each client can ask in 24 hours, to limit the cost.</summary>
    public int RequestsPerDay { get; init; } = 100;

    /// <summary>Another address for the Claude API. For tests.</summary>
    public string? BaseUrl { get; init; }

    public bool IsConnected => !string.IsNullOrWhiteSpace(ApiKey);
}
