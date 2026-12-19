using System.Text.Json;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    async Task EnsureCandidateOnboardingAsync(CancellationToken cancellationToken)
    {
        var abs = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "ABS" && !row.IsDeleted, cancellationToken);
        var ait = await db.Companies.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.Code == "AIT" && !row.IsDeleted, cancellationToken);
        if (abs is null) return;
        var admin = await db.Employees.IgnoreQueryFilters()
            .FirstOrDefaultAsync(row => row.PublicId == LocalAdminId && !row.IsDeleted, cancellationToken);

        var terms = await EnsurePolicyAsync(abs, "cand.policy.terms", "Terms of Employment", "Terms & Conditions",
            "<p>This pack sets out working hours, confidentiality, and the conditions of employment for new joiners at Aetram Business Solutions.</p><p>Candidates must acknowledge every section before continuing onboarding.</p>",
            1, cancellationToken);
        var conduct = await EnsurePolicyAsync(abs, "cand.policy.conduct", "Code of Conduct", "HR Policy",
            "<p>Treat colleagues with respect, follow anti-bribery rules, and report conflicts of interest immediately.</p>",
            2, cancellationToken);
        var itPolicy = await EnsurePolicyAsync(ait ?? abs, "cand.policy.it", "IT Acceptable Use", "IT Policy",
            "<p>Company devices, email and cloud tools are for business use. Do not share credentials or store customer data on personal devices.</p>",
            1, cancellationToken);

        var termsQuiz = await EnsureQuizAsync(abs, terms, "cand.quiz.terms", "Terms of Employment quiz", 70, cancellationToken,
            Q("q1", "Confidential company information may be shared with friends if they work in HR.",
                ("o1", "True", false), ("o2", "False", true)),
            Q("q2", "New joiners must complete onboarding acknowledgements before their first working day.",
                ("o1", "Yes", true), ("o2", "No", false)));
        var conductQuiz = await EnsureQuizAsync(abs, conduct, "cand.quiz.conduct", "Code of Conduct quiz", 80, cancellationToken,
            Q("q1", "Gifts above the policy limit must be declared.",
                ("o1", "Yes", true), ("o2", "Only cash gifts", false), ("o3", "Never", false)));
        await EnsureQuizAsync(ait ?? abs, itPolicy, "cand.quiz.it", "IT Acceptable Use quiz", 75, cancellationToken,
            Q("q1", "Sharing your password with a teammate is allowed in an emergency.",
                ("o1", "True", false), ("o2", "False", true)));

        var template = await EnsureTemplateAsync(abs, "cand.template.abs", "Standard India Onboarding", true,
            [terms, conduct], termsQuiz, cancellationToken);

        await EnsureInvitationAsync(template, "cand.inv.kavya", "Kavya", "Nair", "kavya.nair@example.com", "InvitationSent",
            DateTime.UtcNow.AddDays(12), null, null, cancellationToken);
        await EnsureInvitationAsync(template, "cand.inv.rohan", "Rohan", "Pillai", "rohan.pillai@example.com", "InProgress",
            DateTime.UtcNow.AddDays(8), ProfileJson("Rohan", "Pillai", "rohan.pillai@example.com", "Chennai"), null, cancellationToken);
        await EnsureInvitationAsync(template, "cand.inv.ishita", "Ishita", "Bose", "ishita.bose@example.com", "Submitted",
            DateTime.UtcNow.AddDays(6), ProfileJson("Ishita", "Bose", "ishita.bose@example.com", "Bengaluru"), DateTime.UtcNow.AddDays(-1), cancellationToken);
        await EnsureInvitationAsync(template, "cand.inv.vikram", "Vikram", "Sethi", "vikram.sethi@example.com", "Approved",
            DateTime.UtcNow.AddDays(10), ProfileJson("Vikram", "Sethi", "vikram.sethi@example.com", "Mumbai"), DateTime.UtcNow.AddDays(-3), cancellationToken);
        await EnsureInvitationAsync(template, "cand.inv.neha", "Neha", "Kapoor", "neha.kapoor@example.com", "CorrectionRequired",
            DateTime.UtcNow.AddDays(5), ProfileJson("Neha", "Kapoor", "neha.kapoor@example.com", "Hyderabad"), DateTime.UtcNow.AddDays(-2), cancellationToken);
        await EnsureInvitationAsync(template, "cand.inv.aditya", "Aditya", "Menon", "aditya.menon@example.com", "UnderReview",
            DateTime.UtcNow.AddDays(9), ProfileJson("Aditya", "Menon", "aditya.menon@example.com", "Chennai"), DateTime.UtcNow.AddHours(-6), cancellationToken);

        async Task<CandidateOnboardingPolicy> EnsurePolicyAsync(
            Company company, string key, string title, string category, string html, int order, CancellationToken token)
        {
            var publicId = Stable(key);
            var existing = await db.CandidateOnboardingPolicies.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == publicId, token);
            if (existing is not null) return existing;
            var row = new CandidateOnboardingPolicy
            {
                PublicId = publicId,
                CompanyId = company.Id,
                Title = title,
                Category = category,
                ContentHtml = html,
                PolicyVersion = 1,
                IsMandatory = true,
                DisplayOrder = order,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin?.CreatedBy
            };
            db.CandidateOnboardingPolicies.Add(row);
            await db.SaveChangesAsync(token);
            return row;
        }

        async Task<CandidateOnboardingQuiz> EnsureQuizAsync(
            Company company, CandidateOnboardingPolicy policy, string key, string title, decimal pass, CancellationToken token,
            params CandQuestion[] questions)
        {
            var publicId = Stable(key);
            var existing = await db.CandidateOnboardingQuizzes.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == publicId, token);
            if (existing is not null) return existing;
            var payload = JsonSerializer.Serialize(new
            {
                policyPublicId = policy.PublicId,
                questions = questions.Select(question => new
                {
                    id = question.Id,
                    text = question.Text,
                    points = 1,
                    correctOptionId = question.Options.First(option => option.Correct).Id,
                    options = question.Options.Select(option => new { id = option.Id, text = option.Text })
                })
            });
            var row = new CandidateOnboardingQuiz
            {
                PublicId = publicId,
                CompanyId = company.Id,
                Title = title,
                Instructions = "Answer every question. Passing score is required to continue onboarding.",
                PassingPercent = pass,
                MaxAttempts = 3,
                ShuffleQuestions = true,
                ShuffleOptions = true,
                ShowScore = true,
                ShowAnswers = false,
                QuestionsJson = payload,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin?.CreatedBy
            };
            db.CandidateOnboardingQuizzes.Add(row);
            await db.SaveChangesAsync(token);
            return row;
        }

        async Task<CandidateOnboardingTemplate> EnsureTemplateAsync(
            Company company, string key, string name, bool isDefault,
            CandidateOnboardingPolicy[] policies, CandidateOnboardingQuiz quiz, CancellationToken token)
        {
            var publicId = Stable(key);
            var existing = await db.CandidateOnboardingTemplates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(row => row.PublicId == publicId, token);
            if (existing is not null) return existing;
            var row = new CandidateOnboardingTemplate
            {
                PublicId = publicId,
                CompanyId = company.Id,
                Name = name,
                Description = "Default pre-hire pack: policies, quiz, documents and orientation video.",
                IsDefault = isDefault,
                StepsJson = JsonSerializer.Serialize(new
                {
                    steps = new[] { "personal", "documents", "policies", "quiz", "video", "review" },
                    quizPublicIds = new[] { quiz.PublicId }
                }),
                CandidateOnboardingQuizId = quiz.Id,
                PassingPercent = 70,
                MaxQuizAttempts = 3,
                RequiredVideoWatchPercent = 80,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = admin?.CreatedBy
            };
            db.CandidateOnboardingTemplates.Add(row);
            await db.SaveChangesAsync(token);

            var sort = 1;
            foreach (var policy in policies)
            {
                db.CandidateOnboardingTemplatePolicies.Add(new CandidateOnboardingTemplatePolicy
                {
                    PublicId = Stable($"{key}:policy:{policy.PublicId:N}"),
                    CompanyId = company.Id,
                    CandidateOnboardingTemplateId = row.Id,
                    CandidateOnboardingPolicyId = policy.Id,
                    SortOrder = sort++,
                    CreatedDate = DateTime.UtcNow
                });
            }
            sort = 1;
            foreach (var type in new[] { "Resume", "Government ID" })
            {
                db.CandidateOnboardingTemplateDocuments.Add(new CandidateOnboardingTemplateDocument
                {
                    PublicId = Stable($"{key}:doc:{type}"),
                    CompanyId = company.Id,
                    CandidateOnboardingTemplateId = row.Id,
                    DocumentType = type,
                    IsMandatory = true,
                    SortOrder = sort++,
                    CreatedDate = DateTime.UtcNow
                });
            }
            var videoPublicId = Stable($"{key}:video");
            var video = await db.CandidateOnboardingVideos.IgnoreQueryFilters()
                .FirstOrDefaultAsync(item => item.PublicId == videoPublicId, token);
            if (video is null)
            {
                video = new CandidateOnboardingVideo
                {
                    PublicId = videoPublicId,
                    CompanyId = company.Id,
                    Title = "Welcome to Aetram",
                    YoutubeUrl = "https://www.youtube.com/watch?v=ScMzIvxBSi4",
                    YoutubeVideoId = "ScMzIvxBSi4",
                    RequiredWatchPercent = 80,
                    DisplayOrder = 1,
                    IsMandatory = true,
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                };
                db.CandidateOnboardingVideos.Add(video);
                await db.SaveChangesAsync(token);
            }
            db.CandidateOnboardingTemplateVideos.Add(new CandidateOnboardingTemplateVideo
            {
                PublicId = Stable($"{key}:tplvideo"),
                CompanyId = company.Id,
                CandidateOnboardingTemplateId = row.Id,
                CandidateOnboardingVideoId = video.Id,
                SortOrder = 1,
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(token);
            return row;
        }

        async Task EnsureInvitationAsync(
            CandidateOnboardingTemplate template, string key, string first, string last, string email,
            string status, DateTime expires, string? profileJson, DateTime? submitted, CancellationToken token)
        {
            var publicId = Stable(key);
            if (await db.CandidateOnboardingInvitations.IgnoreQueryFilters().AnyAsync(row => row.PublicId == publicId, token))
                return;
            var row = new CandidateOnboardingInvitation
            {
                PublicId = publicId,
                CompanyId = template.CompanyId,
                CandidateOnboardingTemplateId = template.Id,
                FirstName = first,
                LastName = last,
                PersonalEmail = email,
                Status = status,
                ExpiresAt = expires,
                ProfileJson = profileJson,
                SubmittedAt = submitted,
                ApprovedAt = status == "Approved" ? DateTime.UtcNow.AddDays(-1) : null,
                LastActivityAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow.AddDays(-5),
                CreatedBy = admin?.CreatedBy
            };
            db.CandidateOnboardingInvitations.Add(row);
            await db.SaveChangesAsync(token);
            db.CandidateOnboardingAudits.Add(new CandidateOnboardingAudit
            {
                CompanyId = row.CompanyId,
                CandidateOnboardingInvitationId = row.Id,
                Action = "Created",
                ActorType = "HR",
                ActorUserId = admin?.CreatedBy,
                NewStatus = status,
                Remarks = "Demo invitation",
                CreatedDate = row.CreatedDate
            });
            if (status is "Submitted" or "Approved" or "UnderReview" or "CorrectionRequired" or "InProgress")
            {
                var quiz = await db.CandidateOnboardingQuizzes.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(item => item.PublicId == Stable("cand.quiz.terms"), token);
                if (quiz is not null)
                {
                    db.CandidateOnboardingQuizAttempts.Add(new CandidateOnboardingQuizAttempt
                    {
                        PublicId = Stable($"{key}:attempt"),
                        CompanyId = row.CompanyId,
                        CandidateOnboardingInvitationId = row.Id,
                        CandidateOnboardingQuizId = quiz.Id,
                        AttemptNumber = 1,
                        AnswersJson = "{}",
                        Score = status == "CorrectionRequired" ? 40 : 90,
                        ScorePercent = status == "CorrectionRequired" ? 40 : 90,
                        Passed = status != "CorrectionRequired",
                        StartedAt = DateTime.UtcNow.AddDays(-2),
                        CompletedAt = DateTime.UtcNow.AddDays(-2),
                        CreatedDate = DateTime.UtcNow.AddDays(-2)
                    });
                }
                var policy = await db.CandidateOnboardingPolicies.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(item => item.PublicId == Stable("cand.policy.terms"), token);
                if (policy is not null)
                {
                    db.CandidateOnboardingPolicyAcks.Add(new CandidateOnboardingPolicyAck
                    {
                        PublicId = Stable($"{key}:ack"),
                        CompanyId = row.CompanyId,
                        CandidateOnboardingInvitationId = row.Id,
                        CandidateOnboardingPolicyId = policy.Id,
                        PolicyVersion = 1,
                        AcceptedName = $"{first} {last}",
                        AcceptedAt = DateTime.UtcNow.AddDays(-2),
                        CreatedDate = DateTime.UtcNow.AddDays(-2)
                    });
                }
            }
            await db.SaveChangesAsync(token);
        }
    }

    static string ProfileJson(string first, string last, string email, string city) =>
        JsonSerializer.Serialize(new
        {
            firstName = first,
            lastName = last,
            email,
            phone = "+91 98765 43210",
            dateOfBirth = "1996-04-12",
            gender = "Female",
            addressLine1 = "12 Anna Salai",
            city,
            state = "Tamil Nadu",
            experience = new[]
            {
                new { company = "Prior Employer", title = "Analyst", startDate = "2022-01-01", endDate = "2025-12-31", isCurrent = false }
            }
        });

    static CandQuestion Q(string id, string text, params (string Id, string Text, bool Correct)[] options) =>
        new(id, text, options.Select(option => new CandOption(option.Id, option.Text, option.Correct)).ToArray());

    sealed record CandQuestion(string Id, string Text, CandOption[] Options);
    sealed record CandOption(string Id, string Text, bool Correct);
}
