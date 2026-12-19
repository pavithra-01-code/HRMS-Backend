namespace Hrms.Constant.Options;

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string PublicUrl { get; set; } = "http://localhost:5174";
    public string ApiBaseUrl { get; set; } = "http://localhost:5112";
}

public sealed class CorsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];
}
