#nullable enable
using Hrms.Controllers.Base;
using Hrms.Models.Recruitment;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Recruitment;

[Authorize]
[Route("api/v{version:apiVersion}/me/careers")]
public sealed class MyInternalCareersController(IInternalCareersService careers) : ApiControllerBase
{
    [HttpGet("count")]
    public async Task<IActionResult> Count(CancellationToken cancellationToken) =>
        OkData(await careers.OpportunityCountAsync(cancellationToken));

    [HttpGet("filters")]
    public async Task<IActionResult> Filters(CancellationToken cancellationToken) =>
        OkData(await careers.FilterOptionsAsync(cancellationToken));

    [HttpGet("opportunities")]
    public async Task<IActionResult> Opportunities(
        [FromQuery] string? search,
        [FromQuery] string? department,
        [FromQuery] string? location,
        [FromQuery] string? workMode,
        [FromQuery] string? employmentType,
        [FromQuery] string? experience,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        OkData(await careers.OpportunitiesAsync(
            search, department, location, workMode, employmentType, experience, page, pageSize, cancellationToken));

    [HttpGet("opportunities/{id:guid}")]
    public async Task<IActionResult> Opportunity(Guid id, CancellationToken cancellationToken) =>
        OkData(await careers.OpportunityAsync(id, cancellationToken));

    [HttpGet("bookmarks")]
    public async Task<IActionResult> Bookmarks(CancellationToken cancellationToken) =>
        OkData(await careers.BookmarksAsync(cancellationToken));

    [HttpPost("bookmarks/{id:guid}")]
    public async Task<IActionResult> AddBookmark(Guid id, CancellationToken cancellationToken)
    {
        await careers.AddBookmarkAsync(id, cancellationToken);
        return OkData(true, "Opportunity bookmarked.");
    }

    [HttpDelete("bookmarks/{id:guid}")]
    public async Task<IActionResult> RemoveBookmark(Guid id, CancellationToken cancellationToken)
    {
        await careers.RemoveBookmarkAsync(id, cancellationToken);
        return OkData(true, "Bookmark removed.");
    }

    [HttpPost("apply")]
    public async Task<IActionResult> Apply([FromBody] InternalApplyRequest dto, CancellationToken cancellationToken) =>
        OkData(await careers.ApplyAsync(dto, cancellationToken), "Application submitted.");

    [HttpPost("refer")]
    public async Task<IActionResult> Refer([FromBody] InternalReferRequest dto, CancellationToken cancellationToken) =>
        OkData(await careers.ReferAsync(dto, cancellationToken), "Referral submitted.");

    [HttpGet("applications")]
    public async Task<IActionResult> Applications(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        OkData(await careers.MyApplicationsPageAsync(search, category, page, pageSize, cancellationToken));

    [HttpGet("applications/summary")]
    public async Task<IActionResult> ApplicationsSummary(CancellationToken cancellationToken) =>
        OkData(await careers.MyApplicationsSummaryAsync(cancellationToken));

    [HttpGet("applications/{id:guid}")]
    public async Task<IActionResult> Application(Guid id, CancellationToken cancellationToken) =>
        OkData(await careers.MyApplicationAsync(id, cancellationToken));

    [HttpGet("applications/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> DownloadDocument(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        var file = await careers.DownloadMyApplicationDocumentAsync(id, documentId, cancellationToken);
        return File(file.Stream, file.ContentType, file.FileName);
    }

    [HttpPost("applications/{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken) =>
        OkData(await careers.WithdrawApplicationAsync(id, cancellationToken), "Application withdrawn.");

    [HttpGet("referrals")]
    public async Task<IActionResult> Referrals(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        OkData(await careers.MyReferralsPageAsync(search, page, pageSize, cancellationToken));

    [HttpGet("referrals/{id:guid}")]
    public async Task<IActionResult> Referral(Guid id, CancellationToken cancellationToken) =>
        OkData(await careers.MyReferralAsync(id, cancellationToken));

    [HttpGet("referrals/{id:guid}/documents/{documentId:guid}/download")]
    public async Task<IActionResult> DownloadReferralDocument(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        var file = await careers.DownloadMyReferralDocumentAsync(id, documentId, cancellationToken);
        return File(file.Stream, file.ContentType, file.FileName);
    }
}
