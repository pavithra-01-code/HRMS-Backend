using Hrms.Controllers.Base;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Employees;

[Authorize]
[Route("api/v{version:apiVersion}/me/profile")]
public sealed class MyProfileController(IMyProfileService profiles) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        OkData(await profiles.GetAsync(cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateMyProfileDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.UpdateAsync(dto, cancellationToken), "Profile saved.");

    [HttpPost("photo")]
    [RequestSizeLimit(2_500_000)]
    public async Task<IActionResult> UploadPhoto(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return Fail("Choose a photo to upload.");
        if (file.Length > 2_000_000) return Fail("Photo must be 2 MB or smaller.");
        await using var stream = file.OpenReadStream();
        return OkData(await profiles.SavePhotoAsync(stream, file.ContentType, cancellationToken), "Photo saved.");
    }

    [HttpGet("photo")]
    public async Task<IActionResult> Photo(CancellationToken cancellationToken)
    {
        var opened = await profiles.OpenPhotoAsync(cancellationToken);
        return opened is null ? NotFound() : File(opened.Value.Stream, opened.Value.ContentType);
    }

    [HttpGet("lookups")]
    public async Task<IActionResult> Lookups(CancellationToken cancellationToken) =>
        OkData(await profiles.GetLookupsAsync(cancellationToken));

    [HttpGet("identity")]
    public async Task<IActionResult> Identity([FromQuery] bool forEdit = false, CancellationToken cancellationToken = default) =>
        OkData(await profiles.GetIdentityAsync(forEdit, cancellationToken));

    [HttpPut("identity")]
    public async Task<IActionResult> SaveIdentity([FromBody] SaveIdentityDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveIdentityAsync(dto, cancellationToken), "Identity details saved securely.");

    [HttpGet("bank")]
    public async Task<IActionResult> Bank([FromQuery] bool forEdit = false, CancellationToken cancellationToken = default) =>
        OkData(await profiles.GetBankAsync(forEdit, cancellationToken));

    [HttpPut("bank")]
    public async Task<IActionResult> SaveBank([FromBody] SaveBankDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveBankAsync(dto, cancellationToken), "Bank details saved securely.");

    [HttpGet("experience")]
    public async Task<IActionResult> Experience(CancellationToken cancellationToken) =>
        OkData(await profiles.ListExperienceAsync(cancellationToken));

    [HttpPost("experience")]
    public async Task<IActionResult> CreateExperience([FromBody] SaveExperienceDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveExperienceAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("experience/{id:guid}")]
    public async Task<IActionResult> UpdateExperience(Guid id, [FromBody] SaveExperienceDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveExperienceAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("experience/{id:guid}")]
    public async Task<IActionResult> DeleteExperience(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteExperienceAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("education")]
    public async Task<IActionResult> Education(CancellationToken cancellationToken) =>
        OkData(await profiles.ListEducationAsync(cancellationToken));

    [HttpPost("education")]
    public async Task<IActionResult> CreateEducation([FromBody] SaveEducationDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveEducationAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("education/{id:guid}")]
    public async Task<IActionResult> UpdateEducation(Guid id, [FromBody] SaveEducationDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveEducationAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("education/{id:guid}")]
    public async Task<IActionResult> DeleteEducation(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteEducationAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("skills")]
    public async Task<IActionResult> Skills(CancellationToken cancellationToken) =>
        OkData(await profiles.ListSkillsAsync(cancellationToken));

    [HttpPost("skills")]
    public async Task<IActionResult> CreateSkill([FromBody] SaveSkillDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveSkillAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("skills/{id:guid}")]
    public async Task<IActionResult> UpdateSkill(Guid id, [FromBody] SaveSkillDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveSkillAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("skills/{id:guid}")]
    public async Task<IActionResult> DeleteSkill(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteSkillAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("training")]
    public async Task<IActionResult> Training(CancellationToken cancellationToken) =>
        OkData(await profiles.ListTrainingAsync(cancellationToken));

    [HttpPost("training")]
    public async Task<IActionResult> CreateTraining([FromBody] SaveTrainingDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveTrainingAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("training/{id:guid}")]
    public async Task<IActionResult> UpdateTraining(Guid id, [FromBody] SaveTrainingDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveTrainingAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("training/{id:guid}")]
    public async Task<IActionResult> DeleteTraining(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteTrainingAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("dependents")]
    public async Task<IActionResult> Dependents(CancellationToken cancellationToken) =>
        OkData(await profiles.ListDependentsAsync(cancellationToken));

    [HttpPost("dependents")]
    public async Task<IActionResult> CreateDependent([FromBody] SaveDependentDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveDependentAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("dependents/{id:guid}")]
    public async Task<IActionResult> UpdateDependent(Guid id, [FromBody] SaveDependentDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveDependentAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("dependents/{id:guid}")]
    public async Task<IActionResult> DeleteDependent(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteDependentAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("references")]
    public async Task<IActionResult> References(CancellationToken cancellationToken) =>
        OkData(await profiles.ListReferencesAsync(cancellationToken));

    [HttpPost("references")]
    public async Task<IActionResult> CreateReference([FromBody] SaveReferenceDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveReferenceAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("references/{id:guid}")]
    public async Task<IActionResult> UpdateReference(Guid id, [FromBody] SaveReferenceDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveReferenceAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("references/{id:guid}")]
    public async Task<IActionResult> DeleteReference(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteReferenceAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("documents")]
    public async Task<IActionResult> Documents(CancellationToken cancellationToken) =>
        OkData(await profiles.ListDocumentsAsync(cancellationToken));

    [HttpPost("documents")]
    public async Task<IActionResult> CreateDocument([FromBody] SaveDocumentDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveDocumentAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPost("documents/upload")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> UploadDocument(
        IFormFile? file,
        [FromForm] Guid? id,
        [FromForm] string documentType,
        [FromForm] string documentName,
        [FromForm] string? expiryDate,
        [FromForm] string? notes,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return Fail("Choose a document file to upload.");
        if (file.Length > 5_000_000) return Fail("Document must be 5 MB or smaller.");
        DateOnly? expiry = DateOnly.TryParse(expiryDate, out var parsed) ? parsed : null;
        var dto = new SaveDocumentDto(documentType, documentName, null, expiry, notes);
        return OkData(await profiles.UploadDocumentAsync(id, file, dto, cancellationToken), "Saved successfully.");
    }

    [HttpPut("documents/{id:guid}")]
    public async Task<IActionResult> UpdateDocument(Guid id, [FromBody] SaveDocumentDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveDocumentAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("documents/{id:guid}")]
    public async Task<IActionResult> DeleteDocument(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteDocumentAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("contacts")]
    public async Task<IActionResult> Contacts(CancellationToken cancellationToken) =>
        OkData(await profiles.ListContactsAsync(cancellationToken));

    [HttpPost("contacts")]
    public async Task<IActionResult> CreateContact([FromBody] SaveContactDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveContactAsync(null, dto, cancellationToken), "Saved successfully.");

    [HttpPut("contacts/{id:guid}")]
    public async Task<IActionResult> UpdateContact(Guid id, [FromBody] SaveContactDto dto, CancellationToken cancellationToken) =>
        OkData(await profiles.SaveContactAsync(id, dto, cancellationToken), "Saved successfully.");

    [HttpDelete("contacts/{id:guid}")]
    public async Task<IActionResult> DeleteContact(Guid id, CancellationToken cancellationToken)
    {
        await profiles.DeleteContactAsync(id, cancellationToken);
        return OkData(new { deleted = true }, "Deleted.");
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken) =>
        OkData(await profiles.ListHistoryAsync(cancellationToken));
}
