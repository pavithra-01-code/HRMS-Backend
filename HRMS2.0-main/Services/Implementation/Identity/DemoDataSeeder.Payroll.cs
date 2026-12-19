using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    async Task EnsurePeoplePayrollAsync(Company abs, CancellationToken cancellationToken)
    {
        var employees = await db.Employees.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted && row.IsActive)
            .Select(row => new { row.Id, row.PublicId, row.EmployeeCode })
            .ToListAsync(cancellationToken);
        if (employees.Count == 0) return;

        var skipSalary = employees.Where(row => row.PublicId == DivyaId).Select(row => row.Id).ToHashSet();
        foreach (var employee in employees)
        {
            if (skipSalary.Contains(employee.Id)) continue;
            if (!await db.EmployeeSalaries.IgnoreQueryFilters().AnyAsync(row => row.EmployeeId == employee.Id && !row.IsDeleted, cancellationToken))
            {
                var packet = Packet(employee.Id);
                db.EmployeeSalaries.Add(new EmployeeSalary
                {
                    PublicId = Stable($"sal:{employee.PublicId}"),
                    CompanyId = abs.Id,
                    EmployeeId = employee.Id,
                    CurrencyCode = "INR",
                    EffectiveFrom = new DateOnly(2025, 4, 1),
                    SalaryStatus = "Active",
                    EncryptedGrossSalary = packet.Gross.ToString("0.00"),
                    EncryptedTotalDeduction = packet.Deduct.ToString("0.00"),
                    EncryptedNetSalary = packet.Net.ToString("0.00"),
                    EncryptedAnnualCtc = (packet.Gross * 12).ToString("0.00"),
                    CreatedDate = DateTime.UtcNow
                });
            }
            if (!await db.EmployeePayrollProfiles.IgnoreQueryFilters().AnyAsync(row => row.EmployeeId == employee.Id && !row.IsDeleted, cancellationToken))
            {
                db.EmployeePayrollProfiles.Add(new EmployeePayrollProfile
                {
                    PublicId = Stable($"prf:{employee.PublicId}"),
                    CompanyId = abs.Id,
                    EmployeeId = employee.Id,
                    CurrencyCode = "INR",
                    ReadinessStatus = "Ready",
                    CreatedDate = DateTime.UtcNow
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        var specs = new (string Code, int Year, int Month, string Status)[]
        {
            ("PAY-2026-01", 2026, 1, "Released"),
            ("PAY-2026-02", 2026, 2, "Released"),
            ("PAY-2026-03", 2026, 3, "Released"),
            ("PAY-2026-06", 2026, 6, "Approved"),
            ("PAY-2026-07", 2026, 7, "Processed"),
            ("PAY-2026-08", 2026, 8, "Processing"),
            ("PAY-2026-09", 2026, 9, "Processing"),
            ("PAY-2026-10", 2026, 10, "Draft"),
            ("PAY-2025-12", 2025, 12, "Cancelled")
        };

        foreach (var spec in specs)
        {
            var start = new DateOnly(spec.Year, spec.Month, 1);
            var end = start.AddMonths(1).AddDays(-1);
            var payDate = spec.Code == "PAY-2026-10" ? new DateOnly(2026, 10, 3) : end;
            var run = await db.PayrollRuns.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.CompanyId == abs.Id && row.RunCode == spec.Code, cancellationToken);
            if (run is null)
            {
                run = new PayrollRun
                {
                    PublicId = Stable($"payrun:{spec.Code}"),
                    CompanyId = abs.Id,
                    RunCode = spec.Code,
                    PeriodStart = start,
                    PeriodEnd = end,
                    PayDate = payDate,
                    CurrencyCode = "INR",
                    Status = spec.Status,
                    ProcessedDate = spec.Status is "Draft" or "Cancelled" ? null : start.ToDateTime(new TimeOnly(10, 0)),
                    ApprovedDate = spec.Status is "Approved" or "Released" ? end.ToDateTime(new TimeOnly(11, 0)) : null,
                    ReleasedDate = spec.Status == "Released" ? end.ToDateTime(new TimeOnly(12, 0)) : null,
                    CreatedDate = DateTime.UtcNow
                };
                db.PayrollRuns.Add(run);
                await db.SaveChangesAsync(cancellationToken);
            }

            if (spec.Status == "Cancelled" || spec.Status == "Draft") continue;

            decimal gross = 0, deduct = 0, net = 0;
            var seq = 1;
            foreach (var employee in employees)
            {
                if (skipSalary.Contains(employee.Id)) continue;
                var packet = Packet(employee.Id);
                var line = await db.PayrollLines.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(row => row.PayrollRunId == run.Id && row.EmployeeId == employee.Id, cancellationToken);
                if (line is null)
                {
                    line = new PayrollLine
                    {
                        PublicId = Stable($"payline:{spec.Code}:{employee.PublicId}"),
                        CompanyId = abs.Id,
                        PayrollRunId = run.Id,
                        EmployeeId = employee.Id,
                        PayableDays = 30,
                        GrossAmount = packet.Gross,
                        TotalDeductions = packet.Deduct,
                        NetAmount = packet.Net,
                        Status = spec.Status == "Released" ? "Released" : spec.Status,
                        CreatedDate = DateTime.UtcNow
                    };
                    db.PayrollLines.Add(line);
                    await db.SaveChangesAsync(cancellationToken);
                }
                gross += line.GrossAmount;
                deduct += line.TotalDeductions;
                net += line.NetAmount;

                if (spec.Status != "Released") continue;
                if (await db.Payslips.IgnoreQueryFilters().AnyAsync(row => row.PayrollLineId == line.Id && !row.IsDeleted, cancellationToken))
                    continue;
                db.Payslips.Add(new Payslip
                {
                    PublicId = Stable($"payslip:{spec.Code}:{employee.PublicId}"),
                    CompanyId = abs.Id,
                    PayrollLineId = line.Id,
                    PayslipNumber = $"PS-{spec.Year}-{spec.Month:00}-{seq:000}",
                    Status = "Published",
                    PublishedDate = end.ToDateTime(new TimeOnly(12, 0)),
                    CreatedDate = DateTime.UtcNow
                });
                seq++;
            }

            run.TotalGross = gross;
            run.TotalDeductions = deduct;
            run.TotalNet = net;
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.PayrollAuditLogs.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.ActionType == "PAYROLL_UNLOCK", cancellationToken))
        {
            db.PayrollAuditLogs.AddRange(
                Audit(abs.Id, "PAYROLL_UNLOCK", "Success", "Payroll unlocked for processing."),
                Audit(abs.Id, "PAYROLL_RUN_PROCESS", "Success", "PAY-2026-09"),
                Audit(abs.Id, "PAYROLL_HR_VERIFY", "Success", "PAY-2026-08"),
                Audit(abs.Id, "PAYROLL_FINANCE_APPROVE", "Success", "PAY-2026-07"),
                Audit(abs.Id, "PAYROLL_RUN_RELEASE", "Success", "PAY-2026-03"));
            await db.SaveChangesAsync(cancellationToken);
        }

        var adminId = await db.Users.IgnoreQueryFilters()
            .Where(row => row.Email == "admin@localhost" && !row.IsDeleted)
            .Select(row => (long?)row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (adminId is long userId)
        {
            var blanks = await db.PayrollAuditLogs.IgnoreQueryFilters()
                .Where(row => row.CompanyId == abs.Id && row.UserId == null)
                .ToListAsync(cancellationToken);
            foreach (var blank in blanks)
                blank.UserId = userId;
            if (!await db.PayrollAuditLogs.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.ActionType == "PAYROLL_RUN_CANCEL", cancellationToken))
            {
                db.PayrollAuditLogs.Add(new PayrollAuditLog
                {
                    CompanyId = abs.Id,
                    UserId = userId,
                    ActionType = "PAYROLL_RUN_CANCEL",
                    ActionStatus = "Success",
                    Reason = "PAY-2025-12",
                    CreatedDate = DateTime.UtcNow.AddDays(-20),
                    CreatedBy = userId
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    static (decimal Gross, decimal Deduct, decimal Net) Packet(long employeeId)
    {
        var gross = 45000m + employeeId % 20 * 1500m;
        var deduct = Math.Round(gross * 0.14m, 2);
        return (gross, deduct, gross - deduct);
    }

    async Task EnsurePayrollCompensationAsync(Company abs, CancellationToken cancellationToken)
    {
        var basic = await EnsureComponentAsync(abs.Id, "BASIC", "Basic Salary", "Earning", 1, cancellationToken);
        var hra = await EnsureComponentAsync(abs.Id, "HRA", "House Rent Allowance", "Earning", 2, cancellationToken);
        var lta = await EnsureComponentAsync(abs.Id, "LTA", "LTA", "Earning", 3, cancellationToken);
        var special = await EnsureComponentAsync(abs.Id, "SPECIAL", "Special Allowance", "Earning", 4, cancellationToken);
        var otherEarn = await EnsureComponentAsync(abs.Id, "OTHER_EARN", "Other Allowance", "Earning", 5, cancellationToken);
        var pf = await EnsureComponentAsync(abs.Id, "PF", "Provident Fund", "Deduction", 6, cancellationToken);
        var esi = await EnsureComponentAsync(abs.Id, "ESI", "Employee State Insurance", "Deduction", 7, cancellationToken);
        var pt = await EnsureComponentAsync(abs.Id, "PT", "Professional Tax", "Deduction", 8, cancellationToken);
        var vpf = await EnsureComponentAsync(abs.Id, "VPF", "VPF", "Deduction", 9, cancellationToken);
        var tds = await EnsureComponentAsync(abs.Id, "TDS", "TDS", "Deduction", 10, cancellationToken);
        var otherDed = await EnsureComponentAsync(abs.Id, "OTHER_DED", "Other Deductions", "Deduction", 11, cancellationToken);
        Tune(basic, "PercentOf", 50, "MASTER", null, true, true, true);
        Tune(hra, "PercentOf", 25, "MASTER", null, true, false, true);
        Tune(lta, "FixedAmount", null, null, 5340m, true, false, true);
        Tune(special, "Balance", null, null, null, true, false, true);
        Tune(otherEarn, "FixedAmount", null, null, 0, true, false, true);
        Tune(pf, "Statutory", 12, null, null, false, true, false);
        Tune(esi, "Statutory", 0.75m, null, null, false, false, false);
        Tune(pt, "Statutory", null, null, null, false, false, false);
        Tune(vpf, "FixedAmount", null, null, 0, false, false, false);
        Tune(tds, "Statutory", null, null, 0, false, false, false);
        Tune(otherDed, "FixedAmount", null, null, 0, false, false, false);
        await db.SaveChangesAsync(cancellationToken);
        await EnsureStatutoryAsync(abs.Id, "PF-IN", "Employee PF", "PF", 0.12m, 15000m, null, cancellationToken);
        await EnsureStatutoryAsync(abs.Id, "ESI-IN", "Employee ESI", "ESI", 0.0075m, 21000m, null, cancellationToken);
        await EnsureStatutoryAsync(abs.Id, "PT-TN", "Tamil Nadu Professional Tax", "PT", null, null, 208m, cancellationToken);
        var aetram = await EnsureStructureAsync(abs.Id, "AETRAM-STD", "Aetram Standard", 128200m, true, new DateOnly(2025, 4, 1), null, cancellationToken);
        var staff = await EnsureStructureAsync(abs.Id, "STR-STAFF", "Staff Structure", 60000m, true, new DateOnly(2025, 4, 1), null, cancellationToken);
        var lead = await EnsureStructureAsync(abs.Id, "STR-LEAD", "Lead Structure", 90000m, true, new DateOnly(2025, 4, 1), null, cancellationToken);
        var intern = await EnsureStructureAsync(abs.Id, "STR-INTERN", "Intern Structure", 30000m, false, new DateOnly(2025, 4, 1), new DateOnly(2025, 12, 31), cancellationToken);
        var aetramIds = new[] { basic.Id, hra.Id, lta.Id, special.Id, otherEarn.Id, pf.Id, esi.Id, pt.Id, vpf.Id, tds.Id, otherDed.Id };
        await LinkStructureAsync(abs.Id, aetram.Id, aetramIds, cancellationToken);
        await LinkStructureAsync(abs.Id, staff.Id, [basic.Id, hra.Id, special.Id, pf.Id, esi.Id, pt.Id], cancellationToken);
        await LinkStructureAsync(abs.Id, lead.Id, [basic.Id, hra.Id, special.Id, pf.Id, pt.Id], cancellationToken);
        await LinkStructureAsync(abs.Id, intern.Id, [basic.Id], cancellationToken);

        var salaries = await db.EmployeeSalaries.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        var employees = await db.Employees.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .Select(row => new { row.Id, row.PublicId, row.EmployeeCode })
            .ToListAsync(cancellationToken);
        var codes = employees.ToDictionary(row => row.Id, row => row.EmployeeCode);
        foreach (var salary in salaries.Where(row => row.SalaryStructureId is null))
        {
            var code = codes.GetValueOrDefault(salary.EmployeeId);
            salary.SalaryStructureId = code is "ABS-031" or "ABS-017" ? lead.Id : staff.Id;
            salary.RevisionNotes ??= "Opening salary assignment";
            if (decimal.TryParse(salary.EncryptedGrossSalary, out var gross))
                await UpsertSeedBasicAsync(abs.Id, salary.Id, basic.Id, Math.Round(gross * 0.5m, 2), cancellationToken);
        }
        var admin = employees.FirstOrDefault(row => row.PublicId == LocalAdminId);
        if (admin is not null && !await db.EmployeeSalaries.IgnoreQueryFilters().AnyAsync(row => row.PublicId == Stable($"sal-prev:{admin.PublicId}"), cancellationToken))
        {
            var previous = new EmployeeSalary
            {
                PublicId = Stable($"sal-prev:{admin.PublicId}"),
                CompanyId = abs.Id,
                EmployeeId = admin.Id,
                SalaryStructureId = staff.Id,
                CurrencyCode = "INR",
                EffectiveFrom = new DateOnly(2024, 4, 1),
                EffectiveTo = new DateOnly(2025, 3, 31),
                SalaryStatus = "Superseded",
                EncryptedGrossSalary = "72000.00",
                EncryptedTotalDeduction = "10080.00",
                EncryptedNetSalary = "61920.00",
                EncryptedAnnualCtc = "864000.00",
                RevisionNotes = "Previous year structure before appraisal",
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeSalaries.Add(previous);
            await db.SaveChangesAsync(cancellationToken);
            await UpsertSeedBasicAsync(abs.Id, previous.Id, basic.Id, 36000m, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        var priya = employees.FirstOrDefault(row => row.PublicId == PriyaId);
        var ishita = employees.FirstOrDefault(row => row.EmployeeCode == "ABS-031");
        if (admin is not null && !await db.Bonus.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.BonusType == "Annual", cancellationToken))
        {
            db.Bonus.Add(new Bonu
            {
                PublicId = Stable("bonus:annual"),
                CompanyId = abs.Id,
                EmployeeId = admin.Id,
                BonusType = "Annual",
                Amount = 25000m,
                BonusDate = new DateOnly(2026, 3, 31),
                Status = "Paid",
                Remarks = "FY 2025-26 annual bonus",
                CreatedDate = DateTime.UtcNow
            });
            if (priya is not null)
                db.Bonus.Add(new Bonu
                {
                    PublicId = Stable("bonus:performance"),
                    CompanyId = abs.Id,
                    EmployeeId = priya.Id,
                    BonusType = "Performance",
                    Amount = 15000m,
                    Status = "Pending",
                    Remarks = "Q1 performance bonus",
                    CreatedDate = DateTime.UtcNow
                });
            if (ishita is not null)
                db.Bonus.Add(new Bonu
                {
                    PublicId = Stable("bonus:festival"),
                    CompanyId = abs.Id,
                    EmployeeId = ishita.Id,
                    BonusType = "Festival",
                    Amount = 8000m,
                    Status = "Approved",
                    Remarks = "Festival bonus",
                    CreatedDate = DateTime.UtcNow
                });
        }
        if (priya is not null && !await db.Loans.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.LoanType == "Personal", cancellationToken))
        {
            db.Loans.Add(new Loan
            {
                PublicId = Stable("loan:personal"),
                CompanyId = abs.Id,
                EmployeeId = priya.Id,
                LoanType = "Personal",
                PrincipalAmount = 60000m,
                InterestRate = 8.5m,
                TenureMonths = 12,
                MonthlyInstallment = 5000m,
                OutstandingBalance = 45000m,
                StartDate = new DateOnly(2026, 1, 1),
                Status = "Active",
                CreatedDate = DateTime.UtcNow
            });
            if (admin is not null)
                db.Loans.Add(new Loan
                {
                    PublicId = Stable("loan:housing"),
                    CompanyId = abs.Id,
                    EmployeeId = admin.Id,
                    LoanType = "Housing",
                    PrincipalAmount = 240000m,
                    InterestRate = 7.25m,
                    TenureMonths = 24,
                    MonthlyInstallment = 10000m,
                    OutstandingBalance = 0m,
                    StartDate = new DateOnly(2024, 4, 1),
                    Status = "Closed",
                    CreatedDate = DateTime.UtcNow
                });
        }
        if (ishita is not null && !await db.PayrollAdjustments.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.AdjustmentType == "Recovery", cancellationToken))
        {
            db.PayrollAdjustments.Add(new PayrollAdjustment
            {
                PublicId = Stable("adj:recovery"),
                CompanyId = abs.Id,
                EmployeeId = ishita.Id,
                AdjustmentType = "Recovery",
                Amount = 2500m,
                CurrencyCode = "INR",
                Reason = "2026-10|PF|Notice recovery — recovered in October payroll",
                Status = "Pending",
                CreatedDate = DateTime.UtcNow
            });
            if (priya is not null)
                db.PayrollAdjustments.Add(new PayrollAdjustment
                {
                    PublicId = Stable("adj:arrear"),
                    CompanyId = abs.Id,
                    EmployeeId = priya.Id,
                    AdjustmentType = "Arrear",
                    Amount = 4200m,
                    CurrencyCode = "INR",
                    Reason = "2026-03|HRA|HRA arrear for February",
                    Status = "Approved",
                    CreatedDate = DateTime.UtcNow
                });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    static void Tune(
        PayrollComponent row,
        string formula,
        decimal? percentage,
        string? percentageOf,
        decimal? amount,
        bool proratable,
        bool pfEligible,
        bool taxable)
    {
        row.FormulaType = formula;
        row.Percentage = percentage;
        row.PercentageOf = percentageOf;
        row.DefaultAmount = amount;
        row.IsProratable = proratable;
        row.IsPfEligible = pfEligible;
        row.IsEsiEligible = taxable;
        row.IsTaxable = taxable;
        row.IsActive = true;
    }

    async Task EnsureStatutoryAsync(
        long companyId,
        string code,
        string name,
        string type,
        decimal? rate,
        decimal? maxSalary,
        decimal? fixedAmount,
        CancellationToken cancellationToken)
    {
        if (await db.PayrollStatutoryRules.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == companyId && row.RuleCode == code && !row.IsDeleted, cancellationToken))
            return;
        var isPt = type.Equals("PT", StringComparison.OrdinalIgnoreCase);
        db.PayrollStatutoryRules.Add(new PayrollStatutoryRule
        {
            PublicId = Stable($"stat:{code}"),
            CompanyId = companyId,
            RuleCode = code,
            Name = name,
            RuleType = type,
            State = isPt ? "TN" : null,
            EmployeeRate = rate,
            MaxSalary = maxSalary,
            FixedAmount = fixedAmount,
            BandsCsv = isPt ? Hrms.Services.Implementation.Payroll.PtPolicy.CompanyBandsCsv : null,
            ConditionsJson = isPt ? Hrms.Services.Implementation.Payroll.PtPolicy.DefaultHalfYearlyConditionsJson() : null,
            WageBaseType = isPt ? "PtEligible" : null,
            ConfigStatus = "Approved",
            EffectiveFrom = new DateOnly(2025, 4, 1),
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<PayrollComponent> EnsureComponentAsync(long companyId, string code, string name, string type, int order, CancellationToken cancellationToken)
    {
        var row = await db.PayrollComponents.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.Code == code && !item.IsDeleted, cancellationToken);
        if (row is not null) return row;
        row = new PayrollComponent
        {
            PublicId = Stable($"comp:{code}"),
            CompanyId = companyId,
            Code = code,
            Name = name,
            ComponentType = type,
            FormulaType = "FixedAmount",
            EffectiveFrom = new DateOnly(2025, 4, 1),
            DisplayOrder = order,
            IsTaxable = type == "Earning",
            IsProratable = true,
            IsActive = true,
            CreatedDate = DateTime.UtcNow
        };
        db.PayrollComponents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task<SalaryStructure> EnsureStructureAsync(long companyId, string code, string name, decimal gross, bool active, DateOnly from, DateOnly? to, CancellationToken cancellationToken)
    {
        var row = await db.SalaryStructures.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.Code == code && !item.IsDeleted, cancellationToken);
        if (row is not null) return row;
        row = new SalaryStructure
        {
            PublicId = Stable($"struct:{code}"),
            CompanyId = companyId,
            Code = code,
            Name = name,
            CurrencyCode = "INR",
            ScopeType = "Company",
            GrossSalary = gross,
            EffectiveFrom = from,
            EffectiveTo = to,
            IsActive = active,
            CreatedDate = DateTime.UtcNow
        };
        db.SalaryStructures.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }

    async Task LinkStructureAsync(long companyId, long structureId, IReadOnlyList<long> componentIds, CancellationToken cancellationToken)
    {
        var order = 1;
        foreach (var componentId in componentIds)
        {
            if (await db.SalaryStructureComponents.IgnoreQueryFilters().AnyAsync(row => row.SalaryStructureId == structureId && row.PayrollComponentId == componentId && !row.IsDeleted, cancellationToken))
            {
                order++;
                continue;
            }
            db.SalaryStructureComponents.Add(new SalaryStructureComponent
            {
                PublicId = Stable($"link:{structureId}:{componentId}"),
                CompanyId = companyId,
                SalaryStructureId = structureId,
                PayrollComponentId = componentId,
                DisplayOrder = order++,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task UpsertSeedBasicAsync(long companyId, long salaryId, long componentId, decimal amount, CancellationToken cancellationToken)
    {
        if (await db.EmployeeSalaryComponents.IgnoreQueryFilters().AnyAsync(row => row.EmployeeSalaryId == salaryId && row.PayrollComponentId == componentId && !row.IsDeleted, cancellationToken))
            return;
        db.EmployeeSalaryComponents.Add(new EmployeeSalaryComponent
        {
            PublicId = Stable($"basic:{salaryId}"),
            CompanyId = companyId,
            EmployeeSalaryId = salaryId,
            PayrollComponentId = componentId,
            EncryptedAmount = amount.ToString("0.00"),
            CreatedDate = DateTime.UtcNow
        });
    }

    static PayrollAuditLog Audit(long companyId, string action, string status, string reason) => new()
    {
        CompanyId = companyId,
        ActionType = action,
        ActionStatus = status,
        Reason = reason,
        CreatedDate = DateTime.UtcNow.AddHours(-Math.Abs(action.GetHashCode() % 48))
    };
}
