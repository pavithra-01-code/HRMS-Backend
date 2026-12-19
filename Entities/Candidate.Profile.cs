#nullable enable

namespace Hrms.Entities;

public partial class Candidate
{
    public string? PreferredName { get; set; }

    public string? AddressLine1 { get; set; }

    public string? AddressLine2 { get; set; }

    public string? City { get; set; }

    public string? StateRegion { get; set; }

    public string? PostalCode { get; set; }

    public string? Country { get; set; }
}
