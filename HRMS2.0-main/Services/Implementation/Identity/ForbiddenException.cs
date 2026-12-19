namespace Hrms.Services.Implementation.Identity;

/// <summary>The caller is authenticated but the specific permission is missing. Mapped to HTTP 403.</summary>
public sealed class ForbiddenException(string message) : Exception(message);
