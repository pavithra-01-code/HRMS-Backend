using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Employees;

public sealed partial class MyProfileService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IFieldProtector protector,
    IWebHostEnvironment environment,
    IHttpContextAccessor http) : IMyProfileService
{
    const string UnlinkedMessage = "No employee profile is linked to your user account.";

    public async Task<MyProfileDto> GetAsync(CancellationToken cancellationToken)
    {
        var actor = await TryActorAsync(cancellationToken);
        if (actor is null) return Unlinked();
        return await BuildProfileAsync(actor, cancellationToken);
    }

    public async Task<MyProfileDto> UpdateAsync(UpdateMyProfileDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var employee = actor.Employee;
        employee.FirstName = ProfileRules.RequiredName(dto.FirstName, "First name", 100, 2);
        employee.LastName = ProfileRules.RequiredName(dto.LastName, "Last name", 100, 1);
        employee.MiddleName = ProfileRules.Optional(dto.MiddleName, 100, "Middle name");
        employee.WorkEmail = ProfileRules.OptionalEmail(dto.Email, 256, "Email");
        employee.PersonalEmail = ProfileRules.OptionalEmail(dto.PersonalEmail, 256, "Personal email");
        employee.Phone = ProfileRules.Optional(dto.Phone, 30, "Phone");
        employee.WorkPhone = ProfileRules.Optional(dto.WorkPhone, 30, "Work phone");
        employee.WorkExtension = ProfileRules.Optional(dto.WorkExtension, 10, "Extension");
        employee.DateOfBirth = dto.DateOfBirth;
        employee.Gender = ProfileRules.OneOf(dto.Gender, ["", "Male", "Female", "Other"], "Gender");
        employee.MaritalStatus = ProfileRules.OneOf(dto.MaritalStatus, ["", "Single", "Married", "Divorced", "Widowed"], "Marital status");
        employee.Nationality = ProfileRules.Optional(dto.Nationality, 60, "Nationality");
        employee.BloodGroup = ProfileRules.BloodGroup(dto.BloodGroup);
        employee.WeddingAnniversary = dto.WeddingAnniversary;
        employee.FatherOrSpouseName = ProfileRules.Optional(dto.FatherOrSpouseName, 200, "Father / spouse name");
        if (dto.PhotoUrl is null || !dto.PhotoUrl.StartsWith("local:", StringComparison.Ordinal))
            employee.PhotoUrl = ProfileRules.Optional(dto.PhotoUrl, 500, "Photo URL");

        await UpsertAddressAsync(actor, "Present", dto.PresentAddress, cancellationToken);
        var permanent = dto.SameAsPresentAddress ? dto.PresentAddress : dto.PermanentAddress;
        await UpsertAddressAsync(actor, "Permanent", permanent, cancellationToken);

        if (actor.CanEditHr)
            await ApplyHrFieldsAsync(actor, dto, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return await BuildProfileAsync(actor, cancellationToken);
    }

    public async Task<MyProfileDto> SavePhotoAsync(Stream content, string contentType, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var extension = contentType.ToLowerInvariant() switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => throw new ProfileRuleException("Photo must be a JPG, PNG, or WebP image.")
        };
        var root = Path.Combine(environment.ContentRootPath, "App_Data", "profile-photos");
        Directory.CreateDirectory(root);
        var name = $"{actor.Employee.PublicId:N}{extension}";
        var path = Path.Combine(root, name);
        await using (var file = File.Create(path))
            await content.CopyToAsync(file, cancellationToken);
        actor.Employee.PhotoUrl = "local:" + name;
        await db.SaveChangesAsync(cancellationToken);
        return await BuildProfileAsync(actor, cancellationToken);
    }

    public async Task<(Stream Stream, string ContentType)?> OpenPhotoAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var marker = actor.Employee.PhotoUrl;
        if (string.IsNullOrWhiteSpace(marker) || !marker.StartsWith("local:", StringComparison.Ordinal))
            return null;
        var name = Path.GetFileName(marker["local:".Length..]);
        var root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "profile-photos"));
        var path = Path.GetFullPath(Path.Combine(root, name));
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            return null;
        var type = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
        return (File.OpenRead(path), type);
    }

    public async Task<ProfileLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        if (!actor.CanEditHr)
            throw new ProfileRuleException("Organization fields are read-only on your profile.");
        var companyId = actor.Employee.CompanyId;
        var departments = await db.Departments.AsNoTracking()
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new LookupOptionDto(x.PublicId, x.Name))
            .ToListAsync(cancellationToken);
        var designations = await db.Designations.AsNoTracking()
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new LookupOptionDto(x.PublicId, x.Name))
            .ToListAsync(cancellationToken);
        var branches = await db.Branches.AsNoTracking()
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new LookupOptionDto(x.PublicId, x.Name))
            .ToListAsync(cancellationToken);
        var shifts = await db.Shifts.AsNoTracking()
            .Where(x => x.CompanyId == companyId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new LookupOptionDto(x.PublicId, x.Name))
            .ToListAsync(cancellationToken);
        var managers = await db.Employees.AsNoTracking()
            .Where(x => x.CompanyId == companyId && !x.IsDeleted && x.Id != actor.Employee.Id)
            .OrderBy(x => x.FirstName).ThenBy(x => x.LastName)
            .Take(200)
            .Select(x => new LookupOptionDto(x.PublicId, (x.FirstName + " " + x.LastName).Trim()))
            .ToListAsync(cancellationToken);
        return new ProfileLookupsDto(departments, designations, branches, shifts, managers);
    }

    public async Task<IdentityProfileDto> GetIdentityAsync(bool forEdit, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var rows = await db.EmployeeIdentities.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var languages = await db.EmployeeLanguages.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderBy(x => x.Language)
            .Select(x => new { x.Language, x.ProficiencyLevel })
            .ToListAsync(cancellationToken);
        string? Show(string type) => Reveal(rows.FirstOrDefault(x => x.IdentityType == type), forEdit);
        var passport = rows.FirstOrDefault(x => x.IdentityType == "Passport");
        var visa = rows.FirstOrDefault(x => x.IdentityType == "Visa");
        return new IdentityProfileDto(
            true,
            Show("Aadhaar"),
            Show("PAN"),
            Show("UAN"),
            Show("Passport"),
            passport?.IssueDate,
            passport?.ExpiryDate,
            Show("Visa"),
            visa?.ExpiryDate,
            languages.Select(x => ProfileRules.ParseLanguage(x.Language, x.ProficiencyLevel)).ToList());
    }

    public async Task<IdentityProfileDto> SaveIdentityAsync(SaveIdentityDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        ProfileRules.ValidateIdentity(dto);
        var rows = await db.EmployeeIdentities
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        await UpsertIdentityAsync(actor, rows, "Aadhaar", dto.AadhaarNumber, null, null, cancellationToken);
        await UpsertIdentityAsync(actor, rows, "PAN", dto.PanNumber, null, null, cancellationToken);
        await UpsertIdentityAsync(actor, rows, "UAN", dto.UanNumber, null, null, cancellationToken);
        await UpsertIdentityAsync(actor, rows, "Passport", dto.PassportNumber, dto.PassportIssueDate, dto.PassportExpiryDate, cancellationToken);
        await UpsertIdentityAsync(actor, rows, "Visa", dto.VisaNumber, null, dto.VisaExpiryDate, cancellationToken);
        await ReplaceLanguagesAsync(actor, dto.Languages ?? [], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetIdentityAsync(false, cancellationToken);
    }

    public async Task<BankProfileDto> GetBankAsync(bool forEdit, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var bank = await db.EmployeeBankAccounts.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IsPrimary)
            .FirstOrDefaultAsync(cancellationToken);
        var tax = await db.EmployeeIdentities.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted && x.IdentityType == "TaxId")
            .FirstOrDefaultAsync(cancellationToken);
        var account = bank is null ? null : forEdit ? protector.Unprotect(bank.AccountNumberEncrypted) : bank.AccountLast4 is { Length: > 0 } last ? "••••" + last : protector.Mask(protector.Unprotect(bank.AccountNumberEncrypted));
        return new BankProfileDto(
            true,
            bank?.AccountHolderName,
            bank?.BankName,
            bank?.BranchName,
            bank?.AccountType,
            account,
            bank?.IfscCode,
            Reveal(tax, forEdit));
    }

    public async Task<BankProfileDto> SaveBankAsync(SaveBankDto dto, CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var type = ProfileRules.OneOf(dto.AccountType, ["", "Savings", "Current", "Salary"], "Account type");
        var holder = ProfileRules.Optional(dto.AccountHolderName, 200, "Account holder name");
        var bankName = ProfileRules.Optional(dto.BankName, 200, "Bank name");
        var branch = ProfileRules.Optional(dto.Branch, 200, "Branch");
        var ifsc = ProfileRules.Optional(dto.Ifsc, 20, "IFSC");
        var account = ProfileRules.PlainOrMasked(dto.AccountNumber);
        var bank = await db.EmployeeBankAccounts
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IsPrimary)
            .FirstOrDefaultAsync(cancellationToken);
        var empty = holder is null && bankName is null && branch is null && type is null && ifsc is null && string.IsNullOrWhiteSpace(account);
        if (empty)
        {
            if (bank is not null) db.EmployeeBankAccounts.Remove(bank);
        }
        else
        {
            bank ??= new EmployeeBankAccount { CompanyId = actor.Employee.CompanyId, EmployeeId = actor.Employee.Id, IsPrimary = true };
            if (bank.Id == 0) db.EmployeeBankAccounts.Add(bank);
            bank.AccountHolderName = holder;
            bank.BankName = bankName ?? "Bank";
            bank.BranchName = branch;
            bank.AccountType = type;
            bank.IfscCode = ifsc;
            bank.IsPrimary = true;
            if (!ProfileRules.IsMasked(account))
            {
                var plain = account ?? "";
                bank.AccountNumberEncrypted = protector.Protect(plain);
                bank.AccountLast4 = plain.Length == 0 ? null : plain.Length <= 4 ? plain : plain[^4..];
            }
        }

        var taxRows = await db.EmployeeIdentities
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted && x.IdentityType == "TaxId")
            .ToListAsync(cancellationToken);
        await UpsertIdentityAsync(actor, taxRows, "TaxId", dto.TaxId, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await GetBankAsync(false, cancellationToken);
    }

    public async Task<IReadOnlyList<HistoryDto>> ListHistoryAsync(CancellationToken cancellationToken)
    {
        var actor = await RequireActorAsync(cancellationToken);
        var rows = await db.EmployeeHistories.AsNoTracking()
            .Where(x => x.EmployeeId == actor.Employee.Id)
            .OrderByDescending(x => x.EffectiveDate)
            .ThenByDescending(x => x.CreatedDate)
            .Take(50)
            .Select(x => new { x.ChangeType, x.EffectiveDate, x.Remarks, x.OldValue, x.NewValue, x.CreatedDate })
            .ToListAsync(cancellationToken);
        return rows.Select(x => new HistoryDto(
            x.ChangeType,
            x.EffectiveDate,
            string.IsNullOrWhiteSpace(x.Remarks) ? JoinChange(x.OldValue, x.NewValue) : x.Remarks,
            x.CreatedDate)).ToList();
    }

    async Task<MyProfileDto> BuildProfileAsync(ProfileActor actor, CancellationToken cancellationToken)
    {
        var employee = actor.Employee;
        var addresses = await db.EmployeeAddresses.AsNoTracking()
            .Where(x => x.EmployeeId == employee.Id && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var present = MapAddress(addresses.FirstOrDefault(x => x.AddressType == "Present"));
        var permanent = MapAddress(addresses.FirstOrDefault(x => x.AddressType == "Permanent"));
        var same = AddressEquals(present, permanent);
        var names = await LoadOrgNamesAsync(employee, cancellationToken);
        var completion = await BuildCompletionAsync(employee, present, permanent, same, names, cancellationToken);
        var fullName = FullName(employee);
        return new MyProfileDto(
            true,
            true,
            actor.CanEditHr,
            new ProfileHeaderDto(
                employee.PublicId,
                fullName,
                Initials(employee),
                DisplayPhoto(employee.PhotoUrl),
                IsLocalPhoto(employee.PhotoUrl),
                employee.EmployeeCode,
                employee.JoinDate,
                names.Designation,
                names.Department,
                employee.WorkLocation,
                employee.EmploymentStatus,
                employee.EmploymentType),
            new PersonalProfileDto(
                employee.FirstName,
                employee.MiddleName,
                employee.LastName,
                employee.WorkEmail,
                employee.PersonalEmail,
                employee.Phone,
                employee.WorkPhone,
                employee.WorkExtension,
                employee.DateOfBirth,
                employee.Gender,
                employee.MaritalStatus,
                employee.Nationality,
                employee.BloodGroup,
                employee.WeddingAnniversary,
                employee.FatherOrSpouseName,
                DisplayPhoto(employee.PhotoUrl),
                present,
                same,
                permanent),
            new ProfessionalProfileDto(
                employee.EmployeeCode,
                names.DepartmentId,
                names.Department,
                names.DesignationId,
                names.Designation,
                names.BranchId,
                names.Branch,
                names.ShiftId,
                names.Shift,
                employee.WorkLocation,
                names.ManagerId,
                names.Manager,
                names.SecondaryId,
                names.Secondary,
                employee.JoinDate,
                employee.ConfirmationDate,
                employee.ProbationEndDate,
                employee.TerminationDate,
                employee.EmploymentType,
                employee.EmploymentStatus,
                employee.IsActive),
            completion.Count == 0 ? 0 : (int)Math.Round(completion.Average(x => x.Percent)),
            completion);
    }

    async Task<IReadOnlyList<ProfileSectionCompletionDto>> BuildCompletionAsync(
        Employee employee,
        AddressDto present,
        AddressDto permanent,
        bool same,
        OrgNames names,
        CancellationToken cancellationToken)
    {
        var identityTypes = await db.EmployeeIdentities.AsNoTracking()
            .Where(x => x.EmployeeId == employee.Id && !x.IsDeleted && x.NumberEncrypted != "")
            .Select(x => x.IdentityType)
            .ToListAsync(cancellationToken);
        var bank = await db.EmployeeBankAccounts.AsNoTracking()
            .Where(x => x.EmployeeId == employee.Id && !x.IsDeleted)
            .OrderByDescending(x => x.IsPrimary)
            .Select(x => new { x.BankName, x.IfscCode, x.AccountNumberEncrypted })
            .FirstOrDefaultAsync(cancellationToken);
        var dependents = await db.EmployeeDependents.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var references = await db.EmployeeProfileReferences.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var documents = await db.EmployeeDocuments.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var education = await db.EmployeeEducations.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var experience = await db.EmployeeExperiences.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var skills = await db.EmployeeSkills.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var training = await db.EmployeeCertifications.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        var contacts = await db.EmergencyContacts.CountAsync(x => x.EmployeeId == employee.Id && !x.IsDeleted, cancellationToken);
        bool Has(string type) => identityTypes.Contains(type);

        return
        [
            Section("personal", "Personal Information", [
                ("Date of Birth", employee.DateOfBirth.HasValue),
                ("Gender", Filled(employee.Gender)),
                ("Marital Status", Filled(employee.MaritalStatus)),
                ("Nationality", Filled(employee.Nationality)),
                ("Blood Group", Filled(employee.BloodGroup)),
                ("Profile Photo", Filled(employee.PhotoUrl))
            ]),
            Section("contact", "Contact Information", [
                ("Email", Filled(employee.WorkEmail)),
                ("Personal Email", Filled(employee.PersonalEmail)),
                ("Phone", Filled(employee.Phone)),
                ("Present Address", Filled(present.Line1)),
                ("City", Filled(present.City)),
                ("Permanent Address", same ? Filled(present.Line1) : Filled(permanent.Line1)),
                ("Emergency Contact", contacts > 0)
            ]),
            Section("identity", "Identity & Documents", [
                ("Aadhaar", Has("Aadhaar")),
                ("PAN", Has("PAN")),
                ("UAN", Has("UAN")),
                ("Passport", Has("Passport"))
            ]),
            Section("dependents", "Family / Dependents", [("Dependent Record", dependents > 0)]),
            Section("references", "References", [("Reference Record", references > 0)]),
            Section("professional", "Professional", [
                ("Department", Filled(names.Department)),
                ("Designation", Filled(names.Designation)),
                ("Join Date", employee.JoinDate != default),
                ("Reporting Manager", Filled(names.Manager))
            ]),
            Section("bank", "Bank & Tax", [
                ("Bank Name", Filled(bank?.BankName)),
                ("Account Number", Filled(bank?.AccountNumberEncrypted)),
                ("IFSC", Filled(bank?.IfscCode)),
                ("Tax ID", Has("TaxId"))
            ]),
            Section("documents", "Documents", [("Uploaded Document", documents > 0)]),
            Section("education", "Education", [("Education Record", education > 0)]),
            Section("experience", "Work Experience", [("Experience Record", experience > 0)]),
            Section("skills", "Skills", [("Skill Record", skills > 0)]),
            Section("training", "Training & Certification", [("Certification Record", training > 0)])
        ];
    }

    async Task UpsertAddressAsync(ProfileActor actor, string type, AddressDto? source, CancellationToken cancellationToken)
    {
        var row = await db.EmployeeAddresses
            .FirstOrDefaultAsync(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted && x.AddressType == type, cancellationToken);
        var line1 = ProfileRules.Optional(source?.Line1, 200, "Address line 1");
        var line2 = ProfileRules.Optional(source?.Line2, 200, "Address line 2");
        var city = ProfileRules.Optional(source?.City, 100, "City");
        var state = ProfileRules.Optional(source?.State, 100, "State");
        var postal = ProfileRules.Optional(source?.PostalCode, 20, "Postal code");
        var country = ProfileRules.Optional(source?.Country, 100, "Country");
        var empty = line1 is null && line2 is null && city is null && state is null && postal is null && country is null;
        if (empty)
        {
            if (row is not null) db.EmployeeAddresses.Remove(row);
            return;
        }
        row ??= new EmployeeAddress { CompanyId = actor.Employee.CompanyId, EmployeeId = actor.Employee.Id, AddressType = type };
        if (row.Id == 0) db.EmployeeAddresses.Add(row);
        row.AddressLine1 = line1;
        row.AddressLine2 = line2;
        row.City = city;
        row.State = state;
        row.PostalCode = postal;
        row.Country = country;
    }

    async Task ApplyHrFieldsAsync(ProfileActor actor, UpdateMyProfileDto dto, CancellationToken cancellationToken)
    {
        var employee = actor.Employee;
        var companyId = employee.CompanyId;
        employee.DepartmentId = await ResolveIdAsync(db.Departments.Where(x => x.CompanyId == companyId && !x.IsDeleted), dto.DepartmentId, "Department", cancellationToken);
        employee.DesignationId = await ResolveIdAsync(db.Designations.Where(x => x.CompanyId == companyId && !x.IsDeleted), dto.DesignationId, "Designation", cancellationToken);
        employee.BranchId = await ResolveIdAsync(db.Branches.Where(x => x.CompanyId == companyId && !x.IsDeleted), dto.BranchId, "Branch", cancellationToken);
        employee.ShiftId = await ResolveIdAsync(db.Shifts.Where(x => x.CompanyId == companyId && !x.IsDeleted), dto.ShiftId, "Shift", cancellationToken);
        employee.ReportingManagerId = await ResolveIdAsync(
            db.Employees.Where(x => x.CompanyId == companyId && !x.IsDeleted && x.Id != employee.Id),
            dto.ReportingManagerId,
            "Reporting manager",
            cancellationToken);
        employee.SecondaryManagerId = await ResolveIdAsync(
            db.Employees.Where(x => x.CompanyId == companyId && !x.IsDeleted && x.Id != employee.Id),
            dto.SecondaryManagerId,
            "Secondary manager",
            cancellationToken);
        employee.WorkLocation = ProfileRules.Optional(dto.Location, 200, "Location");
        if (dto.JoinDate.HasValue) employee.JoinDate = dto.JoinDate.Value;
        employee.ConfirmationDate = dto.ConfirmationDate;
        employee.ProbationEndDate = dto.ProbationEndDate;
        employee.EmploymentType = ProfileRules.OneOf(dto.EmploymentType, ["FullTime", "PartTime", "Contract", "Intern"], "Employment type") ?? employee.EmploymentType;
        employee.EmploymentStatus = ProfileRules.OneOf(dto.EmploymentStatus, ["Active", "Probation", "Confirmed", "Resigned", "Terminated"], "Employment status") ?? employee.EmploymentStatus;
        if (dto.IsActive.HasValue) employee.IsActive = dto.IsActive.Value;
    }

    async Task UpsertIdentityAsync(
        ProfileActor actor,
        List<EmployeeIdentity> rows,
        string type,
        string? incoming,
        DateOnly? issue,
        DateOnly? expiry,
        CancellationToken cancellationToken)
    {
        var row = rows.FirstOrDefault(x => x.IdentityType == type);
        if (ProfileRules.IsMasked(incoming))
        {
            if (row is not null)
            {
                row.IssueDate = issue;
                row.ExpiryDate = expiry;
            }
            return;
        }
        var plain = ProfileRules.Optional(incoming, 40, type);
        if (plain is null)
        {
            if (row is not null) db.EmployeeIdentities.Remove(row);
            return;
        }
        row ??= new EmployeeIdentity
        {
            CompanyId = actor.Employee.CompanyId,
            EmployeeId = actor.Employee.Id,
            IdentityType = type
        };
        if (row.Id == 0)
        {
            db.EmployeeIdentities.Add(row);
            rows.Add(row);
        }
        row.NumberEncrypted = protector.Protect(plain);
        row.NumberMasked = protector.Mask(plain);
        row.IssueDate = issue;
        row.ExpiryDate = expiry;
        await Task.CompletedTask;
    }

    async Task ReplaceLanguagesAsync(ProfileActor actor, IReadOnlyList<LanguageDto> languages, CancellationToken cancellationToken)
    {
        var existing = await db.EmployeeLanguages
            .Where(x => x.EmployeeId == actor.Employee.Id && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var row in existing)
            db.EmployeeLanguages.Remove(row);
        foreach (var language in languages)
        {
            var name = ProfileRules.Optional(language.Name, 60, "Language");
            if (name is null) continue;
            ProfileRules.ValidateLanguageName(name);
            db.EmployeeLanguages.Add(new EmployeeLanguage
            {
                CompanyId = actor.Employee.CompanyId,
                EmployeeId = actor.Employee.Id,
                Language = name,
                ProficiencyLevel = ProfileRules.FormatProficiency(language)
            });
        }
    }

    string? Reveal(EmployeeIdentity? row, bool forEdit)
    {
        if (row is null) return null;
        if (!forEdit) return row.NumberMasked ?? protector.Mask(protector.Unprotect(row.NumberEncrypted));
        return protector.Unprotect(row.NumberEncrypted);
    }

    async Task<OrgNames> LoadOrgNamesAsync(Employee employee, CancellationToken cancellationToken)
    {
        var department = await NameAsync(db.Departments, employee.DepartmentId, cancellationToken);
        var designation = await NameAsync(db.Designations, employee.DesignationId, cancellationToken);
        var branch = await NameAsync(db.Branches, employee.BranchId, cancellationToken);
        var shift = await NameAsync(db.Shifts, employee.ShiftId, cancellationToken);
        var managerIds = new[] { employee.ReportingManagerId, employee.SecondaryManagerId }.Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        var managers = managerIds.Length == 0
            ? []
            : await db.Employees.AsNoTracking()
                .Where(x => managerIds.Contains(x.Id))
                .Select(x => new { x.Id, x.PublicId, Name = (x.FirstName + " " + x.LastName).Trim() })
                .ToListAsync(cancellationToken);
        var manager = managers.FirstOrDefault(x => x.Id == employee.ReportingManagerId);
        var secondary = managers.FirstOrDefault(x => x.Id == employee.SecondaryManagerId);
        return new OrgNames(department.Id, department.Name, designation.Id, designation.Name, branch.Id, branch.Name, shift.Id, shift.Name, manager?.PublicId, manager?.Name, secondary?.PublicId, secondary?.Name);
    }

    async Task<(Guid? Id, string? Name)> NameAsync<T>(IQueryable<T> source, long? id, CancellationToken cancellationToken)
        where T : class
    {
        if (id is null) return (null, null);
        var row = await source.Where(x => EF.Property<long>(x, "Id") == id).Select(x => new
        {
            Id = EF.Property<Guid>(x, "PublicId"),
            Name = EF.Property<string>(x, "Name")
        }).FirstOrDefaultAsync(cancellationToken);
        return row is null ? (null, null) : (row.Id, row.Name);
    }

    static async Task<long?> ResolveIdAsync<T>(IQueryable<T> source, Guid? publicId, string label, CancellationToken cancellationToken)
        where T : class
    {
        if (publicId is null || publicId == Guid.Empty) return null;
        var id = await source.Where(x => EF.Property<Guid>(x, "PublicId") == publicId)
            .Select(x => (long?)EF.Property<long>(x, "Id"))
            .FirstOrDefaultAsync(cancellationToken);
        return id ?? throw new ProfileRuleException($"{label} is not available.");
    }

    Guid? RequestedSubject()
    {
        var raw = http.HttpContext?.Request.Query["employeeId"].ToString();
        return Guid.TryParse(raw, out var id) && id != Guid.Empty ? id : null;
    }

    async Task<ProfileActor?> TryActorAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) return null;
        var link = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && !x.IsDeleted)
            .Select(x => x.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
        if (RequestedSubject() is Guid subjectId)
        {
            var subject = await db.Employees.FirstOrDefaultAsync(x => x.PublicId == subjectId && !x.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Employee was not found.");
            if (subject.CompanyId != currentUser.CompanyId && !currentUser.IsSystemAdmin)
                throw new ProfileRuleException("You are not allowed to open this employee profile.");
            var own = link == subject.Id;
            if (!own && !currentUser.IsSystemAdmin)
                throw new ProfileRuleException("You are not allowed to open this employee profile.");
            return new ProfileActor(subject, currentUser.IsSystemAdmin);
        }

        var employee = await employees.TryAsync(cancellationToken);
        if (employee is null) return null;
        return new ProfileActor(employee, currentUser.IsSystemAdmin);
    }

    async Task<ProfileActor> RequireActorAsync(CancellationToken cancellationToken) =>
        await TryActorAsync(cancellationToken) ?? throw new KeyNotFoundException(UnlinkedMessage);

    static MyProfileDto Unlinked() => new(false, false, false, null, null, null, 0, []);

    static AddressDto MapAddress(EmployeeAddress? row) => new(row?.AddressLine1, row?.AddressLine2, row?.City, row?.State, row?.PostalCode, row?.Country);

    static bool AddressEquals(AddressDto left, AddressDto right) =>
        string.Equals(left.Line1, right.Line1, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.Line2, right.Line2, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.City, right.City, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.State, right.State, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.PostalCode, right.PostalCode, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.Country, right.Country, StringComparison.OrdinalIgnoreCase)
        && (Filled(left.Line1) || Filled(left.City));

    static ProfileSectionCompletionDto Section(string key, string label, (string Name, bool Filled)[] fields)
    {
        var pending = fields.Where(x => !x.Filled).Select(x => x.Name).ToArray();
        var percent = fields.Length == 0 ? 0 : (int)Math.Round(100d * (fields.Length - pending.Length) / fields.Length);
        return new ProfileSectionCompletionDto(key, label, percent, pending);
    }

    static bool Filled(string? value) => !string.IsNullOrWhiteSpace(value);
    static string FullName(Employee employee) => string.Join(" ", new[] { employee.FirstName, employee.MiddleName, employee.LastName }.Where(Filled));
    static string Initials(Employee employee) => $"{First(employee.FirstName)}{First(employee.LastName)}".ToUpperInvariant();
    static string First(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[0].ToString();
    static bool IsLocalPhoto(string? photo) => photo?.StartsWith("local:", StringComparison.Ordinal) == true;
    static string? DisplayPhoto(string? photo) => IsLocalPhoto(photo) ? photo : photo;
    static string? JoinChange(string? oldValue, string? newValue)
    {
        if (string.IsNullOrWhiteSpace(oldValue) && string.IsNullOrWhiteSpace(newValue)) return null;
        return $"{oldValue} → {newValue}";
    }

    FileStorage NewUrlFile(long companyId, string url, string name) => new()
    {
        PublicId = Guid.NewGuid(),
        CompanyId = companyId,
        StorageMode = "Local",
        ObjectKey = url,
        FileName = name.Length <= 260 ? name : name[..260],
        ContentType = "text/uri-list",
        FileSizeBytes = 0
    };

    sealed record ProfileActor(Employee Employee, bool CanEditHr);
    sealed record OrgNames(
        Guid? DepartmentId,
        string? Department,
        Guid? DesignationId,
        string? Designation,
        Guid? BranchId,
        string? Branch,
        Guid? ShiftId,
        string? Shift,
        Guid? ManagerId,
        string? Manager,
        Guid? SecondaryId,
        string? Secondary);
}
