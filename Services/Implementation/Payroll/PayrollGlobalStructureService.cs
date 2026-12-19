using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

public sealed class PayrollGlobalStructureService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IPayrollGlobalStructureService
{
    public async Task<PayrollLegalEntity> EnsureDefaultIndiaLegalEntityAsync(long companyId, CancellationToken cancellationToken)
    {
        var existing = await db.PayrollLegalEntities
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
            return existing;

        var company = await db.Companies.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == companyId, cancellationToken)
            ?? throw new InvalidOperationException("Company was not found.");

        var currency = string.IsNullOrWhiteSpace(company.CurrencyCode)
            ? ""
            : company.CurrencyCode.Trim().ToUpperInvariant();
        if (currency.Length > 3) currency = currency[..3];
        if (currency.Length != 3)
            throw new InvalidOperationException("Set the company currency before running payroll.");
        var country = string.IsNullOrWhiteSpace(company.CountryCode) ? "" : company.CountryCode.Trim().ToUpperInvariant();
        if (country.Length != 2)
            throw new InvalidOperationException("Set the company country before running payroll.");

        var entity = new PayrollLegalEntity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = $"{country}-DEFAULT",
            Name = company.LegalName ?? company.Name,
            CountryCode = country,
            CurrencyCode = currency,
            Locale = $"en-{country}",
            TimeZoneId = company.TimeZoneId,
            RegistrationNumber = company.RegistrationNo,
            TaxIdentifier = company.TaxNo,
            IsDefault = true,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
            IsActive = true
        };
        db.PayrollLegalEntities.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<IReadOnlyList<PayrollLegalEntityDto>> ListLegalEntitiesAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var rows = await db.PayrollLegalEntities.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Code)
            .ToListAsync(cancellationToken);
        return rows.Select(MapLegal).ToList();
    }

    public async Task<PayrollLegalEntityDto> UpsertLegalEntityAsync(SavePayrollLegalEntityDto dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var code = (dto.Code ?? "").Trim().ToUpperInvariant();
        var name = (dto.Name ?? "").Trim();
        var country = NormalizeCountry(dto.CountryCode) ?? throw new InvalidOperationException("Country code is required.");
        var currency = (dto.CurrencyCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) throw new InvalidOperationException("Legal entity code is required.");
        if (name.Length == 0) throw new InvalidOperationException("Legal entity name is required.");
        if (currency.Length != 3) throw new InvalidOperationException("Currency code must be a 3-letter ISO code.");

        PayrollLegalEntity row;
        if (dto.Id is Guid publicId)
        {
            row = await db.PayrollLegalEntities
                .FirstOrDefaultAsync(item => item.PublicId == publicId && item.CompanyId == companyId, cancellationToken)
                ?? throw new KeyNotFoundException("Legal entity was not found.");
            if (!row.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
                && await db.PayrollLegalEntities.AnyAsync(item => item.CompanyId == companyId && item.Code == code && item.Id != row.Id, cancellationToken))
                throw new InvalidOperationException($"Legal entity code {code} already exists.");
            row.Code = code;
            row.Name = name;
            row.CountryCode = country;
            row.CurrencyCode = currency;
            row.Locale = NullIfBlank(dto.Locale);
            row.TimeZoneId = NullIfBlank(dto.TimeZoneId);
            row.RegistrationNumber = NullIfBlank(dto.RegistrationNumber);
            row.TaxIdentifier = NullIfBlank(dto.TaxIdentifier);
            row.IsDefault = dto.IsDefault;
            row.EffectiveFrom = dto.EffectiveFrom;
            row.EffectiveTo = dto.EffectiveTo;
            row.IsActive = dto.IsActive;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }
        else
        {
            if (await db.PayrollLegalEntities.AnyAsync(item => item.CompanyId == companyId && item.Code == code, cancellationToken))
                throw new InvalidOperationException($"Legal entity code {code} already exists.");
            row = new PayrollLegalEntity
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = code,
                Name = name,
                CountryCode = country,
                CurrencyCode = currency,
                Locale = NullIfBlank(dto.Locale),
                TimeZoneId = NullIfBlank(dto.TimeZoneId),
                RegistrationNumber = NullIfBlank(dto.RegistrationNumber),
                TaxIdentifier = NullIfBlank(dto.TaxIdentifier),
                IsDefault = dto.IsDefault,
                EffectiveFrom = dto.EffectiveFrom == default ? DateOnly.FromDateTime(DateTime.UtcNow.Date) : dto.EffectiveFrom,
                EffectiveTo = dto.EffectiveTo,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
                IsActive = dto.IsActive
            };
            db.PayrollLegalEntities.Add(row);
        }

        if (row.IsDefault)
        {
            var others = await db.PayrollLegalEntities
                .Where(item => item.CompanyId == companyId && item.Id != row.Id && item.IsDefault)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
                other.ModifiedDate = DateTime.UtcNow;
                other.ModifiedBy = currentUser.UserId;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return MapLegal(row);
    }

    public async Task<EmployeeEmploymentAssignmentDto?> GetEmploymentAssignmentAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == employeeId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var row = await db.EmployeeEmploymentAssignments.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.EmployeeId == employee.Id && item.IsActive
                && item.EffectiveFrom <= today
                && (item.EffectiveTo == null || item.EffectiveTo >= today))
            .OrderByDescending(item => item.EffectiveFrom)
            .ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null) return null;
        return await MapAssignmentAsync(row, cancellationToken);
    }

    public async Task<EmployeeEmploymentAssignmentDto> SetEmploymentAssignmentAsync(
        SaveEmployeeEmploymentAssignmentDto dto,
        CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var employee = await db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == dto.EmployeeId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee was not found.");
        var legal = await db.PayrollLegalEntities.AsNoTracking()
            .FirstOrDefaultAsync(row => row.PublicId == dto.LegalEntityId && row.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Legal entity was not found.");
        long? branchId = null;
        if (dto.BranchId is Guid branchPublicId)
        {
            branchId = await db.Branches.AsNoTracking()
                .Where(row => row.PublicId == branchPublicId && row.CompanyId == companyId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Branch was not found.");
        }

        var workCountry = NormalizeCountry(dto.WorkCountryCode) ?? legal.CountryCode;
        var taxCountry = NormalizeCountry(dto.TaxResidenceCountryCode);
        var effectiveFrom = dto.EffectiveFrom == default ? DateOnly.FromDateTime(DateTime.UtcNow.Date) : dto.EffectiveFrom;

        var existing = await db.EmployeeEmploymentAssignments
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employee.Id && row.IsActive
                && row.EffectiveTo == null)
            .OrderByDescending(row => row.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null && existing.EffectiveFrom < effectiveFrom)
        {
            existing.EffectiveTo = effectiveFrom.AddDays(-1);
        }

        var row = new EmployeeEmploymentAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = employee.Id,
            LegalEntityId = legal.Id,
            BranchId = branchId,
            WorkCountryCode = workCountry,
            TaxResidenceCountryCode = taxCountry,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId,
            IsActive = dto.IsActive
        };
        db.EmployeeEmploymentAssignments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return await MapAssignmentAsync(row, cancellationToken);
    }

    public async Task SnapshotReportingFxAsync(PayrollRun run, bool requireRate = false, CancellationToken cancellationToken = default)
    {
        var reporting = (run.ReportingCurrencyCode ?? "").Trim().ToUpperInvariant();
        var currency = (run.CurrencyCode ?? "").Trim().ToUpperInvariant();
        if (reporting.Length == 0 || reporting.Equals(currency, StringComparison.OrdinalIgnoreCase))
        {
            run.ReportingFxRate = null;
            return;
        }

        var asOf = run.PeriodEnd;
        var rate = await db.PayrollReportingFxRates.AsNoTracking()
            .Where(row => row.CompanyId == run.CompanyId
                && row.FromCurrencyCode == currency
                && row.ToCurrencyCode == reporting
                && row.RateDate <= asOf)
            .OrderByDescending(row => row.RateDate)
            .ThenByDescending(row => row.Id)
            .Select(row => (decimal?)row.Rate)
            .FirstOrDefaultAsync(cancellationToken);

        if (rate is null && requireRate)
            throw new InvalidOperationException(
                $"No reporting FX rate from {currency} to {reporting} on or before {asOf:yyyy-MM-dd}.");

        run.ReportingFxRate = rate;
    }

    async Task<EmployeeEmploymentAssignmentDto> MapAssignmentAsync(EmployeeEmploymentAssignment row, CancellationToken cancellationToken)
    {
        var employeePublicId = await db.Employees.AsNoTracking()
            .Where(item => item.Id == row.EmployeeId)
            .Select(item => item.PublicId)
            .FirstAsync(cancellationToken);
        var legalPublicId = await db.PayrollLegalEntities.AsNoTracking()
            .Where(item => item.Id == row.LegalEntityId)
            .Select(item => item.PublicId)
            .FirstAsync(cancellationToken);
        Guid? branchPublicId = null;
        if (row.BranchId is long branchId)
        {
            branchPublicId = await db.Branches.AsNoTracking()
                .Where(item => item.Id == branchId)
                .Select(item => (Guid?)item.PublicId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new EmployeeEmploymentAssignmentDto(
            row.PublicId,
            employeePublicId,
            legalPublicId,
            branchPublicId,
            row.WorkCountryCode,
            row.TaxResidenceCountryCode,
            row.EffectiveFrom,
            row.EffectiveTo,
            row.IsActive);
    }

    static PayrollLegalEntityDto MapLegal(PayrollLegalEntity row) => new(
        row.PublicId,
        row.Code,
        row.Name,
        row.CountryCode,
        row.CurrencyCode,
        row.Locale,
        row.TimeZoneId,
        row.RegistrationNumber,
        row.TaxIdentifier,
        row.IsDefault,
        row.EffectiveFrom,
        row.EffectiveTo,
        row.IsActive);

    static string? NormalizeCountry(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        return code.Length == 2 ? code : null;
    }

    static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    long RequireCompany() =>
        currentUser.CompanyId ?? throw new InvalidOperationException("Company context is required.");
}
