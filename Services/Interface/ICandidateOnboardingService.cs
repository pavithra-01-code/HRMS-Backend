using Hrms.Models.Common;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Interface;

public interface ICandidateOnboardingService
{
    Task<CandOnboardAccessDto> GetAccessContextAsync(CancellationToken cancellationToken);
    Task<CandOnboardLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CandOnboardPolicyDto>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<CandOnboardPolicyDto> GetPolicyAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardPolicyDto> CreatePolicyAsync(CreateCandOnboardPolicyDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<CandOnboardPolicyDto>> CreatePoliciesBatchAsync(CreateCandOnboardPolicyBatchDto dto, CancellationToken cancellationToken);
    Task<CandOnboardPolicyDto> UpdatePolicyAsync(Guid id, UpdateCandOnboardPolicyDto dto, CancellationToken cancellationToken);
    Task DeletePolicyAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CandOnboardQuizDto>> ListQuizzesAsync(CancellationToken cancellationToken);
    Task<CandOnboardQuizDto> GetQuizAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardQuizDto> CreateQuizAsync(CreateCandOnboardQuizDto dto, CancellationToken cancellationToken);
    Task<CandOnboardQuizDto> UpdateQuizAsync(Guid id, UpdateCandOnboardQuizDto dto, CancellationToken cancellationToken);
    Task DeleteQuizAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<CandOnboardTemplateDto>> ListTemplatesAsync(CancellationToken cancellationToken);
    Task<CandOnboardTemplateDto> CreateTemplateAsync(CreateCandOnboardTemplateDto dto, CancellationToken cancellationToken);
    Task<CandOnboardTemplateDto> UpdateTemplateAsync(Guid id, UpdateCandOnboardTemplateDto dto, CancellationToken cancellationToken);
    Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardVideoDto> GetVideoAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<CandOnboardInvitationListDto>> ListInvitationsAsync(CandOnboardInvitationFilterRequest request, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> GetInvitationAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> CreateInvitationAsync(CreateCandOnboardInvitationDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<EligibleAcceptedCandidateDto>> ListEligibleAcceptedOffersAsync(CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> CreateInvitationFromOfferAsync(CreateInvitationFromOfferDto dto, CancellationToken cancellationToken);
    Task<CandOnboardSendResultDto> SendInvitationAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> CancelInvitationAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken);
    Task DeleteInvitationAsync(Guid id, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> ApproveAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> RejectAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken);
    Task<CandOnboardInvitationDto> RequestCorrectionAsync(Guid id, CandOnboardRemarksDto dto, CancellationToken cancellationToken);
    Task<ConvertCandidateResultDto> ConvertToEmployeeAsync(Guid id, ConvertCandidateDto dto, CancellationToken cancellationToken);
    Task<(byte[] Bytes, string ContentType, string FileName)> GenerateHrPackAsync(Guid id, CancellationToken cancellationToken);
    Task<(byte[] Bytes, string ContentType, string FileName)> GetInvitationDocumentAsync(Guid id, Guid documentId, CancellationToken cancellationToken);
}
