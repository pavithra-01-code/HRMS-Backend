using Hrms.Platform.Middleware;
using Hrms.Registries;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(
    $"appsettings.{builder.Environment.EnvironmentName}.local.json",
    optional: true,
    reloadOnChange: true);

builder.Services.AddHrmsServices(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    var active = app.Configuration["ConnectionStrings:Active"] ?? "DefaultConnection";
    var cs = app.Configuration.GetConnectionString(active)
        ?? app.Configuration.GetConnectionString("DefaultConnection")
        ?? string.Empty;
    // Log only server/database — never credentials.
    try
    {
        var builderCs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(cs);
        app.Logger.LogInformation(
            "DB active={Active} server={Server} database={Database}",
            active,
            builderCs.DataSource,
            builderCs.InitialCatalog);
    }
    catch
    {
        app.Logger.LogInformation("DB active={Active}", active);
    }
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Hrms.Api v1");
    });
}

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<CurrentUserMiddleware>();
app.UseAuthorization();
app.UseMiddleware<SelfServiceAccessMiddleware>();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

public partial class Program;
