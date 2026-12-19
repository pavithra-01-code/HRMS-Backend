using Hrms.Models.Employees;
using Microsoft.AspNetCore.Http;

namespace Hrms.Services.Interface;

public interface IMyProfileService
{
    Task<MyProfileDto> GetAsync(CancellationToken cancellationToken);
    Task<MyProfileDto> UpdateAsync(UpdateMyProfileDto dto, CancellationToken cancellationToken);
    Task<MyProfileDto> SavePhotoAsync(Stream content, string contentType, CancellationToken cancellationToken);
    Task<(Stream Stream, string ContentType)?> OpenPhotoAsync(CancellationToken cancellationToken);
    Task<ProfileLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<IdentityProfileDto> GetIdentityAsync(bool forEdit, CancellationToken cancellationToken);
    Task<IdentityProfileDto> SaveIdentityAsync(SaveIdentityDto dto, CancellationToken cancellationToken);
    Task<BankProfileDto> GetBankAsync(bool forEdit, CancellationToken cancellationToken);
    Task<BankProfileDto> SaveBankAsync(SaveBankDto dto, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExperienceDto>> ListExperienceAsync(CancellationToken cancellationToken);
    Task<ExperienceDto> SaveExperienceAsync(Guid? id, SaveExperienceDto dto, CancellationToken cancellationToken);
    Task DeleteExperienceAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<EducationDto>> ListEducationAsync(CancellationToken cancellationToken);
    Task<EducationDto> SaveEducationAsync(Guid? id, SaveEducationDto dto, CancellationToken cancellationToken);
    Task DeleteEducationAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<SkillDto>> ListSkillsAsync(CancellationToken cancellationToken);
    Task<SkillDto> SaveSkillAsync(Guid? id, SaveSkillDto dto, CancellationToken cancellationToken);
    Task DeleteSkillAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<TrainingDto>> ListTrainingAsync(CancellationToken cancellationToken);
    Task<TrainingDto> SaveTrainingAsync(Guid? id, SaveTrainingDto dto, CancellationToken cancellationToken);
    Task DeleteTrainingAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DependentDto>> ListDependentsAsync(CancellationToken cancellationToken);
    Task<DependentDto> SaveDependentAsync(Guid? id, SaveDependentDto dto, CancellationToken cancellationToken);
    Task DeleteDependentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReferenceDto>> ListReferencesAsync(CancellationToken cancellationToken);
    Task<ReferenceDto> SaveReferenceAsync(Guid? id, SaveReferenceDto dto, CancellationToken cancellationToken);
    Task DeleteReferenceAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<DocumentDto>> ListDocumentsAsync(CancellationToken cancellationToken);
    Task<DocumentDto> SaveDocumentAsync(Guid? id, SaveDocumentDto dto, CancellationToken cancellationToken);
    Task<DocumentDto> UploadDocumentAsync(Guid? id, IFormFile file, SaveDocumentDto dto, CancellationToken cancellationToken);
    Task DeleteDocumentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ContactDto>> ListContactsAsync(CancellationToken cancellationToken);
    Task<ContactDto> SaveContactAsync(Guid? id, SaveContactDto dto, CancellationToken cancellationToken);
    Task DeleteContactAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<HistoryDto>> ListHistoryAsync(CancellationToken cancellationToken);
}

public interface IFieldProtector
{
    string Protect(string value);
    string? Unprotect(string? protectedValue);
    string? Mask(string? value);
}
