#nullable enable
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Hrms.Payroll.Tests.GlobalTax;

/// <summary>
/// Phase F HTTP integration tests for Global Tax workspace.
/// Exercises routing, auth, controllers, and persistence against LocalDB (non-production).
/// Does not activate Global Tax payroll or touch India TDS V1 formulas.
/// </summary>
public sealed class GlobalTaxWorkspaceHttpIntegrationTests : IClassFixture<GlobalTaxWorkspaceWebAppFactory>
{
    readonly GlobalTaxWorkspaceWebAppFactory _factory;
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    // Synthetic ids — avoid colliding with real maker-checker users when possible.
    const long AdminUserId = 910001;
    const long MakerUserId = 910002;
    const long CheckerUserId = 910003;
    const long CompanyId = 1;

    public GlobalTaxWorkspaceHttpIntegrationTests(GlobalTaxWorkspaceWebAppFactory factory) => _factory = factory;

    [Fact]
    public async Task Unauthenticated_request_is_rejected()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/payroll/global-tax/workspace/screens");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Screens_endpoint_returns_configuration_and_setup_keys()
    {
        var client = _factory.CreateAuthenticatedClient(AdminUserId, CompanyId, isAdmin: true);
        var response = await client.GetAsync("/api/v1/payroll/global-tax/workspace/screens");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("CountryRules", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("TaxBandsRates", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("VersionAudit", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_forces_Draft_and_rejects_client_Published_IsSystem()
    {
        var client = _factory.CreateAuthenticatedClient(AdminUserId, CompanyId, isAdmin: true);
        var payload = new
        {
            screenKey = "CountryRules",
            name = $"PhaseF HTTP {Guid.NewGuid():N}",
            code = $"PF_{Guid.NewGuid():N}"[..16],
            countryCode = "IND",
            taxSystemCode = "SALARY_TDS",
            templateCode = "HTTP_TPL",
            status = "Published",
            isSystem = true,
            effectiveFrom = "2026-04-01",
            effectiveTo = "2027-03-31",
            payload = new
            {
                taxAuthority = "Test Authority",
                currencyCode = "INR",
                fiscalYearType = "FY",
                jurisdiction = "National"
            }
        };

        var response = await client.PostAsJsonAsync("/api/v1/payroll/global-tax/workspace/records", payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data");
        Assert.Equal("Draft", data.GetProperty("status").GetString());
        Assert.False(data.GetProperty("isSystem").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("contentHash").GetString()));
    }

    [Fact]
    public async Task Approve_without_checker_permission_returns_403()
    {
        // Elevated (not ESS) but not HR/Payroll admin and no Payroll.Approve grants from DB for synthetic user.
        var maker = _factory.CreateAuthenticatedClient(MakerUserId, CompanyId, isAdmin: false, role: "Department Head");
        var createVersion = new
        {
            countryCode = "IND",
            templateCode = "HTTP_TPL",
            versionNumber = $"v-http-{Guid.NewGuid():N}"[..20],
            taxYear = "FY-2026-27-TEST",
            effectiveFrom = "2026-04-01",
            effectiveTo = "2027-03-31",
            changeSummary = "Phase F HTTP maker draft"
        };
        var created = await maker.PostAsJsonAsync("/api/v1/payroll/global-tax/workspace/versions", createVersion);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using var createdDoc = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var versionId = createdDoc.RootElement.GetProperty("data").GetProperty("publicId").GetGuid();

        var submit = await maker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/submit", new { reason = (string?)null });
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);

        // Controller must 403 before service for privileged approve.
        var approve = await maker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/approve", new { reason = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, approve.StatusCode);
    }

    [Fact]
    public async Task Workflow_publish_creates_immutable_snapshot()
    {
        var maker = _factory.CreateAuthenticatedClient(MakerUserId, CompanyId, isAdmin: true);
        var checker = _factory.CreateAuthenticatedClient(CheckerUserId, CompanyId, isAdmin: true);

        var tpl = $"HTTP_SNAP_{Guid.NewGuid():N}"[..18];
        var cfg = new
        {
            screenKey = "CountryRules",
            name = $"Snap cfg {Guid.NewGuid():N}",
            code = $"SC_{Guid.NewGuid():N}"[..14],
            countryCode = "IND",
            taxSystemCode = "SALARY_TDS",
            templateCode = tpl,
            status = "Draft",
            isSystem = false,
            effectiveFrom = "2026-04-01",
            effectiveTo = "2027-03-31",
            payload = new
            {
                taxAuthority = "CBDT-TEST",
                currencyCode = "INR",
                fiscalYearType = "FY",
                jurisdiction = "National"
            }
        };
        var cfgResp = await maker.PostAsJsonAsync("/api/v1/payroll/global-tax/workspace/records", cfg);
        Assert.Equal(HttpStatusCode.OK, cfgResp.StatusCode);

        var versionBody = new
        {
            countryCode = "IND",
            templateCode = tpl,
            versionNumber = $"v-snap-{Guid.NewGuid():N}"[..20],
            taxYear = "FY-2026-27-TEST",
            effectiveFrom = "2026-04-01",
            effectiveTo = "2027-03-31",
            changeSummary = "Phase F snapshot publish"
        };
        var verResp = await maker.PostAsJsonAsync("/api/v1/payroll/global-tax/workspace/versions", versionBody);
        Assert.Equal(HttpStatusCode.OK, verResp.StatusCode);
        using var verDoc = JsonDocument.Parse(await verResp.Content.ReadAsStringAsync());
        var versionId = verDoc.RootElement.GetProperty("data").GetProperty("publicId").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await maker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/submit", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await checker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/approve", new { })).StatusCode);
        var publish = await checker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/publish", new { });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        using var pubDoc = JsonDocument.Parse(await publish.Content.ReadAsStringAsync());
        var pubData = pubDoc.RootElement.GetProperty("data");
        Assert.Equal("Published", pubData.GetProperty("status").GetString());
        Assert.True(pubData.TryGetProperty("snapshotPublicId", out var snapIdEl));
        Assert.NotEqual(Guid.Empty, snapIdEl.GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(pubData.GetProperty("snapshotHash").GetString()));

        var snap = await checker.GetAsync($"/api/v1/payroll/global-tax/workspace/versions/{versionId}/snapshot");
        Assert.Equal(HttpStatusCode.OK, snap.StatusCode);
        var snapBody = await snap.Content.ReadAsStringAsync();
        Assert.Contains("bundleHash", snapBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("aetram.tax.published-config.v1", snapBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reject_without_reason_fails_validation()
    {
        var maker = _factory.CreateAuthenticatedClient(MakerUserId, CompanyId, isAdmin: true);
        var checker = _factory.CreateAuthenticatedClient(CheckerUserId, CompanyId, isAdmin: true);
        var versionBody = new
        {
            countryCode = "IND",
            templateCode = "HTTP_TPL",
            versionNumber = $"v-rej-{Guid.NewGuid():N}"[..20],
            taxYear = "FY-2026-27-TEST"
        };
        var verResp = await maker.PostAsJsonAsync("/api/v1/payroll/global-tax/workspace/versions", versionBody);
        var versionId = JsonDocument.Parse(await verResp.Content.ReadAsStringAsync())
            .RootElement.GetProperty("data").GetProperty("publicId").GetGuid();
        await maker.PostAsJsonAsync($"/api/v1/payroll/global-tax/workspace/versions/{versionId}/submit", new { });

        var reject = await checker.PostAsJsonAsync(
            $"/api/v1/payroll/global-tax/workspace/versions/{versionId}/reject", new { reason = "" });
        Assert.False(reject.IsSuccessStatusCode);
    }
}
