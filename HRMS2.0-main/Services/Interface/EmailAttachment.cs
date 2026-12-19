namespace Hrms.Services.Interface;

/// <param name="ContentId">
/// When set, the file is embedded as an inline LinkedResource (cid:…) instead of a downloadable attachment.
/// </param>
public sealed record EmailAttachment(
    string FileName,
    string ContentType,
    byte[] Content,
    string? ContentId = null);
