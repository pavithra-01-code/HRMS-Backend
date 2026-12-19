#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Hrms.Payroll.Tests.GlobalTax;

/// <summary>
/// Phase F HTTP integration host. Uses LocalDB via appsettings; never targets production.
/// Test auth scheme only — does not weaken production JWT.
/// </summary>
public sealed class GlobalTaxWorkspaceWebAppFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = GlobalTaxTestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = GlobalTaxTestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, GlobalTaxTestAuthHandler>(
                    GlobalTaxTestAuthHandler.SchemeName, _ => { });

            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder(
                        GlobalTaxTestAuthHandler.SchemeName,
                        JwtBearerDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .Build();

                options.AddPolicy(GlobalTaxWorkspaceSecurity.PolicyName, policy =>
                    policy.RequireAuthenticatedUser());
            });
        });
    }

    public HttpClient CreateAuthenticatedClient(long userId, long companyId, bool isAdmin, string? role = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var mode = isAdmin ? "admin" : "user";
        var value = role is null ? $"{userId}:{companyId}:{mode}" : $"{userId}:{companyId}:{mode}:{role}";
        client.DefaultRequestHeaders.Add(GlobalTaxTestAuthHandler.HeaderName, value);
        return client;
    }
}
