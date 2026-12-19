namespace Hrms.Constant.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class DevBootstrapOptions
{
    public const string SectionName = "DevBootstrap";

    public bool Enabled { get; set; }
    public string CompanyCode { get; set; } = "DEV";
    public string CompanyName { get; set; } = "Development";
    public string AdminEmail { get; set; } = "admin@localhost";
    public string AdminPassword { get; set; } = "";
}
