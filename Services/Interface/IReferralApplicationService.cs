using Hrms.Models.Recruitment;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Interface;

public interface IResumeTextExtractor
{
    bool IsAvailable { get; }

    Task<string?> ExtractAsync(Stream content, string fileName, CancellationToken cancellationToken);
}

public interface IReferralApplicationService
{
    Task<(string LinkStatus, bool EmailAccepted, string InvitationUrl)> IssueAsync(long referralId, CancellationToken cancellationToken);
    Task<(string LinkStatus, bool EmailAccepted, string InvitationUrl)> ResendAsync(long companyId, long referralId, CancellationToken cancellationToken);
    Task<ReferralApplicationStart> StartAsync(string token, CancellationToken cancellationToken);
    Task<ReferralAuthResult> CreateAccountAsync(string token, ReferralAccountRequest request, CancellationToken cancellationToken);
    Task<ReferralAuthResult> SignInAsync(string token, ReferralSignInRequest request, CancellationToken cancellationToken);
    Task<ReferralWorkspace> WorkspaceAsync(string token, string? sessionToken, CancellationToken cancellationToken);
    Task<ReferralWorkspace> SaveAsync(string token, string? sessionToken, ReferralDraftSave save, CancellationToken cancellationToken);
    Task<ReferralWorkspace> SaveResumeAsync(string token, string? sessionToken, IFormFile file, CancellationToken cancellationToken);
    Task<ReferralWorkspace> RetryResumeExtractionAsync(string token, string? sessionToken, CancellationToken cancellationToken);
    Task<ReferralWorkspace> RemoveResumeAsync(string token, string? sessionToken, CancellationToken cancellationToken);
    Task<ReferralSubmitResult> SubmitAsync(string token, string? sessionToken, string? ip, ReferralApplicationForm? form, CancellationToken cancellationToken);
}
