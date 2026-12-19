using Hrms.Entities;
using OffboardingRow = Hrms.Entities.Offboarding;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    async Task EnsurePeopleOffboardingAsync(CancellationToken cancellationToken)
    {
        var abs = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        if (abs is null) return;
        var admin = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == LocalAdminId && !row.IsDeleted, cancellationToken);
        if (admin is null) return;

        foreach (var type in new[] { "Resignation", "Termination", "EndOfContract", "Retirement", "MutualSeparation" })
        {
            if (await db.OffboardingNoticePolicies.IgnoreQueryFilters()
                .AnyAsync(row => row.CompanyId == abs.Id && row.SeparationType == type && !row.IsDeleted, cancellationToken))
                continue;
            db.OffboardingNoticePolicies.Add(new OffboardingNoticePolicy
            {
                PublicId = Stable($"ofb-policy:{type}"),
                CompanyId = abs.Id,
                SeparationType = type,
                NoticeDays = type is "Termination" or "EndOfContract" ? 0 : type == "Retirement" ? 90 : 30,
                RequiresManagerReview = type is "Resignation" or "MutualSeparation" or "EndOfContract",
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin.CreatedBy
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        await SeedCaseAsync("ofb.rahul", RahulId, "RES-2026-0003", "Submitted", new DateOnly(2026, 10, 20), "Better Salary", "Submitted from People Offboarding.", false, false, "NotStarted", false, false, false, cancellationToken);
        await SeedCaseAsync("ofb.farhan", FarhanId, "RES-2026-0004", "NoticePeriod", new DateOnly(2026, 10, 28), "Relocation", "Approved — serving notice.", false, false, "NotStarted", false, false, false, cancellationToken);
        await SeedCaseAsync("ofb.karthik", KarthikId, "RES-2026-0005", "ExitInProgress", new DateOnly(2026, 10, 18), "Career Change", "Exit in progress with open clearance.", true, true, "Confirmed", true, false, false, cancellationToken);
        await SeedCaseAsync("ofb.meera", MeeraId, "RES-2026-0006", "ExitInProgress", new DateOnly(2026, 10, 22), "Work-Life Balance", "Clearance exception blocking settlement.", true, true, "Confirmed", true, false, false, cancellationToken);
        await SeedCaseAsync("ofb.joseph", JosephId, "RES-2026-0007", "ExitInProgress", new DateOnly(2026, 10, 25), "Personal Reasons", "Waiting for exit interview.", true, false, "Confirmed", false, false, false, cancellationToken);
        await SeedCaseAsync("ofb.sneha", SnehaId, "RES-2026-0008", "SettlementInProgress", new DateOnly(2026, 10, 12), "Better Growth", "F&F confirmation still required.", true, false, "Confirmed", false, true, false, cancellationToken);
        await SeedCaseAsync("ofb.arun", ArunId, "RES-2026-0009", "DocumentsReady", new DateOnly(2026, 10, 8), "End of contract", "Letters pending generate/publish.", true, false, "Confirmed", false, true, true, cancellationToken);
        await SeedCaseAsync("ofb.lakshmi", LakshmiId, "RES-2026-0010", "Completed", new DateOnly(2026, 9, 30), "Relocation", "Closed this month for audit.", true, false, "Confirmed", false, true, true, cancellationToken);
        await SeedCaseAsync("ofb.ananya", AnanyaId, "RES-2026-0011", "ExitInProgress", new DateOnly(2026, 9, 20), "Higher Education", "Last working day is overdue.", true, false, "Confirmed", false, true, false, cancellationToken);

        async Task SeedCaseAsync(
            string key,
            Guid employeePublicId,
            string caseNumber,
            string status,
            DateOnly lwd,
            string reason,
            string history,
            bool handoverConfirmed,
            bool openException,
            string handoverStatus,
            bool interviewDone,
            bool settlementDone,
            bool lettersDone,
            CancellationToken token)
        {
            var publicId = Stable(key);
            if (await db.Offboardings.IgnoreQueryFilters().AnyAsync(row => row.PublicId == publicId, token))
                return;
            var employee = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == employeePublicId && !row.IsDeleted, token);
            if (employee is null) return;
            var created = lwd.ToDateTime(TimeOnly.MinValue).AddDays(-30);
            var row = new OffboardingRow
            {
                PublicId = publicId,
                CompanyId = employee.CompanyId,
                CaseNumber = caseNumber,
                EmployeeId = employee.Id,
                SeparationType = reason == "End of contract" ? "EndOfContract" : "Resignation",
                Status = status,
                ResignationDate = DateOnly.FromDateTime(created),
                EffectiveDate = lwd,
                NoticePeriodStartDate = DateOnly.FromDateTime(created),
                NoticePeriodDays = 30,
                ProposedLastWorkingDate = lwd,
                LastWorkingDate = lwd,
                Reason = reason,
                Details = history,
                PersonalEmail = employee.PersonalEmail ?? employee.WorkEmail,
                PersonalEmailVerified = lettersDone || status == "Completed",
                RelievingLetterGenerated = lettersDone,
                ExperienceLetterGenerated = lettersDone,
                AccountDeactivated = status == "Completed",
                AccountDeactivatedDate = status == "Completed" ? lwd.ToDateTime(new TimeOnly(18, 0)) : null,
                CompletedDate = status == "Completed" ? new DateTime(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc) : null,
                CreatedDate = created,
                CreatedBy = admin.CreatedBy
            };
            db.Offboardings.Add(row);
            await db.SaveChangesAsync(token);
            db.OffboardingHistories.Add(new OffboardingHistory
            {
                CompanyId = row.CompanyId,
                OffboardingId = row.Id,
                Action = "Submitted",
                ToStatus = status,
                Remarks = history,
                CreatedDate = created
            });

            if (handoverConfirmed || handoverStatus != "NotStarted")
            {
                db.WorkHandovers.Add(new WorkHandover
                {
                    PublicId = Stable($"{key}:handover"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    Status = handoverStatus,
                    HandoverStatus = handoverStatus,
                    ClientTransferStatus = handoverStatus == "Confirmed" ? "NotApplicable" : "Pending",
                    PlanNotes = "Knowledge transfer pack in the shared drive.",
                    Remarks = "Reporting manager",
                    CriticalSystems = "VPN, Git, Payroll console",
                    KeyContacts = "Team lead and HRBP",
                    DocsLocation = "\\\\files\\handover\\" + employee.EmployeeCode,
                    InitiatedDate = created.AddDays(2),
                    PlanSubmittedDate = created.AddDays(3),
                    ConfirmedDate = handoverStatus == "Confirmed" ? created.AddDays(7) : null,
                    CreatedDate = created.AddDays(2)
                });
            }

            if (openException)
            {
                db.OffboardingExceptions.Add(new OffboardingException
                {
                    PublicId = Stable($"{key}:ex"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    Category = "IT",
                    Severity = "High",
                    Reason = "Laptop return not acknowledged.",
                    Status = "OPEN",
                    CreatedDate = created.AddDays(8)
                });
            }

            if (interviewDone)
            {
                var interview = new ExitInterview
                {
                    PublicId = Stable($"{key}:iv"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    Status = "Completed",
                    InterviewDate = lwd.AddDays(-5),
                    Mode = "Video",
                    CreatedDate = created.AddDays(10)
                };
                db.ExitInterviews.Add(interview);
                await db.SaveChangesAsync(token);
                db.ExitInterviewFeedbacks.Add(new ExitInterviewFeedback
                {
                    PublicId = Stable($"{key}:ivf"),
                    CompanyId = row.CompanyId,
                    ExitInterviewId = interview.Id,
                    WouldRecommend = true,
                    WouldWorkAgain = true,
                    MetExpectations = true,
                    OverallFeedback = "Positive exit interview recorded.",
                    SubmittedAt = created.AddDays(10),
                    FinalizedAt = created.AddDays(10),
                    CreatedDate = created.AddDays(10)
                });
            }

            if (settlementDone)
            {
                db.FullAndFinalSettlements.Add(new FullAndFinalSettlement
                {
                    PublicId = Stable($"{key}:ff"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    SettlementDate = lwd,
                    GrossAmount = 85000,
                    DeductionAmount = 2500,
                    NetAmount = 82500,
                    Status = "UPLOADED",
                    ProcessedDate = lwd.ToDateTime(new TimeOnly(11, 0)),
                    Remarks = "Final settlement confirmation on file.",
                    CreatedDate = lwd.ToDateTime(new TimeOnly(11, 0))
                });
            }

            if (lettersDone)
            {
                var relieving = await DummyLetterAsync(row, "relieving-letter.html", token);
                var experience = await DummyLetterAsync(row, "experience-letter.html", token);
                db.OffboardingDocuments.Add(new OffboardingDocument
                {
                    PublicId = Stable($"{key}:rel"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    DocumentType = "RELIEVING_LETTER",
                    FileStorageId = relieving.Id,
                    DocumentStatus = status == "Completed" ? "Sent" : "Uploaded",
                    EmailStatus = status == "Completed" ? "SENT" : "PENDING",
                    SentTo = status == "Completed" ? row.PersonalEmail : null,
                    CreatedDate = lwd.ToDateTime(new TimeOnly(12, 0))
                });
                db.OffboardingDocuments.Add(new OffboardingDocument
                {
                    PublicId = Stable($"{key}:exp"),
                    CompanyId = row.CompanyId,
                    OffboardingId = row.Id,
                    DocumentType = "EXPERIENCE_LETTER",
                    FileStorageId = experience.Id,
                    DocumentStatus = status == "Completed" ? "Sent" : "Uploaded",
                    EmailStatus = status == "Completed" ? "SENT" : "PENDING",
                    SentTo = status == "Completed" ? row.PersonalEmail : null,
                    CreatedDate = lwd.ToDateTime(new TimeOnly(12, 0))
                });
            }

            await db.SaveChangesAsync(token);
        }

        async Task<FileStorage> DummyLetterAsync(OffboardingRow row, string fileName, CancellationToken token)
        {
            var file = new FileStorage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = row.CompanyId,
                StorageMode = "Local",
                ObjectKey = $"virtual/offboarding/{row.PublicId:N}/{fileName}",
                FileName = fileName,
                ContentType = "text/html",
                FileSizeBytes = 1,
                CreatedDate = DateTime.UtcNow
            };
            db.FileStorages.Add(file);
            await db.SaveChangesAsync(token);
            return file;
        }
    }
}
