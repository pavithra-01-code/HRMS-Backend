using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Offboarding;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Offboarding;

public sealed class ExitFeedbackFormService(
    HrmsDbContext db,
    ICurrentUserService currentUser) : IExitFeedbackFormService
{
    long CompanyId => currentUser.CompanyId
        ?? throw new ProfileRuleException("Company context is required to manage exit feedback forms.");

    public async Task<PagedResult<ExitFeedbackFormListItemDto>> ListAsync(
        ExitFeedbackFormFilterRequest request,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var page = Math.Max(1, request.PageNumber);
        var size = Math.Clamp(request.PageSize <= 0 ? 20 : request.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim();
        var status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        var query = db.ExitFeedbackForms.AsNoTracking()
            .Where(item => item.CompanyId == CompanyId && !item.IsDeleted);
        if (status is not null)
            query = query.Where(item => item.Status == status);
        if (search is not null)
            query = query.Where(item => item.Name.Contains(search) || (item.Description != null && item.Description.Contains(search)));

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.ModifiedDate ?? item.CreatedDate)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(item => new
            {
                item.PublicId,
                item.Name,
                item.Description,
                item.Status,
                item.CreatedDate,
                item.ModifiedDate,
                item.LatestPublishedVersionId,
                item.ActiveDraftVersionId
            })
            .ToListAsync(cancellationToken);

        var versionIds = rows
            .SelectMany(item => new long?[] { item.LatestPublishedVersionId, item.ActiveDraftVersionId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var versions = versionIds.Count == 0
            ? new Dictionary<long, int>()
            : await db.ExitFeedbackFormVersions.AsNoTracking()
                .Where(item => versionIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.VersionNumber, cancellationToken);

        var items = rows.Select(item => new ExitFeedbackFormListItemDto(
            item.PublicId,
            item.Name,
            item.Description,
            item.Status,
            item.LatestPublishedVersionId is long pub && versions.TryGetValue(pub, out var pv) ? pv : null,
            item.ActiveDraftVersionId is long draft && versions.TryGetValue(draft, out var dv) ? dv : null,
            item.CreatedDate,
            item.ModifiedDate)).ToList();

        return PagedResult<ExitFeedbackFormListItemDto>.Create(items, total, page, size);
    }

    public async Task<ExitFeedbackFormDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireManager();
        var form = await RequireFormAsync(id, cancellationToken);
        return await MapDetailAsync(form, cancellationToken);
    }

    public async Task<ExitFeedbackFormVersionDetailDto> GetVersionAsync(
        Guid formId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        RequireManager();
        var form = await RequireFormAsync(formId, cancellationToken);
        var version = await db.ExitFeedbackFormVersions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.PublicId == versionId && item.FormId == form.Id && item.CompanyId == CompanyId && !item.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Form version was not found.");
        var questions = await LoadQuestionsAsync(version.Id, cancellationToken);
        return MapVersion(version, questions);
    }

    public async Task<ExitFeedbackFormDetailDto> CreateAsync(
        UpsertExitFeedbackFormDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();
        ExitFeedbackFormRules.ValidateDraftPayload(dto);

        var form = new ExitFeedbackForm
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            Name = dto.Name.Trim(),
            Description = Trim(dto.Description, 1000),
            Status = ExitFeedbackFormRules.StatusDraft,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.ExitFeedbackForms.Add(form);
        await db.SaveChangesAsync(cancellationToken);

        var version = new ExitFeedbackFormVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            FormId = form.Id,
            VersionNumber = 1,
            Status = ExitFeedbackFormRules.StatusDraft,
            Name = form.Name,
            Description = form.Description,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.ExitFeedbackFormVersions.Add(version);
        await db.SaveChangesAsync(cancellationToken);

        ReplaceQuestions(version, dto.Questions);
        form.ActiveDraftVersionId = version.Id;
        form.ModifiedDate = DateTime.UtcNow;
        form.ModifiedBy = currentUser.UserId;
        await AddHistoryAsync(form, version.Id, "FormCreated", null, ExitFeedbackFormRules.StatusDraft, "Exit feedback form draft created.", cancellationToken);
        return await MapDetailAsync(form, cancellationToken);
    }

    public async Task<ExitFeedbackFormDetailDto> UpdateDraftAsync(
        Guid id,
        UpsertExitFeedbackFormDto dto,
        CancellationToken cancellationToken)
    {
        RequireManager();
        ExitFeedbackFormRules.ValidateDraftPayload(dto);
        var form = await RequireFormAsync(id, cancellationToken);
        var draft = await RequireActiveDraftAsync(form, cancellationToken);

        form.Name = dto.Name.Trim();
        form.Description = Trim(dto.Description, 1000);
        form.ModifiedDate = DateTime.UtcNow;
        form.ModifiedBy = currentUser.UserId;

        draft.Name = form.Name;
        draft.Description = form.Description;
        draft.ModifiedDate = DateTime.UtcNow;
        draft.ModifiedBy = currentUser.UserId;

        var existing = await db.ExitFeedbackFormQuestions
            .Where(item => item.VersionId == draft.Id && !item.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var question in existing)
        {
            question.IsDeleted = true;
            question.DeletedDate = DateTime.UtcNow;
            question.DeletedBy = currentUser.UserId;
        }
        ReplaceQuestions(draft, dto.Questions);
        await AddHistoryAsync(form, draft.Id, "DraftUpdated", ExitFeedbackFormRules.StatusDraft, ExitFeedbackFormRules.StatusDraft, "Draft updated.", cancellationToken);
        return await MapDetailAsync(form, cancellationToken);
    }

    public async Task<ExitFeedbackFormVersionDetailDto> PreviewDraftAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireManager();
        var form = await RequireFormAsync(id, cancellationToken);
        var draft = await RequireActiveDraftAsync(form, cancellationToken);
        var questions = await LoadQuestionsAsync(draft.Id, cancellationToken);
        return MapVersion(draft, questions);
    }

    public async Task<ExitFeedbackFormDetailDto> PublishAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireManager();
        var form = await RequireFormAsync(id, cancellationToken);
        var draft = await RequireActiveDraftAsync(form, cancellationToken);
        var questions = await db.ExitFeedbackFormQuestions
            .Where(item => item.VersionId == draft.Id && !item.IsDeleted)
            .OrderBy(item => item.DisplayOrder)
            .ToListAsync(cancellationToken);
        if (questions.Count == 0)
            throw new ProfileRuleException("Cannot publish a form with no questions.");

        foreach (var question in questions)
        {
            ExitFeedbackFormRules.ValidateQuestion(
                question.QuestionType,
                question.QuestionText,
                ExitFeedbackFormRules.DeserializeOptions(question.OptionsJson),
                question.RatingMin,
                question.RatingMax);
        }

        var from = draft.Status;
        draft.Status = ExitFeedbackFormRules.StatusPublished;
        draft.PublishedDate = DateTime.UtcNow;
        draft.PublishedByUserId = currentUser.UserId;
        draft.ModifiedDate = DateTime.UtcNow;
        draft.ModifiedBy = currentUser.UserId;

        form.Status = ExitFeedbackFormRules.StatusPublished;
        form.LatestPublishedVersionId = draft.Id;
        form.ActiveDraftVersionId = null;
        form.ModifiedDate = DateTime.UtcNow;
        form.ModifiedBy = currentUser.UserId;

        await AddHistoryAsync(form, draft.Id, "FormPublished", from, ExitFeedbackFormRules.StatusPublished,
            $"Published version {draft.VersionNumber}.", cancellationToken);
        return await MapDetailAsync(form, cancellationToken);
    }

    public async Task<ExitFeedbackFormDetailDto> CreateDraftFromPublishedAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireManager();
        var form = await RequireFormAsync(id, cancellationToken);
        if (form.ActiveDraftVersionId is not null)
            throw new ProfileRuleException("A draft already exists. Edit the draft instead of creating another.");
        if (form.LatestPublishedVersionId is null)
            throw new ProfileRuleException("Publish a version before creating a new draft from published.");

        var published = await db.ExitFeedbackFormVersions
            .FirstOrDefaultAsync(
                item => item.Id == form.LatestPublishedVersionId && item.FormId == form.Id && !item.IsDeleted,
                cancellationToken)
            ?? throw new ProfileRuleException("Latest published version was not found.");
        if (published.Status != ExitFeedbackFormRules.StatusPublished)
            throw new ProfileRuleException("Source version is not published.");

        var nextNumber = await db.ExitFeedbackFormVersions
            .Where(item => item.FormId == form.Id && !item.IsDeleted)
            .MaxAsync(item => (int?)item.VersionNumber, cancellationToken) ?? 0;

        var draft = new ExitFeedbackFormVersion
        {
            PublicId = Guid.NewGuid(),
            CompanyId = CompanyId,
            FormId = form.Id,
            VersionNumber = nextNumber + 1,
            Status = ExitFeedbackFormRules.StatusDraft,
            Name = published.Name,
            Description = published.Description,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.ExitFeedbackFormVersions.Add(draft);
        await db.SaveChangesAsync(cancellationToken);

        var sourceQuestions = await db.ExitFeedbackFormQuestions.AsNoTracking()
            .Where(item => item.VersionId == published.Id && !item.IsDeleted)
            .OrderBy(item => item.DisplayOrder)
            .ToListAsync(cancellationToken);
        foreach (var source in sourceQuestions)
        {
            db.ExitFeedbackFormQuestions.Add(new ExitFeedbackFormQuestion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                VersionId = draft.Id,
                QuestionKey = source.QuestionKey,
                QuestionType = source.QuestionType,
                QuestionText = source.QuestionText,
                IsRequired = source.IsRequired,
                DisplayOrder = source.DisplayOrder,
                OptionsJson = source.OptionsJson,
                RatingMin = source.RatingMin,
                RatingMax = source.RatingMax,
                RatingMinLabel = source.RatingMinLabel,
                RatingMaxLabel = source.RatingMaxLabel,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }

        form.ActiveDraftVersionId = draft.Id;
        form.Status = ExitFeedbackFormRules.StatusDraft;
        form.Name = draft.Name;
        form.Description = draft.Description;
        form.ModifiedDate = DateTime.UtcNow;
        form.ModifiedBy = currentUser.UserId;
        await AddHistoryAsync(form, draft.Id, "DraftCreatedFromPublished", ExitFeedbackFormRules.StatusPublished,
            ExitFeedbackFormRules.StatusDraft, $"Draft version {draft.VersionNumber} created from published version {published.VersionNumber}.", cancellationToken);
        return await MapDetailAsync(form, cancellationToken);
    }

    void RequireManager() =>
        ExitFeedbackFormRules.EnsureAuthorizedManager(currentUser.IsSystemAdmin, currentUser.Permissions, currentUser.Roles);

    async Task<ExitFeedbackForm> RequireFormAsync(Guid id, CancellationToken cancellationToken)
    {
        var form = await db.ExitFeedbackForms
            .FirstOrDefaultAsync(item => item.PublicId == id && item.CompanyId == CompanyId && !item.IsDeleted, cancellationToken);
        return form ?? throw new KeyNotFoundException("Exit feedback form was not found.");
    }

    async Task<ExitFeedbackFormVersion> RequireActiveDraftAsync(ExitFeedbackForm form, CancellationToken cancellationToken)
    {
        if (form.ActiveDraftVersionId is null)
            throw new ProfileRuleException("No editable draft exists. Create a new draft from the published form.");
        var draft = await db.ExitFeedbackFormVersions
            .FirstOrDefaultAsync(
                item => item.Id == form.ActiveDraftVersionId && item.FormId == form.Id && !item.IsDeleted,
                cancellationToken)
            ?? throw new ProfileRuleException("Active draft version was not found.");
        if (draft.Status != ExitFeedbackFormRules.StatusDraft)
            throw new ProfileRuleException("Published versions are immutable. Create a new draft to edit.");
        return draft;
    }

    void ReplaceQuestions(ExitFeedbackFormVersion version, IReadOnlyList<ExitFeedbackFormQuestionUpsertDto> questions)
    {
        var order = 0;
        foreach (var question in questions.OrderBy(item => item.DisplayOrder))
        {
            var type = ExitFeedbackFormRules.NormalizeQuestionType(question.QuestionType);
            ExitFeedbackFormRules.ValidateQuestion(
                type,
                question.QuestionText,
                question.Options,
                question.RatingMin,
                question.RatingMax);
            db.ExitFeedbackFormQuestions.Add(new ExitFeedbackFormQuestion
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                VersionId = version.Id,
                QuestionKey = question.QuestionKey is Guid key && key != Guid.Empty ? key : Guid.NewGuid(),
                QuestionType = type,
                QuestionText = question.QuestionText.Trim(),
                IsRequired = question.IsRequired,
                DisplayOrder = order++,
                OptionsJson = ExitFeedbackFormRules.IsChoiceType(type)
                    ? ExitFeedbackFormRules.SerializeOptions(question.Options)
                    : null,
                RatingMin = ExitFeedbackFormRules.IsRatingType(type) ? question.RatingMin ?? 1 : null,
                RatingMax = ExitFeedbackFormRules.IsRatingType(type) ? question.RatingMax ?? 5 : null,
                RatingMinLabel = ExitFeedbackFormRules.IsRatingType(type) ? Trim(question.RatingMinLabel, 100) : null,
                RatingMaxLabel = ExitFeedbackFormRules.IsRatingType(type) ? Trim(question.RatingMaxLabel, 100) : null,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
    }

    async Task AddHistoryAsync(
        ExitFeedbackForm form,
        long? versionId,
        string action,
        string? from,
        string? to,
        string remarks,
        CancellationToken cancellationToken)
    {
        db.ExitFeedbackFormHistories.Add(new ExitFeedbackFormHistory
        {
            CompanyId = CompanyId,
            FormId = form.Id,
            VersionId = versionId,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Remarks = remarks,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task<ExitFeedbackFormDetailDto> MapDetailAsync(ExitFeedbackForm form, CancellationToken cancellationToken)
    {
        var versions = await db.ExitFeedbackFormVersions.AsNoTracking()
            .Where(item => item.FormId == form.Id && !item.IsDeleted)
            .OrderByDescending(item => item.VersionNumber)
            .ToListAsync(cancellationToken);
        var history = await db.ExitFeedbackFormHistories.AsNoTracking()
            .Where(item => item.FormId == form.Id)
            .OrderByDescending(item => item.CreatedDate)
            .Take(50)
            .Select(item => new ExitFeedbackFormHistoryDto(
                item.Id, item.Action, item.FromStatus, item.ToStatus, item.Remarks, item.CreatedDate))
            .ToListAsync(cancellationToken);

        ExitFeedbackFormVersionDetailDto? draftDto = null;
        ExitFeedbackFormVersionDetailDto? publishedDto = null;
        if (form.ActiveDraftVersionId is long draftId)
        {
            var draft = versions.FirstOrDefault(item => item.Id == draftId);
            if (draft is not null)
                draftDto = MapVersion(draft, await LoadQuestionsAsync(draft.Id, cancellationToken));
        }
        if (form.LatestPublishedVersionId is long publishedId)
        {
            var published = versions.FirstOrDefault(item => item.Id == publishedId);
            if (published is not null)
                publishedDto = MapVersion(published, await LoadQuestionsAsync(published.Id, cancellationToken));
        }

        return new ExitFeedbackFormDetailDto(
            form.PublicId,
            form.Name,
            form.Description,
            form.Status,
            draftDto,
            publishedDto,
            versions.Select(item => new ExitFeedbackFormVersionSummaryDto(
                item.PublicId, item.VersionNumber, item.Status, item.Name, item.PublishedDate, item.CreatedDate)).ToList(),
            history);
    }

    async Task<IReadOnlyList<ExitFeedbackFormQuestion>> LoadQuestionsAsync(long versionId, CancellationToken cancellationToken) =>
        await db.ExitFeedbackFormQuestions.AsNoTracking()
            .Where(item => item.VersionId == versionId && !item.IsDeleted)
            .OrderBy(item => item.DisplayOrder)
            .ToListAsync(cancellationToken);

    static ExitFeedbackFormVersionDetailDto MapVersion(
        ExitFeedbackFormVersion version,
        IReadOnlyList<ExitFeedbackFormQuestion> questions) =>
        new(
            version.PublicId,
            version.VersionNumber,
            version.Status,
            version.Name,
            version.Description,
            version.PublishedDate,
            questions.Select(item => new ExitFeedbackFormQuestionDto(
                item.PublicId,
                item.QuestionKey,
                item.QuestionType,
                item.QuestionText,
                item.IsRequired,
                item.DisplayOrder,
                ExitFeedbackFormRules.DeserializeOptions(item.OptionsJson),
                item.RatingMin,
                item.RatingMax,
                item.RatingMinLabel,
                item.RatingMaxLabel)).ToList());

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }
}
