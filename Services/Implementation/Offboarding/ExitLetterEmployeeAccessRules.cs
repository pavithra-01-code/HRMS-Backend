using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Phase 5E: which letter statuses employees may list/download.
/// Ownership must still be enforced via CurrentEmployeeResolver + company/employee joins.
/// </summary>
public static class ExitLetterEmployeeAccessRules
{
    public static readonly string[] DownloadableStatuses =
    [
        ExitLetterPublicationRules.StatusPublished,
        ExitLetterPublicationRules.StatusSent
    ];

    public static bool IsDownloadableStatus(string? documentStatus) =>
        documentStatus is not null
        && DownloadableStatuses.Contains(documentStatus, StringComparer.OrdinalIgnoreCase);

    public static void EnsureDownloadableStatus(string? documentStatus)
    {
        if (!IsDownloadableStatus(documentStatus))
            throw new KeyNotFoundException("Document was not found.");
    }

    public static void EnsureLetterType(string? documentType)
    {
        if (!ExitLetterGenerationRules.IsSupportedDocumentType(documentType))
            throw new KeyNotFoundException("Document was not found.");
    }

    public static string SafeDownloadFileName(string documentType, int version)
    {
        var safeVersion = version < 1 ? 1 : version;
        var type = ExitLetterGenerationRules.NormalizeDocumentType(documentType);
        var baseName = type == ExitLetterGenerationRules.ExperienceLetter
            ? "Experience-Certificate"
            : "Relieving-Letter";
        return $"{baseName}-v{safeVersion}.html";
    }

    /// <summary>Employee letter downloads are always HTML artifacts — never trust a stored MIME for disposition.</summary>
    public static string ContentTypeOrHtml(string? contentType = null) => "text/html";

    public static void EnsureOwned(long documentEmployeeId, long sessionEmployeeId, long documentCompanyId, long sessionCompanyId)
    {
        if (documentEmployeeId != sessionEmployeeId || documentCompanyId != sessionCompanyId)
            throw new KeyNotFoundException("Document was not found.");
    }
}
