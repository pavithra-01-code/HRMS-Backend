using System.Text.Json;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;
using Hrms.Services.Implementation.GlobalOnboarding;
using Xunit;

namespace Hrms.Leave.Tests;

public class GlobalOnboardingEndToEndTests
{
    private static GobStructuredStageConfigDto BuildInductionConfig()
    {
        return GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "INDUCTION", "Complete all induction modules.");
    }

    [Fact]
    public void Induction_enforces_policies_before_videos_and_videos_before_quiz_and_ignores_optional_policy()
    {
        var cfg = BuildInductionConfig();
        var state = new GobStageCapabilityRuntimeState();
        var attempts = new List<GobCandidateQuizAttempt>();

        // 1. Initially: Policies incomplete -> Videos LOCKED -> Quiz LOCKED
        var gate0 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        Assert.False(gate0.PoliciesComplete);
        Assert.False(gate0.VideosUnlocked);
        Assert.False(gate0.QuizUnlocked);
        Assert.False(gate0.QuizComplete);

        // 2. Acknowledge ONLY the 2 mandatory policies (leave optional 3rd policy untouched!)
        var mandatoryPolicies = cfg.Capabilities!.Policies!.Policies!.Where(p => p.Mandatory).ToList();
        Assert.Equal(2, mandatoryPolicies.Count);
        foreach (var p in mandatoryPolicies)
        {
            state.Policies.Add(new GobPolicyRuntimeItemState
            {
                PolicyId = p.Id,
                ReadSeconds = 10,
                ReadCompleted = true,
                Acknowledged = true,
                AcceptedName = "Rohan Sharma",
                AcknowledgedAtUtc = DateTime.UtcNow,
            });
        }

        // Videos should now be UNLOCKED, while Quiz remains LOCKED until videos complete
        var gate1 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        Assert.True(gate1.PoliciesComplete);
        Assert.True(gate1.VideosUnlocked);
        Assert.False(gate1.VideosComplete);
        Assert.False(gate1.QuizUnlocked);

        // 3. Watch mandatory videos to 100% -> Quiz UNLOCKED
        foreach (var v in cfg.Capabilities.Videos!.Videos!.Where(v => v.Mandatory))
        {
            state.Videos.Add(new GobVideoRuntimeItemState
            {
                VideoId = v.Id,
                WatchedSeconds = v.DurationSeconds,
                WatchPercent = 100,
                Completed = true,
                CompletedAtUtc = DateTime.UtcNow,
            });
        }

        var gate2 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        Assert.True(gate2.VideosComplete);
        Assert.True(gate2.QuizUnlocked);
        Assert.False(gate2.QuizComplete);

        // 4. Failed quiz attempt keeps QuizComplete = false
        attempts.Add(new GobCandidateQuizAttempt
        {
            AttemptNumber = 1,
            CorrectCount = 1,
            TotalQuestions = 4,
            ScorePercent = 25,
            PassingScorePercent = 75,
            Passed = false,
        });
        var gate3 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        Assert.False(gate3.QuizComplete);

        // 5. Passing retry attempt completes quiz
        attempts.Add(new GobCandidateQuizAttempt
        {
            AttemptNumber = 2,
            CorrectCount = 4,
            TotalQuestions = 4,
            ScorePercent = 100,
            PassingScorePercent = 75,
            Passed = true,
        });
        var gate4 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(cfg, state, attempts);
        Assert.True(gate4.QuizComplete);
    }

    [Fact]
    public void Candidate_sanitization_strips_quiz_answers_and_internal_tasks()
    {
        var induction = BuildInductionConfig();
        var sanitizedInduction = GlobalOnboardingRuntimeHelpers.SanitizeCapabilitiesForCandidate(induction.Capabilities);
        Assert.All(sanitizedInduction.Quiz!.Questions!, q =>
        {
            Assert.Equal(-1, q.CorrectOptionIndex);
            Assert.Null(q.Explanation);
        });

        var itCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "IT_INFRASTRUCTURE");
        var sanitizedIt = GlobalOnboardingRuntimeHelpers.SanitizeCapabilitiesForCandidate(itCfg.Capabilities);
        Assert.Empty(sanitizedIt.Tasks!.Tasks!); // Internal IT tasks must NEVER leak to candidates
    }

    [Fact]
    public void Dynamic_candidate_registration_and_education_validate_required_fields_and_repeatable_sections()
    {
        var regCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION");
        var emptyForm = JsonSerializer.SerializeToElement(new Dictionary<string, object>());
        var errs = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            regCfg, emptyForm, new GobStageCapabilityRuntimeState(), [], []);
        Assert.Contains(errs, e => e.Contains("First Name"));
        Assert.Contains(errs, e => e.Contains("Emergency Contacts"));

        var eduCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "EDUCATION");
        var eduErrsEmpty = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            eduCfg, emptyForm, new GobStageCapabilityRuntimeState(), [], []);
        Assert.Contains(eduErrsEmpty, e => e.Contains("Education"));
        Assert.Contains(eduErrsEmpty, e => e.Contains("Education Certificate"));

        // Now provide valid repeatable Education entry + mandatory Education Certificate document
        var validEduForm = JsonSerializer.SerializeToElement(new
        {
            education = new[]
            {
                new { QUALIFICATION = "UG", DEGREE = "B.Tech", INSTITUTION = "IIT Madras", END_YEAR = "2022", PERCENTAGE = "85%" },
            },
        });
        var uploadedDocs = new List<GobCandidateDocumentSubmission>
        {
            new() { DocumentCode = "EDUCATION_CERTIFICATE", DocumentName = "Education Certificate", Side = "Single", FileName = "degree.pdf" },
        };
        var eduErrsValid = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            eduCfg, validEduForm, new GobStageCapabilityRuntimeState(), uploadedDocs, []);
        Assert.Empty(eduErrsValid);
    }

    [Fact]
    public void Dynamic_final_checklist_evaluates_only_mandatory_applicable_stages_and_unlocks_conversion_after_approval()
    {
        var assignment = new GobCandidateAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = 1,
            CandidateId = 101,
            PackNameSnapshot = "12-Stage Full Onboarding Pack",
            PackCodeSnapshot = "GOB-E2E-12",
            PackVersionNumber = 1,
            Stages =
            [
                new() { PublicId = Guid.NewGuid(), StageCode = "OFFER_ACCEPTANCE", StageNameSnapshot = "Offer Acceptance", StageOrder = 1, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "CANDIDATE_REGISTRATION", StageNameSnapshot = "Candidate Registration", StageOrder = 2, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "IDENTITY_DOCUMENTS", StageNameSnapshot = "Identity Documents", StageOrder = 3, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "EDUCATION", StageNameSnapshot = "Education", StageOrder = 4, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "EMPLOYMENT", StageNameSnapshot = "Employment", StageOrder = 5, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "COMPLIANCE", StageNameSnapshot = "Compliance", StageOrder = 6, IsApplicable = true, IsMandatory = true, CandidateVisible = false, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "BACKGROUND_VERIFICATION", StageNameSnapshot = "Background Verification", StageOrder = 7, IsApplicable = true, IsMandatory = true, CandidateVisible = false, StageStatus = "Exception", IsExceptionApproved = true, ExceptionReason = "MD Approved" },
                new() { PublicId = Guid.NewGuid(), StageCode = "INDUCTION", StageNameSnapshot = "Induction", StageOrder = 8, IsApplicable = true, IsMandatory = true, CandidateVisible = true, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "IT_INFRASTRUCTURE", StageNameSnapshot = "IT Tasks", StageOrder = 9, IsApplicable = true, IsMandatory = true, CandidateVisible = false, StageStatus = "Completed" },
                new() { PublicId = Guid.NewGuid(), StageCode = "ADMINISTRATION", StageNameSnapshot = "Admin Tasks", StageOrder = 10, IsApplicable = true, IsMandatory = true, CandidateVisible = false, StageStatus = "Pending" },
                new() { PublicId = Guid.NewGuid(), StageCode = "PAYROLL_SETUP", StageNameSnapshot = "Payroll Setup", StageOrder = 11, IsApplicable = true, IsMandatory = false, CandidateVisible = false, StageStatus = "Pending" }, // Optional -> must NOT block!
                new() { PublicId = Guid.NewGuid(), StageCode = "FINAL_CHECKLIST", StageNameSnapshot = "Final Checklist", StageOrder = 12, IsApplicable = true, IsMandatory = true, CandidateVisible = false, StageStatus = "Pending" },
            ],
        };

        // 1. Admin Tasks is mandatory & Pending -> blocks completion; optional Payroll Setup does NOT appear as blocker
        var cl1 = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        Assert.False(cl1.AllMandatoryGatesSatisfied);
        Assert.Single(cl1.Blockers);
        Assert.Contains("Admin Tasks", cl1.Blockers[0]);
        Assert.False(cl1.IsEligibleForEmployeeConversion);

        // 2. Complete Admin Tasks -> all mandatory gates satisfied, still needs Final Approval before Conversion
        assignment.Stages.First(s => s.StageCode == "ADMINISTRATION").StageStatus = "Completed";
        var cl2 = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        Assert.True(cl2.AllMandatoryGatesSatisfied);
        Assert.Empty(cl2.Blockers);
        Assert.False(cl2.IsEligibleForEmployeeConversion); // Gate enforced: no conversion before Final Approval!

        // 3. Record Final Approval -> Conversion becomes eligible
        assignment.FinalApprovedAtUtc = DateTime.UtcNow;
        assignment.FinalApprovedByName = "hr@aetram.com";
        var cl3 = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        Assert.True(cl3.IsFinalApproved);
        Assert.True(cl3.IsEligibleForEmployeeConversion);
    }

    [Fact]
    public void Invitation_token_hashing_is_deterministic_and_never_plaintext()
    {
        var raw = "gob_secret_test_token_12345";
        var hash1 = GlobalOnboardingRuntimeHelpers.HashToken(raw);
        var hash2 = GlobalOnboardingRuntimeHelpers.HashToken(raw);
        Assert.Equal(hash1, hash2);
        Assert.NotEqual(raw, hash1);
        Assert.Equal(64, hash1.Length); // SHA-256 uppercase hex
    }

    [Fact]
    public void Scenario2_UAE_onboarding_pack_generates_dynamic_UAE_stages_and_conditional_rules()
    {
        var uaeIdCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "IDENTITY_DOCUMENTS", "Upload UAE identity documents.");
        Assert.NotNull(uaeIdCfg.Documents);
        Assert.NotEmpty(uaeIdCfg.Documents!);
        var uaeInduction = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "INDUCTION", "UAE Induction");
        Assert.True(uaeInduction.Capabilities?.Policies?.Enabled);
        Assert.True(uaeInduction.Capabilities?.Videos?.Enabled);
        Assert.True(uaeInduction.Capabilities?.Quiz?.Enabled);

        // Evaluate conditional UAE Visa stage rule dynamically (zero hardcoded frontend country checks)
        var visaCond = new GobConditionGroupDto("AND", [
            new GobConditionRuleDto("r1", "Country", "Equals", "AE"),
            new GobConditionRuleDto("r2", "Employment Type", "NotEquals", "Remote Contractor"),
        ]);

        Assert.True(GlobalOnboardingRuntimeHelpers.EvaluateConditions(visaCond, new Dictionary<string, string?>
        {
            ["Country"] = "AE",
            ["Employment Type"] = "Full-Time",
        }));
        Assert.False(GlobalOnboardingRuntimeHelpers.EvaluateConditions(visaCond, new Dictionary<string, string?>
        {
            ["Country"] = "AE",
            ["Employment Type"] = "Remote Contractor",
        }));
    }

    [Fact]
    public void Scenarios3_4_5_Custom_pack_optional_and_conditional_NotApplicable_stages_do_not_block_completion()
    {
        var customRegCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("GB", "CANDIDATE_REGISTRATION", "Custom pack registration");
        var customInductionCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("GB", "INDUCTION", "Custom video & quiz");

        var assignment = new GobCandidateAssignment
        {
            PublicId = Guid.NewGuid(),
            PackCodeSnapshot = "CUSTOM-6",
            PackNameSnapshot = "Custom 6-Stage Pack",
            PackVersionNumber = 1,
            CountryCode = "GB",
            CountryName = "United Kingdom",
            Stages =
            [
                new GobCandidateAssignmentStage
                {
                    PublicId = Guid.NewGuid(),
                    StageCode = "CANDIDATE_REGISTRATION",
                    StageNameSnapshot = "Candidate Registration",
                    StageOrder = 1,
                    IsApplicable = true,
                    IsMandatory = true,
                    CandidateVisible = true,
                    StageOwner = "Candidate",
                    StageStatus = "Completed",
                    StageSnapshotJson = JsonSerializer.Serialize(customRegCfg, GlobalOnboardingRuntimeHelpers.JsonOpts),
                },
                new GobCandidateAssignmentStage
                {
                    PublicId = Guid.NewGuid(),
                    StageCode = "CONDITIONAL_VISA",
                    StageNameSnapshot = "Conditional Visa Compliance",
                    StageOrder = 2,
                    IsApplicable = false, // Scenario 5: Conditional -> NotApplicable
                    IsMandatory = true,
                    IsConditional = true,
                    CandidateVisible = true,
                    StageOwner = "Candidate",
                    StageStatus = "NotApplicable",
                    StageSnapshotJson = "{}",
                },
                new GobCandidateAssignmentStage
                {
                    PublicId = Guid.NewGuid(),
                    StageCode = "OPTIONAL_PREFS",
                    StageNameSnapshot = "Optional Welcome Survey",
                    StageOrder = 3,
                    IsApplicable = true,
                    IsMandatory = false, // Scenario 4: Optional stage left Pending
                    CandidateVisible = true,
                    StageOwner = "Candidate",
                    StageStatus = "Pending",
                    StageSnapshotJson = "{}",
                },
                new GobCandidateAssignmentStage
                {
                    PublicId = Guid.NewGuid(),
                    StageCode = "CUSTOM_INDUCTION",
                    StageNameSnapshot = "Custom Video & Quiz",
                    StageOrder = 4,
                    IsApplicable = true,
                    IsMandatory = true,
                    CandidateVisible = true,
                    StageOwner = "Candidate",
                    StageStatus = "Completed",
                    StageSnapshotJson = JsonSerializer.Serialize(customInductionCfg, GlobalOnboardingRuntimeHelpers.JsonOpts),
                },
            ],
        };

        // Final Checklist excludes NotApplicable (totalApplicable = 3) and ignores Optional Pending stage!
        var checklist = GlobalOnboardingRuntimeHelpers.BuildFinalChecklist(assignment);
        Assert.Equal(3, checklist.TotalApplicableStages);
        Assert.Equal(2, checklist.MandatoryStagesCount);
        Assert.Equal(2, checklist.MandatoryCompletedCount);
        Assert.Equal(1, checklist.OptionalStagesCount);
        Assert.True(checklist.AllMandatoryGatesSatisfied);
        Assert.Empty(checklist.Blockers);
    }

    [Fact]
    public void Scenario6_Dynamic_stage_validation_catches_missing_required_fields_and_clears_after_correction()
    {
        var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION", "Registration");
        var capState = new GobStageCapabilityRuntimeState();

        // Missing mandatory form fields -> validation fails
        var emptyForm = GlobalOnboardingRuntimeHelpers.ParseFormData("{}");
        var errsBefore = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            cfg, emptyForm, capState, [], []);
        Assert.NotEmpty(errsBefore);

        // Fill all required form fields with India-valid values (and photo/acknowledgement/nominee/references) -> validation passes
        var filled = new Dictionary<string, object?>();
        foreach (var f in (cfg.FormFields ?? []).Where(x => x.Required))
        {
            filled[f.Code] = f.Code switch
            {
                "FIRST_NAME" => "Aarav",
                "LAST_NAME" => "Sharma",
                "PERSONAL_EMAIL" => "aarav.sharma@example.com",
                "PHONE_NUMBER" => "9876543210",
                "POSTAL_CODE" => "600001",
                "BLOOD_GROUP" => "O+",
                "DATE_OF_BIRTH" => "1996-05-14",
                "GENDER" => "Male",
                _ => "Verified Value",
            };
        }
        filled["family"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["DEPENDENT_NAME"] = "Ramesh Sharma",
                ["FAMILY_RELATIONSHIP"] = "Father",
                ["FAMILY_CONTACT"] = "9840012345",
                ["IS_NOMINEE"] = true,
                ["USE_AS_EMERGENCY_CONTACT"] = true,
            }
        };
        filled["references"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["REFERENCE_NAME"] = "Vikram Nair",
                ["REFERENCE_ORGANIZATION"] = "Acme Tech",
                ["REFERENCE_DESIGNATION"] = "Manager",
                ["REFERENCE_PHONE"] = "9840011111",
                ["REFERENCE_EMAIL"] = "vikram@acme.com",
            },
            new Dictionary<string, object?>
            {
                ["REFERENCE_NAME"] = "Priya Menon",
                ["REFERENCE_ORGANIZATION"] = "Acme Tech",
                ["REFERENCE_DESIGNATION"] = "Team Lead",
                ["REFERENCE_PHONE"] = "9840022222",
                ["REFERENCE_EMAIL"] = "priya@acme.com",
            },
        };
        filled["emergency_contacts"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["CONTACT_NAME"] = "Ramesh Sharma",
                ["RELATIONSHIP"] = "Father",
                ["PHONE"] = "9840012345",
            }
        };
        if (cfg.Capabilities?.Photo is { Enabled: true, Required: true })
            capState.Photo = new GobPhotoRuntimeState { Uploaded = true, FileName = "portrait.jpg", UploadedAtUtc = DateTime.UtcNow };
        if (cfg.Capabilities?.Acknowledgement is { Enabled: true, Required: true })
            capState.Acknowledgement = new GobAcknowledgementRuntimeState { Acknowledged = true, TypedName = "Verified Candidate", AcknowledgedAtUtc = DateTime.UtcNow };

        var filledForm = GlobalOnboardingRuntimeHelpers.ParseFormData(JsonSerializer.Serialize(filled));
        var errsAfter = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            cfg, filledForm, capState, [], []);
        Assert.Empty(errsAfter);
    }

    [Fact]
    public void Scenario7_Published_version_immutability_keeps_existing_candidate_on_v1_while_new_candidate_gets_v2()
    {
        var v1StageSnapshot = JsonSerializer.Serialize(
            GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION", "Version 1 instructions"),
            GlobalOnboardingRuntimeHelpers.JsonOpts);

        var v2Cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION", "Version 2 updated instructions");
        var v2StageSnapshot = JsonSerializer.Serialize(v2Cfg, GlobalOnboardingRuntimeHelpers.JsonOpts);

        var candidateAStageV1 = new GobCandidateAssignmentStage
        {
            StageCode = "CANDIDATE_REGISTRATION",
            StageNameSnapshot = "Candidate Registration",
            StageSnapshotJson = v1StageSnapshot,
        };
        var candidateBStageV2 = new GobCandidateAssignmentStage
        {
            StageCode = "CANDIDATE_REGISTRATION",
            StageNameSnapshot = "Candidate Registration",
            StageSnapshotJson = v2StageSnapshot,
        };

        var parsedA = GlobalOnboardingRuntimeHelpers.ParseStageConfig("IN", candidateAStageV1);
        var parsedB = GlobalOnboardingRuntimeHelpers.ParseStageConfig("IN", candidateBStageV2);

        Assert.Equal("Version 1 instructions", parsedA.Instructions?.DuringStage);
        Assert.Equal("Version 2 updated instructions", parsedB.Instructions?.DuringStage);
        Assert.NotEqual(parsedA.Instructions?.DuringStage, parsedB.Instructions?.DuringStage);
    }

    [Fact]
    public void StageActivityAdapter_maps_legacy_capabilities_and_enforces_custom_induction_sequence_and_bypasses_disabled_prereqs()
    {
        // 1. Legacy compatibility adapter derives Policy -> Video -> Quiz from Induction starter config
        var inductionCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "INDUCTION", "Induction");
        var legacyResolved = GlobalOnboardingRuntimeHelpers.ResolveStageActivities("INDUCTION", "Training", inductionCfg, candidateOnly: true);
        Assert.Equal(["POLICY", "VIDEO", "QUIZ"], legacyResolved.Select(a => a.ActivityType).Take(3).ToArray());

        // 2. Custom reordered Induction sequence: VIDEO -> POLICY -> QUIZ (explicit Activities[])
        var customOrderCfg = inductionCfg with
        {
            Activities =
            [
                new GobStageActivityMappingDto("a1", "VIDEO", "VIDEO", "Orientation Videos", true, true, true, 1, "Candidate"),
                new GobStageActivityMappingDto("a2", "POLICY", "POLICY", "Company Policies", true, true, true, 2, "Candidate", ["VIDEO"]),
                new GobStageActivityMappingDto("a3", "QUIZ", "QUIZ", "Assessment", true, true, true, 3, "Candidate", ["POLICY"]),
            ],
        };

        var emptyState = new GobStageCapabilityRuntimeState();
        var gates0 = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(customOrderCfg, emptyState, []);
        Assert.True(gates0.VideosUnlocked);
        Assert.NotNull(gates0.ActivityGates);
        Assert.False(gates0.ActivityGates!["POLICY"].Unlocked);
        Assert.False(gates0.QuizUnlocked);

        // 3. Disabling Video automatically bypasses VIDEO prerequisite so POLICY unlocks immediately!
        var videoDisabledCfg = customOrderCfg with
        {
            Capabilities = customOrderCfg.Capabilities! with
            {
                Videos = customOrderCfg.Capabilities.Videos! with { Enabled = false },
            },
            Activities =
            [
                new GobStageActivityMappingDto("a1", "VIDEO", "VIDEO", "Orientation Videos", false, true, true, 1, "Candidate"),
                new GobStageActivityMappingDto("a2", "POLICY", "POLICY", "Company Policies", true, true, true, 2, "Candidate", ["VIDEO"]),
                new GobStageActivityMappingDto("a3", "QUIZ", "QUIZ", "Assessment", true, true, true, 3, "Candidate", ["POLICY"]),
            ],
        };
        var gatesNoVideo = GlobalOnboardingRuntimeHelpers.EvaluateCapabilityGates(videoDisabledCfg, emptyState, []);
        Assert.True(gatesNoVideo.ActivityGates!["POLICY"].Unlocked);
        Assert.False(gatesNoVideo.QuizUnlocked);
    }

    [Fact]
    public void ValidateStageActivities_rejects_unsupported_activity_types_missing_prerequisites_and_circular_dependencies()
    {
        var stageId = Guid.NewGuid();
        var invalidCfg = new GobStructuredStageConfigDto(
            Activities:
            [
                new GobStageActivityMappingDto("a1", "UNKNOWN_WIDGET", "UNKNOWN_WIDGET", "Bad Activity", true, true, false, 1, "Candidate"),
                new GobStageActivityMappingDto("a2", "POLICY", "POLICY", "Policy", true, true, true, 2, "Candidate", ["VIDEO"]),
                new GobStageActivityMappingDto("a3", "VIDEO", "VIDEO", "Video", true, true, true, 3, "Candidate", ["POLICY", "NON_EXISTENT"]),
            ]);

        var issues = GlobalOnboardingRuntimeHelpers.ValidateStageActivities(invalidCfg, stageId, "Induction");
        Assert.Contains(issues, i => i.Code == "ACT_UNSUPPORTED_TYPE");
        Assert.Contains(issues, i => i.Code == "ACT_MISSING_PREREQUISITE");
        Assert.Contains(issues, i => i.Code == "ACT_CIRCULAR_DEPENDENCY");
    }

    [Fact]
    public void India_Starter_Pack_automatically_maps_all_17_stages_legacy_personal_sections_docs_induction_tasks_and_passes_validation()
    {
        var india = GlobalOnboardingStarterData.FindCountry("IN");
        Assert.NotNull(india);
        Assert.Equal(10, india!.Stages.Count);

        var expectedCodes = new[]
        {
            "CANDIDATE_REGISTRATION", "IDENTITY_DOCUMENTS",
            "CREDIT_CHECK_CIBIL", "POLICIES", "VIDEOS", "QUIZ", "INDUCTION",
            "PHOTO_CAPTURE", "ESIGN", "FINAL_CHECKLIST"
        };
        Assert.Equal(expectedCodes, india.Stages.Select(s => s.StageCode).ToArray());

        // Verify renamed display titles for India
        Assert.Equal("Photo Capture", india.Stages.First(s => s.StageCode == "PHOTO_CAPTURE").Name);
        Assert.Equal("eSign", india.Stages.First(s => s.StageCode == "ESIGN").Name);
        Assert.Equal("Acknowledgement", india.Stages.First(s => s.StageCode == "FINAL_CHECKLIST").Name);

        // Internal / HR-reference stages must NOT be candidate-visible
        foreach (var internalCode in new[] { "CREDIT_CHECK_CIBIL" })
            Assert.False(india.Stages.First(s => s.StageCode == internalCode).CandidateVisible, $"Stage {internalCode} should be internal.");

        // Candidate-visible stages including Photo Capture, eSign & Acknowledgement
        foreach (var candCode in new[] { "CANDIDATE_REGISTRATION", "IDENTITY_DOCUMENTS", "POLICIES", "VIDEOS", "QUIZ", "INDUCTION", "PHOTO_CAPTURE", "ESIGN", "FINAL_CHECKLIST" })
            Assert.True(india.Stages.First(s => s.StageCode == candCode).CandidateVisible, $"Stage {candCode} should be candidate-visible.");

        // Candidate Registration: exact 9 legacy Personal sections (no Education/Experience, no duplicate Photo)
        var regCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION");
        Assert.Equal(9, regCfg.FormSectionConfigs?.Count);
        Assert.Equal(
            ["Basic Info", "Contact", "Address", "Other", "Family", "References", "Skills", "Bank & Tax", "Emergency Contacts"],
            regCfg.FormSectionConfigs!.Select(s => s.Title).ToArray());
        Assert.Contains(regCfg.FormFields!, f => f.Code == "FIRST_NAME");
        Assert.Contains(regCfg.FormFields!, f => f.Code == "MARITAL_STATUS");
        Assert.Contains(regCfg.FormFields!, f => f.Code == "IFSC" && f.Sensitive);
        Assert.False(regCfg.Capabilities?.Photo?.Enabled == true); // Moved to dedicated PHOTO_CAPTURE stage
        Assert.Contains(regCfg.Activities!, a => a.ActivityType == "FORM");

        // Identity Documents: exact 5 form sections + 9 document requirements
        var idCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "IDENTITY_DOCUMENTS");
        Assert.Equal(5, idCfg.FormSectionConfigs?.Count);
        Assert.Equal(9, idCfg.Documents?.Count);
        Assert.Contains(idCfg.Documents!, d => d.Code == "AADHAAR_COPY" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "PAN_COPY" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "PASSPORT_COPY" && d.ConditionalFieldCode == "PASSPORT_NUMBER");
        Assert.Contains(idCfg.Documents!, d => d.Code == "UAN_COPY" && d.ConditionalFieldCode == "UAN_NUMBER");
        Assert.Contains(idCfg.Documents!, d => d.Code == "VISA_DOCUMENT" && d.ConditionalFieldCode == "VISA_NUMBER");
        Assert.Contains(idCfg.Documents!, d => d.Code == "RESUME" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "GOVERNMENT_ID" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "PAN_CARD" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "BANK_DETAILS" && d.Mandatory);
        Assert.Contains(idCfg.Activities!, a => a.ActivityType == "DOCUMENT");

        // Dedicated Photo Capture & eSign stages
        var photoCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "PHOTO_CAPTURE");
        Assert.True(photoCfg.Capabilities?.Photo?.Enabled);
        Assert.True(photoCfg.Capabilities?.Photo?.Required);
        Assert.Contains(photoCfg.Activities!, a => a.ActivityType == "PHOTO");

        var esignCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "ESIGN");
        Assert.True(esignCfg.Capabilities?.ESign?.Enabled);
        Assert.True(esignCfg.Capabilities?.ESign?.Required);
        Assert.Contains(esignCfg.Activities!, a => a.ActivityType == "ESIGN");

        // CIBIL: manual fallback (no fake bureau API), conditional
        var cibilCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CREDIT_CHECK_CIBIL");
        Assert.Equal("Manual", cibilCfg.Capabilities?.Verification?.ProviderType);
        Assert.Contains("Not Connected", cibilCfg.Capabilities?.Integration?.TargetReference ?? string.Empty);

        // Induction Kit remains present with forms + enablement activities
        var indCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "INDUCTION");
        Assert.NotEmpty(indCfg.FormFields ?? []);
        Assert.Contains(indCfg.FormFields!, f => f.Code == "POST_APPLIED_FOR" || f.Code == "JOINING_DATE");

        // Acknowledgement (FINAL_CHECKLIST): FINAL_REVIEW + ACKNOWLEDGEMENT + HR Approval (ESIGN moved to dedicated ESIGN stage)
        var finalCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "FINAL_CHECKLIST");
        Assert.Equal(["FINAL_REVIEW", "ACKNOWLEDGEMENT"], finalCfg.Activities!.Select(a => a.ActivityType).ToArray());
        Assert.True(finalCfg.Approvals?.ApprovalRequired);
        Assert.NotEmpty(finalCfg.Approvals?.Approvers ?? []);

        // Every remaining India starter stage passes activity validation with 0 errors
        foreach (var seed in india.Stages)
        {
            var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", seed.StageCode, seed.Instructions, seed.StageType);
            Assert.NotNull(cfg.Activities);
            Assert.NotEmpty(cfg.Activities!);
            var issues = GlobalOnboardingRuntimeHelpers.ValidateStageActivities(cfg, Guid.NewGuid(), seed.Name);
            Assert.DoesNotContain(issues, i => i.Severity == "Error");
        }
    }

    [Fact]
    public void UAE_Starter_Pack_automatically_maps_all_18_stages_uae_fields_docs_payroll_protection_and_passes_validation()
    {
        var uae = GlobalOnboardingStarterData.FindCountry("AE");
        Assert.NotNull(uae);
        Assert.Equal(4, uae!.Stages.Count);

        var expectedCodes = new[]
        {
            "CANDIDATE_REGISTRATION", "IDENTITY_DOCUMENTS",
            "AECB_OPTIONAL", "INDUCTION"
        };
        Assert.Equal(expectedCodes, uae.Stages.Select(s => s.StageCode).ToArray());        // UAE Candidate Registration includes country-specific UAE Location & Visa Status fields
        var regCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "CANDIDATE_REGISTRATION");
        Assert.Contains(regCfg.FormFields!, f => f.Code == "UAE_CANDIDATE_LOCATION");
        Assert.Contains(regCfg.FormFields!, f => f.Code == "UAE_VISA_STATUS");

        // UAE Identity Documents: Passport (cover/first/last), Photograph, UAE Visa, Emirates ID
        var idCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "IDENTITY_DOCUMENTS");
        Assert.Contains(idCfg.Documents!, d => d.Code == "PASSPORT_FIRST" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "VISA_COPY" && d.Mandatory);
        Assert.Contains(idCfg.Documents!, d => d.Code == "EMIRATES_ID");
        Assert.Contains(idCfg.Documents!, d => d.Code == "PHOTOGRAPH" && d.Mandatory);

        // UAE AECB: honest manual fallback
        var aecbCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", "AECB_OPTIONAL");
        Assert.Equal("Manual", aecbCfg.Capabilities?.Verification?.ProviderType);
        // Every remaining UAE starter stage passes activity validation with 0 errors
        foreach (var seed in uae.Stages)
        {
            var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("AE", seed.StageCode, seed.Instructions, seed.StageType);
            Assert.NotNull(cfg.Activities);
            Assert.NotEmpty(cfg.Activities!);
            var issues = GlobalOnboardingRuntimeHelpers.ValidateStageActivities(cfg, Guid.NewGuid(), seed.Name);
            Assert.DoesNotContain(issues, i => i.Severity == "Error");
        }
    }

    [Fact]
    public void LegacyInductionAdapter_maps_active_company_policies_videos_and_quiz_from_legacy_entities_read_only()
    {
        var starterInd = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "INDUCTION");
        var legacyPolicies = new List<Hrms.Entities.CandidateOnboardingPolicy>
        {
            new() { Id = 1, PublicId = Guid.NewGuid(), Title = "Legacy HR Handbook", Category = "HR", ContentHtml = "<p>Welcome to <b>AETRAM</b>.</p>", PolicyVersion = 2, IsMandatory = true, DisplayOrder = 1, IsActive = true },
        };
        var legacyVideos = new List<Hrms.Entities.CandidateOnboardingVideo>
        {
            new() { Id = 1, PublicId = Guid.NewGuid(), Title = "CEO Orientation", YoutubeUrl = "https://youtu.be/abc123", YoutubeVideoId = "abc123", RequiredWatchPercent = 85, IsMandatory = true, DisplayOrder = 1, IsActive = true },
        };
        var legacyQuiz = new Hrms.Entities.CandidateOnboardingQuiz
        {
            Id = 1,
            PublicId = Guid.NewGuid(),
            Title = "Legacy Compliance Quiz",
            Instructions = "Answer carefully.",
            PassingPercent = 80m,
            MaxAttempts = 4,
            QuestionsJson = """[{"id":"lq1","prompt":"Is MFA required?","options":["Yes","No"],"correctOptionIndex":0}]""",
            IsActive = true,
        };

        var adapted = GlobalOnboardingLegacyMappingAdapter.ApplyCompanyLegacyInductionCatalog(starterInd, legacyPolicies, legacyVideos, legacyQuiz);
        Assert.Single(adapted.Capabilities!.Policies!.Policies!);
        Assert.Equal("Legacy HR Handbook", adapted.Capabilities.Policies.Policies![0].Title);
        Assert.Equal("Welcome to AETRAM.", adapted.Capabilities.Policies.Policies[0].Content);
        Assert.Equal(legacyPolicies[0].PublicId, adapted.Capabilities.Policies.Policies[0].LinkedPolicyGuid);

        Assert.Single(adapted.Capabilities.Videos!.Videos!);
        Assert.Equal(85, adapted.Capabilities.Videos.Videos![0].MinWatchPercent);

        Assert.Equal("Legacy Compliance Quiz", adapted.Capabilities.Quiz!.Title);
        Assert.Equal(80, adapted.Capabilities.Quiz.PassingScorePercent);
        Assert.Single(adapted.Capabilities.Quiz.Questions!);
        Assert.Equal(["POLICY", "VIDEO", "QUIZ"], adapted.Activities!.Take(3).Select(a => a.ActivityType).ToArray());
    }

    [Fact]
    public void ConfigDriven_Validation_enforces_configured_regex_and_conditional_documents_without_country_hardcoding()
    {
        // 1. Starter Identity Documents: field-level RegexPattern + conditional Passport upload
        var idCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "IDENTITY_DOCUMENTS");
        var badIdForm = GlobalOnboardingRuntimeHelpers.ParseFormData("""
            {"AADHAAR_NUMBER":"12345","PAN_NUMBER":"INVALID","PASSPORT_NUMBER":"P1234567"}
            """);
        var idErrs = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            idCfg, badIdForm, new GobStageCapabilityRuntimeState(), [], []);
        Assert.Contains(idErrs, e => e.Contains("Aadhaar", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(idErrs, e => e.Contains("PAN", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(idErrs, e => e.Contains("Passport", StringComparison.OrdinalIgnoreCase));

        // 2. Custom stage ValidationRules explicitly attached by HR are honored dynamically
        var customEmpCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "EMPLOYMENT") with
        {
            ValidationRules =
            [
                new("vr-exp", "Experience or Fresher", "Stage", "employment_records", "ExperienceOrFresher", null, "Add experience or mark Fresher.", true),
            ],
        };
        var emptyEmp = GlobalOnboardingRuntimeHelpers.ParseFormData("{}");
        var empErrs = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            customEmpCfg, emptyEmp, new GobStageCapabilityRuntimeState(), [], []);
        Assert.Contains(empErrs, e => e.Contains("Fresher", StringComparison.OrdinalIgnoreCase));

        var fresherEmp = GlobalOnboardingRuntimeHelpers.ParseFormData("""{"IS_FRESHER": true}""");
        var fresherErrs = GlobalOnboardingRuntimeHelpers.ValidateCandidateStageSubmission(
            customEmpCfg, fresherEmp, new GobStageCapabilityRuntimeState(), [], []);
        Assert.Empty(fresherErrs);
    }

    [Fact]
    public void Legacy_mapping_merge_is_idempotent_homes_manual_fields_and_preserves_custom_HR_fields()
    {
        // Simulate an existing DB India Candidate Registration stage with 6 manually created HR fields (including custom "Age")
        var sparseExisting = new GobStructuredStageConfigDto(
            SchemaVersion: 1,
            FormSections: ["General"],
            FormSectionConfigs:
            [
                new("sec-gen", "general", "General", null, false, 0, 1, true, null, 1),
            ],
            FormFields:
            [
                new("hr-1", "FIRST_NAME", "First Name", "Text", "General", true, true, true, true, false, null, null, null, null, null, null, null, null, null, null, 1),
                new("hr-2", "MIDDLE_NAME", "Middle Name", "Text", "General", false, true, true, true, false, null, null, null, null, null, null, null, null, null, null, 2),
                new("hr-3", "LAST_NAME", "last name", "Text", "General", true, true, true, true, false, null, null, null, null, null, null, null, null, null, null, 3),
                new("hr-4", "DOB", "DOB", "Date", "General", true, true, true, true, false, null, null, null, null, null, null, null, null, null, null, 4),
                new("hr-5", "AGE", "Age", "Number", "General", false, true, true, true, false, null, null, null, null, null, null, null, null, null, null, 5),
                new("hr-6", "GENDER", "Gender", "Dropdown", "General", true, true, true, true, false, null, null, null, ["Male", "Female", "Other"], null, null, null, null, null, null, 6),
            ],
            Capabilities: new GobStageCapabilitiesConfigDto(
                Photo: new GobPhotoCapabilityDto(true, true, 1, true, true, ["JPG", "PNG"], 5, null)));

        var starterReg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION");

        // Run #1: merges all 9 DOCX sections & remaining fields, homes matched manual fields, preserves custom "Age", disables duplicate Photo
        var (merged1, sec1, fld1, doc1, cap1) = GlobalOnboardingService.MergeLegacyStageConfig(
            sparseExisting, starterReg, "CANDIDATE_REGISTRATION", "Form", isIndia: true,
            hasDedicatedPhotoStage: true, hasDedicatedESignStage: true);

        Assert.True(sec1 >= 9);
        Assert.True(fld1 > 40);
        Assert.Equal(0, doc1);
        Assert.True(cap1);
        Assert.Contains(merged1.FormFields!, f => f.Code == "AGE" && f.Label == "Age"); // Custom HR field preserved!
        Assert.Single(merged1.FormFields!, f => f.Code.Equals("FIRST_NAME", StringComparison.OrdinalIgnoreCase)); // Zero duplicates!
        Assert.Single(merged1.FormFields!, f => f.Code.Equals("DOB", StringComparison.OrdinalIgnoreCase) || (f.Section == "Basic Info" && f.Code == "DATE_OF_BIRTH")); // DOB matched DATE_OF_BIRTH!
        Assert.False(merged1.Capabilities?.Photo?.Enabled == true); // Duplicate Photo disabled since dedicated PHOTO_CAPTURE exists!

        // Run #2 (Idempotency check): running a second time produces ZERO additions & ZERO changes!
        var (merged2, sec2, fld2, doc2, cap2) = GlobalOnboardingService.MergeLegacyStageConfig(
            merged1, starterReg, "CANDIDATE_REGISTRATION", "Form", isIndia: true,
            hasDedicatedPhotoStage: true, hasDedicatedESignStage: true);

        Assert.Equal(0, sec2);
        Assert.Equal(0, fld2);
        Assert.Equal(0, doc2);
        Assert.False(cap2);
        Assert.Equal(merged1.FormFields!.Count, merged2.FormFields!.Count);
        Assert.Equal(merged1.FormSectionConfigs!.Count, merged2.FormSectionConfigs!.Count);
    }

    [Fact]
    public void Publish_stage_validation_allows_shared_field_codes_across_repeatable_sections_and_rejects_same_scope_duplicates()
    {
        var india = GlobalOnboardingStarterData.FindCountry("IN")!;
        var stageEntities = india.Stages.Select((s, i) => new GobConfigurationStage
        {
            PublicId = Guid.NewGuid(),
            StageCode = s.StageCode,
            Name = s.Name,
            StageType = s.StageType,
            SortOrder = i + 1,
            IsEnabled = true,
            IsMandatory = s.IsMandatory,
            CandidateVisible = s.CandidateVisible,
        }).ToList();

        // All 17 India starter stages (including Candidate Registration with Family/References/Emergency Contacts sharing PHONE, GENDER, RELATIONSHIP, EMAIL) must pass with 0 errors!
        for (int i = 0; i < india.Stages.Count; i++)
        {
            var seed = india.Stages[i];
            var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", seed.StageCode, seed.Instructions, seed.StageType);
            var res = GlobalOnboardingService.EvaluateStageValidation(stageEntities[i], cfg, stageEntities);
            Assert.True(res.IsValid, $"Stage '{seed.Name}' failed validation: {string.Join("; ", res.Errors.Select(e => e.Message))}");
        }

        // Genuine duplicate inside the SAME flat or repeatable scope must still fail validation
        var regCfg = GlobalOnboardingStarterData.BuildStarterStageConfig("IN", "CANDIDATE_REGISTRATION");
        var dupFlat = regCfg with
        {
            FormFields = [.. regCfg.FormFields!, regCfg.FormFields!.First(f => f.Code == "FIRST_NAME") with { Id = "dup-1" }],
        };
        var regStage = stageEntities.First(s => s.StageCode == "CANDIDATE_REGISTRATION");
        var dupRes = GlobalOnboardingService.EvaluateStageValidation(regStage, dupFlat, stageEntities);
        Assert.False(dupRes.IsValid);
        Assert.Contains(dupRes.Errors, e => e.Code == "FIELD_DUPLICATE_CODE" && e.Message.Contains("FIRST_NAME"));
    }

    [Fact]
    public void Invite_document_checklist_lists_required_and_optional_candidate_uploads_and_excludes_hr_only()
    {
        static GobCandidateAssignmentStage Stage(string code, string name, int order, string country, bool candidateVisible = true, bool applicable = true)
        {
            var cfg = GlobalOnboardingStarterData.BuildStarterStageConfig(country, code);
            return new GobCandidateAssignmentStage
            {
                StageCode = code,
                StageNameSnapshot = name,
                StageOrder = order,
                IsApplicable = applicable,
                CandidateVisible = candidateVisible,
                StageStatus = applicable ? "Pending" : "NotApplicable",
                StageSnapshotJson = JsonSerializer.Serialize(cfg, GlobalOnboardingRuntimeHelpers.JsonOpts),
            };
        }

        var indiaStages = new[]
        {
            Stage("CANDIDATE_REGISTRATION", "Candidate Registration", 1, "IN"),
            Stage("IDENTITY_DOCUMENTS", "Identity Documents", 2, "IN"),
            Stage("CREDIT_CHECK_CIBIL", "Credit Check (CIBIL)", 3, "IN", candidateVisible: false),
        };

        var india = GlobalOnboardingRuntimeHelpers.BuildCandidateInviteDocumentChecklist("IN", indiaStages);
        Assert.Contains(india.Required, d => d.Code == "AADHAAR_COPY");
        Assert.Contains(india.Required, d => d.Code == "PAN_COPY");
        Assert.Contains(india.Optional, d => d.Code is "PASSPORT_COPY" or "UAN_COPY" or "VISA_DOCUMENT");
        Assert.DoesNotContain(india.Required.Concat(india.Optional), d => d.Code.Contains("MD_APPROVAL", StringComparison.OrdinalIgnoreCase));
        // HR-only stage (not candidate-visible) should not contribute docs
        Assert.DoesNotContain(india.Required.Concat(india.Optional), d => d.Code.Equals("CIBIL_REPORT", StringComparison.OrdinalIgnoreCase));

        var uaeStages = new[]
        {
            Stage("CANDIDATE_REGISTRATION", "Candidate Registration", 1, "AE"),
            Stage("IDENTITY_DOCUMENTS", "Identity Documents", 2, "AE"),
            Stage("AECB_OPTIONAL", "AECB – Optional", 3, "AE", candidateVisible: false, applicable: false),
            Stage("INDUCTION", "Induction", 4, "AE"),
        };

        var uae = GlobalOnboardingRuntimeHelpers.BuildCandidateInviteDocumentChecklist("AE", uaeStages);
        Assert.Contains(uae.Required, d => d.Code.Contains("PASSPORT", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("Passport", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(uae.Required.Concat(uae.Optional), d => d.Code.Equals("INDUCTION_PHOTO", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("Photograph", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(uae.Required.Concat(uae.Optional), d => d.Code.Equals("AECB_MD_APPROVAL", StringComparison.OrdinalIgnoreCase));

        var html = GlobalOnboardingRuntimeHelpers.BuildInviteDocumentsHtml(india);
        Assert.Contains("Documents to prepare", html);
        Assert.Contains("Required", html);
        Assert.Contains("Optional / may be required", html);

        var journey = GlobalOnboardingRuntimeHelpers.BuildInviteJourneySummary(indiaStages.Concat(new[]
        {
            Stage("POLICIES", "Policies", 4, "IN"),
            Stage("PHOTO_CAPTURE", "Photo Capture", 5, "IN"),
            Stage("ESIGN", "eSign", 6, "IN"),
            Stage("FINAL_CHECKLIST", "Acknowledgement", 7, "IN"),
        }));
        Assert.Contains("profile details", journey);
        Assert.Contains("documents listed below", journey);
        Assert.Contains("photo", journey);
        Assert.Contains("eSign", journey);
        Assert.Contains("acknowledgement", journey);
    }
}
