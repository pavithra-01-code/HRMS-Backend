namespace Hrms.Options;

/// <summary>
/// Native Windows-agent ingest on HRMS. Bridge (EmsMaster) remains available until cutover.
/// IngestMode: Bridge = tickets/agent still via EMS Master; Native = HRMS /api/v1/agent; Dual = mint on both.
/// </summary>
public sealed class EmsAgentOptions
{
    public const string SectionName = "EmsAgent";

    /// <summary>Bridge | Native | Dual</summary>
    public string IngestMode { get; set; } = "Dual";

    public bool AllowLegacyEnrollmentToken { get; set; }

    public string? LegacyEnrollmentToken { get; set; }

    public bool RequireDeviceHmac { get; set; }

    public string? DeviceHmacSecret { get; set; }

    public bool IsNativeEnabled =>
        string.Equals(IngestMode, "Native", StringComparison.OrdinalIgnoreCase)
        || string.Equals(IngestMode, "Dual", StringComparison.OrdinalIgnoreCase);

    public bool IsBridgeTicketEnabled =>
        string.Equals(IngestMode, "Bridge", StringComparison.OrdinalIgnoreCase)
        || string.Equals(IngestMode, "Dual", StringComparison.OrdinalIgnoreCase);
}
