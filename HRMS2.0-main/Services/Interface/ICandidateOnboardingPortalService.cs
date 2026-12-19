using Hrms.Models.Onboarding;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Interface;

public interface ICandidateOnboardingPortalService
{
    Task<CandOnboardTokenValidationDto> ValidateTokenAsync(string token, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> OpenAsync(string token, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> GetStateAsync(string token, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> SaveProfileAsync(string token, SaveCandOnboardProfileDto dto, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> SaveDocumentAsync(string token, string documentType, IFormFile file, CancellationToken cancellationToken);
    Task<(byte[] Bytes, string ContentType, string FileName)> GetDocumentFileAsync(string token, string documentType, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> AcknowledgePolicyAsync(string token, AcknowledgeCandOnboardPolicyDto dto, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<CandOnboardPortalQuizDto> GetQuizAsync(string token, CancellationToken cancellationToken);
    Task<CandOnboardQuizAttemptResultDto> SubmitQuizAsync(string token, SubmitCandOnboardQuizAttemptDto dto, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> SaveVideoProgressAsync(string token, SaveCandOnboardVideoProgressDto dto, CancellationToken cancellationToken);
    Task<CandOnboardPortalSessionDto> SubmitAsync(string token, CandOnboardFinalSubmitDto dto, string? ip, string? userAgent, CancellationToken cancellationToken);
}
