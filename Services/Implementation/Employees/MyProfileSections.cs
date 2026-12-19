using Hrms.Entities;
using Hrms.Models.Employees;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed partial class MyProfileService
{
    public async Task<IReadOnlyList<ExperienceDto>> ListExperienceAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeExperiences.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.StartDate)
            .Take(50)
            .Select(x => new ExperienceDto(
                x.PublicId, x.CompanyName, x.JobTitle, x.StartDate, x.EndDate, x.IsCurrent, x.LastCtc,
                x.ReasonForLeaving, x.DocumentFile != null ? x.DocumentFile.ObjectKey : null, x.Responsibilities))
            .ToListAsync(cancellationToken);
    }

    public async Task<ExperienceDto> SaveExperienceAsync(Guid? id, SaveExperienceDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var company = ProfileRules.RequiredName(dto.CompanyName, "Company name", 200, 1);
        var title = ProfileRules.RequiredName(dto.JobTitle, "Job title", 200, 1);
        var end = dto.IsCurrent ? null : dto.EndDate;
        ProfileRules.DateOrder(dto.StartDate, end, "To date must be after from date.");
        var row = await FindAsync(db.EmployeeExperiences, actor, id, cancellationToken) ?? New<EmployeeExperience>(actor);
        row.CompanyName = company;
        row.JobTitle = title;
        row.StartDate = dto.StartDate;
        row.EndDate = end;
        row.IsCurrent = dto.IsCurrent;
        row.LastCtc = dto.LastCtc;
        row.ReasonForLeaving = ProfileRules.Optional(dto.ReasonForLeaving, 500, "Reason for leaving");
        row.Responsibilities = ProfileRules.Optional(dto.Responsibilities, 2000, "Job description");
        row.DocumentFile = await UrlFileAsync(actor, row.DocumentFile, dto.DocumentUrl, company);
        if (row.Id == 0) db.EmployeeExperiences.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new ExperienceDto(row.PublicId, row.CompanyName, row.JobTitle, row.StartDate, row.EndDate, row.IsCurrent, row.LastCtc, row.ReasonForLeaving, dto.DocumentUrl, row.Responsibilities);
    }

    public Task DeleteExperienceAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeExperiences, id, cancellationToken);

    public async Task<IReadOnlyList<EducationDto>> ListEducationAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeEducations.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.EndYear)
            .Take(50)
            .Select(x => new EducationDto(x.PublicId, x.Qualification, x.Institution, x.FieldOfStudy, x.StartYear, x.EndYear, x.GradeOrScore))
            .ToListAsync(cancellationToken);
    }

    public async Task<EducationDto> SaveEducationAsync(Guid? id, SaveEducationDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var row = await FindAsync(db.EmployeeEducations, actor, id, cancellationToken) ?? New<EmployeeEducation>(actor);
        row.Qualification = ProfileRules.RequiredName(dto.Qualification, "Degree / diploma", 200, 1);
        row.Institution = ProfileRules.RequiredName(dto.Institution, "Institute name", 200, 1);
        row.FieldOfStudy = ProfileRules.Optional(dto.FieldOfStudy, 200, "Specialization");
        row.StartYear = dto.StartYear;
        row.EndYear = dto.EndYear;
        row.GradeOrScore = ProfileRules.Optional(dto.GradeOrScore, 50, "Percentage / CGPA");
        if (row.Id == 0) db.EmployeeEducations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new EducationDto(row.PublicId, row.Qualification, row.Institution, row.FieldOfStudy, row.StartYear, row.EndYear, row.GradeOrScore);
    }

    public Task DeleteEducationAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeEducations, id, cancellationToken);

    public async Task<IReadOnlyList<SkillDto>> ListSkillsAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeSkills.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderBy(x => x.SkillName)
            .Take(50)
            .Select(x => new SkillDto(x.PublicId, x.SkillName, x.SkillCategory, x.ProficiencyLevel, x.YearsOfExperience, x.LastAssessedDate))
            .ToListAsync(cancellationToken);
    }

    public async Task<SkillDto> SaveSkillAsync(Guid? id, SaveSkillDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var level = ProfileRules.OneOf(dto.ProficiencyLevel, ["Beginner", "Intermediate", "Advanced", "Expert"], "Skill level") ?? "Beginner";
        var row = await FindAsync(db.EmployeeSkills, actor, id, cancellationToken) ?? New<EmployeeSkill>(actor);
        row.SkillName = ProfileRules.RequiredName(dto.SkillName, "Skill name", 100, 1);
        row.SkillCategory = ProfileRules.Optional(dto.SkillCategory, 60, "Skill category") ?? "General";
        row.ProficiencyLevel = level;
        row.YearsOfExperience = dto.YearsOfExperience;
        row.LastAssessedDate = dto.LastAssessedDate;
        if (row.Id == 0) db.EmployeeSkills.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new SkillDto(row.PublicId, row.SkillName, row.SkillCategory, row.ProficiencyLevel, row.YearsOfExperience, row.LastAssessedDate);
    }

    public Task DeleteSkillAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeSkills, id, cancellationToken);

    public async Task<IReadOnlyList<TrainingDto>> ListTrainingAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeCertifications.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IssueDate)
            .Take(50)
            .Select(x => new TrainingDto(
                x.PublicId, x.CertificationName, x.IssuingBody, x.CertificateNumber, x.IssueDate, x.ExpiryDate, x.Status,
                x.DocumentFile != null ? x.DocumentFile.ObjectKey : null))
            .ToListAsync(cancellationToken);
    }

    public async Task<TrainingDto> SaveTrainingAsync(Guid? id, SaveTrainingDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ProfileRules.DateOrder(dto.IssueDate, dto.ExpiryDate, "Expiry date must be after completion date.");
        var status = ProfileRules.OneOf(dto.Status, ["Active", "Expired", "Revoked"], "Status") ?? "Active";
        var row = await FindAsync(db.EmployeeCertifications, actor, id, cancellationToken) ?? New<EmployeeCertification>(actor);
        row.CertificationName = ProfileRules.RequiredName(dto.CertificationName, "Course name", 200, 1);
        row.IssuingBody = ProfileRules.RequiredName(dto.IssuingBody, "Training provider", 200, 1);
        row.CertificateNumber = ProfileRules.Optional(dto.CertificateNumber, 100, "Certificate number");
        row.IssueDate = dto.IssueDate;
        row.ExpiryDate = dto.ExpiryDate;
        row.Status = status;
        row.DocumentFile = await UrlFileAsync(actor, row.DocumentFile, dto.DocumentUrl, row.CertificationName);
        if (row.Id == 0) db.EmployeeCertifications.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new TrainingDto(row.PublicId, row.CertificationName, row.IssuingBody, row.CertificateNumber, row.IssueDate, row.ExpiryDate, row.Status, dto.DocumentUrl);
    }

    public Task DeleteTrainingAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeCertifications, id, cancellationToken);

    public async Task<IReadOnlyList<DependentDto>> ListDependentsAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeDependents.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderBy(x => x.DependentName)
            .Take(50)
            .Select(x => new DependentDto(x.PublicId, x.DependentName, x.Relationship, x.DateOfBirth, x.Gender, x.ContactPhone, x.IsNominee))
            .ToListAsync(cancellationToken);
    }

    public async Task<DependentDto> SaveDependentAsync(Guid? id, SaveDependentDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var row = await FindAsync(db.EmployeeDependents, actor, id, cancellationToken) ?? New<EmployeeDependent>(actor);
        row.DependentName = ProfileRules.RequiredName(dto.DependentName, "Dependent name", 200, 1);
        row.Relationship = ProfileRules.RequiredName(dto.Relationship, "Relationship", 50, 1);
        row.DateOfBirth = dto.DateOfBirth;
        row.Gender = ProfileRules.OneOf(dto.Gender, ["", "Male", "Female", "Other"], "Gender");
        row.ContactPhone = ProfileRules.Optional(dto.ContactPhone, 30, "Contact phone");
        row.IsNominee = dto.IsNominee;
        if (row.Id == 0) db.EmployeeDependents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new DependentDto(row.PublicId, row.DependentName, row.Relationship, row.DateOfBirth, row.Gender, row.ContactPhone, row.IsNominee);
    }

    public Task DeleteDependentAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeDependents, id, cancellationToken);

    public async Task<IReadOnlyList<ReferenceDto>> ListReferencesAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeProfileReferences.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderBy(x => x.ReferenceName)
            .Take(50)
            .Select(x => new ReferenceDto(x.PublicId, x.ReferenceType, x.ReferenceName, x.Organization, x.Designation, x.Phone, x.Email, x.YearsKnown))
            .ToListAsync(cancellationToken);
    }

    public async Task<ReferenceDto> SaveReferenceAsync(Guid? id, SaveReferenceDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ProfileRules.PhoneDigits(dto.Phone, "Reference phone number", true);
        var email = ProfileRules.OptionalEmail(dto.Email, 256, "Reference email");
        ProfileRules.Years(dto.YearsKnown);
        var row = await FindAsync(db.EmployeeProfileReferences, actor, id, cancellationToken) ?? New<EmployeeProfileReference>(actor);
        row.ReferenceType = ProfileRules.OneOf(dto.ReferenceType, ["Professional", "Personal"], "Reference type") ?? "Professional";
        row.ReferenceName = ProfileRules.RequiredName(dto.ReferenceName, "Reference name", 200, 1);
        row.Organization = ProfileRules.Optional(dto.Organization, 200, "Organization");
        row.Designation = ProfileRules.Optional(dto.Designation, 200, "Designation");
        row.Phone = new string(dto.Phone.Where(char.IsDigit).ToArray());
        row.Email = email;
        row.YearsKnown = dto.YearsKnown;
        if (row.Id == 0) db.EmployeeProfileReferences.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new ReferenceDto(row.PublicId, row.ReferenceType, row.ReferenceName, row.Organization, row.Designation, row.Phone, row.Email, row.YearsKnown);
    }

    public Task DeleteReferenceAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeProfileReferences, id, cancellationToken);

    public async Task<IReadOnlyList<DocumentDto>> ListDocumentsAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmployeeDocuments.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderBy(x => x.DocumentName)
            .Take(50)
            .Select(x => new DocumentDto(x.PublicId, x.DocumentType, x.DocumentName, x.ExpiryDate, x.FileStorage.ObjectKey, x.Notes))
            .ToListAsync(cancellationToken);
    }

    public async Task<DocumentDto> SaveDocumentAsync(Guid? id, SaveDocumentDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var type = ProfileRules.OneOf(dto.DocumentType, ["ID Proof", "Address Proof", "Education", "Experience", "Other"], "Document type")
            ?? throw new ProfileRuleException("Document type is required.");
        var name = ProfileRules.RequiredName(dto.DocumentName, "Document name", 260, 1);
        var url = ProfileRules.Optional(dto.FileUrl, 1024, "File URL");
        var row = await FindAsync(db.EmployeeDocuments.Include(x => x.FileStorage), actor, id, cancellationToken);
        if (row is null)
        {
            if (url is null) throw new ProfileRuleException("Choose a document file or enter a file URL.");
            row = New<EmployeeDocument>(actor);
            row.VerificationStatus = "Pending";
            row.FileStorage = NewUrlFile(actor.Employee.CompanyId, url, name);
            db.EmployeeDocuments.Add(row);
        }
        else if (url is not null && row.FileStorage.ObjectKey != url)
        {
            row.FileStorage = NewUrlFile(actor.Employee.CompanyId, url, name);
        }
        row.DocumentType = type;
        row.DocumentName = name;
        row.ExpiryDate = dto.ExpiryDate;
        row.Notes = ProfileRules.Optional(dto.Notes, 1000, "Notes");
        await db.SaveChangesAsync(cancellationToken);
        return new DocumentDto(row.PublicId, row.DocumentType, row.DocumentName, row.ExpiryDate, url ?? row.FileStorage.ObjectKey, row.Notes);
    }

    public async Task<DocumentDto> UploadDocumentAsync(Guid? id, IFormFile file, SaveDocumentDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var type = ProfileRules.OneOf(dto.DocumentType, ["ID Proof", "Address Proof", "Education", "Experience", "Other"], "Document type")
            ?? throw new ProfileRuleException("Document type is required.");
        var name = ProfileRules.RequiredName(dto.DocumentName, "Document name", 260, 1);
        var stored = await StoreLocalDocumentAsync(actor.Employee.CompanyId, file, name, cancellationToken);
        var row = await FindAsync(db.EmployeeDocuments.Include(x => x.FileStorage), actor, id, cancellationToken);
        if (row is null)
        {
            row = New<EmployeeDocument>(actor);
            row.VerificationStatus = "Pending";
            db.EmployeeDocuments.Add(row);
        }
        row.FileStorage = stored;
        row.DocumentType = type;
        row.DocumentName = name;
        row.ExpiryDate = dto.ExpiryDate;
        row.Notes = ProfileRules.Optional(dto.Notes, 1000, "Notes");
        await db.SaveChangesAsync(cancellationToken);
        return new DocumentDto(row.PublicId, row.DocumentType, row.DocumentName, row.ExpiryDate, stored.ObjectKey, row.Notes);
    }

    public Task DeleteDocumentAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmployeeDocuments, id, cancellationToken);

    public async Task<IReadOnlyList<ContactDto>> ListContactsAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        return await db.EmergencyContacts.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.ContactName)
            .Take(50)
            .Select(x => new ContactDto(x.PublicId, x.ContactName, x.Relationship, x.Phone, x.AlternatePhone, x.Email, x.Address, x.IsPrimary))
            .ToListAsync(cancellationToken);
    }

    public async Task<ContactDto> SaveContactAsync(Guid? id, SaveContactDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ProfileRules.PhoneDigits(dto.Phone, "Phone", true);
        var row = await FindAsync(db.EmergencyContacts, actor, id, cancellationToken) ?? New<EmergencyContact>(actor);
        row.ContactName = ProfileRules.RequiredName(dto.ContactName, "Contact name", 200, 1);
        row.Relationship = ProfileRules.RequiredName(dto.Relationship, "Relationship", 50, 1);
        row.Phone = new string(dto.Phone.Where(char.IsDigit).ToArray());
        row.AlternatePhone = ProfileRules.Optional(dto.AlternatePhone, 30, "Alternate phone");
        row.Email = ProfileRules.OptionalEmail(dto.Email, 256, "Email");
        row.Address = ProfileRules.Optional(dto.Address, 500, "Address");
        row.IsPrimary = dto.IsPrimary;
        if (row.Id == 0) db.EmergencyContacts.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new ContactDto(row.PublicId, row.ContactName, row.Relationship, row.Phone, row.AlternatePhone, row.Email, row.Address, row.IsPrimary);
    }

    public Task DeleteContactAsync(Guid id, CancellationToken cancellationToken) =>
        DeleteAsync(db.EmergencyContacts, id, cancellationToken);

    async Task<T?> FindAsync<T>(IQueryable<T> source, ProfileActor actor, Guid? id, CancellationToken cancellationToken)
        where T : class
    {
        if (id is null || id == Guid.Empty) return null;
        var row = await source.FirstOrDefaultAsync(
            x => EF.Property<Guid>(x, "PublicId") == id
                && EF.Property<long>(x, "EmployeeId") == actor.Employee.Id
                && !EF.Property<bool>(x, "IsDeleted"),
            cancellationToken);
        return row ?? throw new KeyNotFoundException("Record not found.");
    }

    async Task DeleteAsync<T>(DbSet<T> set, Guid id, CancellationToken cancellationToken)
        where T : class
    {
        var actor = await RequireActorAsync(cancellationToken);
        var row = await FindAsync(set, actor, id, cancellationToken) ?? throw new KeyNotFoundException("Record not found.");
        set.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    static T New<T>(ProfileActor actor) where T : class, new()
    {
        var row = new T();
        typeof(T).GetProperty("PublicId")?.SetValue(row, Guid.NewGuid());
        typeof(T).GetProperty("CompanyId")?.SetValue(row, actor.Employee.CompanyId);
        typeof(T).GetProperty("EmployeeId")?.SetValue(row, actor.Employee.Id);
        return row;
    }

    async Task<FileStorage?> UrlFileAsync(ProfileActor actor, FileStorage? current, string? url, string name)
    {
        var clean = ProfileRules.Optional(url, 1024, "Document URL");
        if (clean is null) return null;
        if (current is not null && current.ObjectKey == clean) return current;
        var file = NewUrlFile(actor.Employee.CompanyId, clean, name);
        file.PublicId = Guid.NewGuid();
        db.FileStorages.Add(file);
        await Task.CompletedTask;
        return file;
    }

    async Task<FileStorage> StoreLocalDocumentAsync(long companyId, IFormFile upload, string documentName, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".doc" or ".docx" or ".jpg" or ".jpeg" or ".png" or ".webp" or ".txt"))
            throw new ProfileRuleException("Document must be a PDF, Word, image, or text file.");
        var safeName = Path.GetFileName(upload.FileName);
        if (string.IsNullOrWhiteSpace(safeName)) safeName = documentName + extension;
        var relative = Path.Combine("profile-documents", $"{Guid.NewGuid():N}{extension}").Replace('\\', '/');
        var root = Path.Combine(environment.ContentRootPath, "App_Data");
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = File.Create(path))
            await upload.CopyToAsync(stream, cancellationToken);
        var stored = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = safeName.Length <= 260 ? safeName : safeName[..260],
            ContentType = string.IsNullOrWhiteSpace(upload.ContentType) ? "application/octet-stream" : upload.ContentType,
            FileSizeBytes = upload.Length
        };
        db.FileStorages.Add(stored);
        return stored;
    }
}
