namespace Hrms.Options;

public sealed class EmsMasterOptions
{
    public const string SectionName = "EmsMaster";

    public bool Enabled { get; set; }

    public string BaseUrl { get; set; } = "";

    public string AdminApiKey { get; set; } = "";

    public string? AdminUsername { get; set; }

    public string? AdminPassword { get; set; }

    public string? AgentInstallerPath { get; set; }

    public string? AgentVersion { get; set; }

    public int TimeoutSeconds { get; set; } = 30;
}