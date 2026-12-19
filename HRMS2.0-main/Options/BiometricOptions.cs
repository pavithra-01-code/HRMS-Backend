namespace Hrms.Options;

public sealed class BiometricOptions
{
    public const string SectionName = "Biometric";

    /// <summary>Company PublicId used for anonymous vendor ingest.</summary>
    public Guid? VendorCompanyId { get; set; }

    public string DefaultTimeZoneId { get; set; } = "India Standard Time";

    public int DuplicateWindowSeconds { get; set; } = 30;
}
