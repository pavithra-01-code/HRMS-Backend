using System.Text;
using System.Text.Json;
using Hrms.Constant.Options;
using Hrms.Options;
using Hrms.DBContext;
using Hrms.DBContext.Interceptors;
using Hrms.Models.Administration;
using Hrms.Services.Implementation;
using Hrms.Services.Implementation.Administration;
using Hrms.Services.Implementation.Attendance;
using Hrms.Services.Implementation.Leave;
using Hrms.Services.Implementation.Organization;
using Hrms.Services.Implementation.Time;
using Hrms.Services.Implementation.Access;
using Hrms.Services.Implementation.Growth;
using Hrms.Services.Implementation.SystemDesk;
using Hrms.Services.Implementation.Payroll;
using Hrms.Services.Implementation.Payroll.CompanyLoan;
using Hrms.Services.Implementation.Payroll.CountryPacks;
using Hrms.Services.Implementation.Induction;
using Hrms.Services.Implementation.TimeOperations;
using Hrms.Services.Implementation.Assets;
using Hrms.Services.Implementation.Workplace;
using Hrms.Services.Implementation.Team;
using Hrms.Services.Implementation.Dashboard;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Implementation.Offboarding;
using Hrms.Services.Implementation.CandidateOnboarding;
using Hrms.Services.Implementation.FeaturePack;
using Hrms.Services.Implementation.Recruitment;
using Hrms.Services.Implementation.Identity;
using Hrms.Services.Implementation.Mail;
using Hrms.Platform.RateLimiting;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Hrms.Registries;

public static class ServiceRegistry
{
    public static IServiceCollection AddHrmsServices(this IServiceCollection services, IConfiguration configuration)
    {
        var app = BindApp(configuration);
        var cors = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
        if (cors.AllowedOrigins.Length == 0)
            cors.AllowedOrigins = [app.PublicUrl];

        var jwt = BindJwt(configuration);
        var authRateLimit = configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>() ?? new AuthRateLimitOptions();
        var passwordReset = configuration.GetSection(PasswordResetOptions.SectionName).Get<PasswordResetOptions>() ?? new PasswordResetOptions();
        var smtp = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
        var notification = configuration.GetSection(NotificationOptions.SectionName).Get<NotificationOptions>() ?? new NotificationOptions();
        var bootstrap = configuration.GetSection(DevBootstrapOptions.SectionName).Get<DevBootstrapOptions>() ?? new DevBootstrapOptions();

        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(app));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(cors));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(jwt));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(authRateLimit));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(passwordReset));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(smtp));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(notification));
        services.AddAuthRateLimiting(authRateLimit);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(bootstrap));
        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddScoped<HttpCurrentUserService>();
        services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<HttpCurrentUserService>());

        services.AddCors(options =>
        {
            options.AddPolicy("Frontend", policy =>
            {
                policy.WithOrigins(cors.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });

        services.Configure<BiometricOptions>(configuration.GetSection(BiometricOptions.SectionName));
        services.Configure<EmsMasterOptions>(configuration.GetSection(EmsMasterOptions.SectionName));
        services.Configure<EmsAgentOptions>(configuration.GetSection(EmsAgentOptions.SectionName));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
                    ClockSkew = TimeSpan.Zero
                };
            })
            .AddScheme<AuthenticationSchemeOptions, Hrms.Platform.Auth.BiometricApiKeyAuthenticationHandler>(
                Hrms.Platform.Auth.BiometricApiKeyAuthenticationHandler.SchemeName,
                _ => { })
            .AddScheme<AuthenticationSchemeOptions, Hrms.Platform.Auth.EmsDeviceApiKeyAuthenticationHandler>(
                Hrms.Platform.Auth.EmsDeviceApiKeyAuthenticationHandler.SchemeName,
                _ => { });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .Build();
        });

        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new Asp.Versioning.ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var fieldErrors = context.ModelState
                        .Where(entry => entry.Value?.Errors.Count > 0)
                        .ToDictionary(
                            entry => string.IsNullOrWhiteSpace(entry.Key)
                                ? "request"
                                : char.ToLowerInvariant(entry.Key[0]) + entry.Key[1..],
                            entry => entry.Value!.Errors
                                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                                    ? $"{entry.Key} is invalid."
                                    : error.ErrorMessage)
                                .ToArray(),
                            StringComparer.OrdinalIgnoreCase);
                    return new BadRequestObjectResult(
                        ApiResponseFail("Validation failed", fieldErrors));
                };
            });

        services.AddOpenApi();
        services.AddHealthChecks();

        // Prefer ConnectionStrings:Active (Local | Remote | DefaultConnection) so
        // appsettings.Development.local.json can keep both UAT targets and switch.
        var activeConnectionName = configuration["ConnectionStrings:Active"];
        if (string.IsNullOrWhiteSpace(activeConnectionName))
        {
            activeConnectionName = "DefaultConnection";
        }
        else
        {
            activeConnectionName = activeConnectionName.Trim();
        }

        var connection = configuration.GetConnectionString(activeConnectionName);
        if (string.IsNullOrWhiteSpace(connection)
            && !string.Equals(activeConnectionName, "DefaultConnection", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{activeConnectionName} is missing. Set it in appsettings.Development.local.json (or clear ConnectionStrings:Active).");
        }

        connection ??= configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connection))
        {
            services.AddScoped<AuditSaveChangesInterceptor>();
            services.AddScoped<SessionContextConnectionInterceptor>();
            services.AddDbContext<HrmsDbContext>((sp, options) =>
            {
                // Remote UAT latency + parallel ESS reads need headroom; short timeouts abort as TaskCanceledException.
                options.UseSqlServer(connection, sql => sql.CommandTimeout(90));
                options.AddInterceptors(
                    sp.GetRequiredService<AuditSaveChangesInterceptor>(),
                    sp.GetRequiredService<SessionContextConnectionInterceptor>());
            });
            services.AddScoped<IFieldProtector, FieldProtector>();
            services.AddScoped<IMyProfileService, MyProfileService>();
            services.AddSingleton<RefreshRotationCache>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IAttendanceInsightsService, AttendanceInsightsService>();
            services.AddScoped<IActivityLogger, ActivityLogger>();
            services.AddScoped<IEmployeeDirectoryService, EmployeeDirectoryService>();
            services.AddScoped<IOrgChartService, OrgChartService>();
            services.AddScoped<IWorkforceOnboardingService, WorkforceOnboardingService>();
            services.AddScoped<IWorkforceOffboardingService, WorkforceOffboardingService>();
            services.AddScoped<IPeopleOffboardingService, PeopleOffboardingService>();
            services.AddScoped<IFinalSettlementService, FinalSettlementService>();
            services.AddScoped<IExitFeedbackFormService, ExitFeedbackFormService>();
            services.AddScoped<IExitFeedbackAssignmentService, ExitFeedbackAssignmentService>();
            services.AddScoped<IExitFeedbackResponseService, ExitFeedbackResponseService>();
            services.AddScoped<ICandidateOnboardingService, CandidateOnboardingService>();
            services.AddScoped<ICandidateOnboardingPortalService, CandidateOnboardingPortalService>();
            services.AddScoped<CurrentEmployeeResolver>();
            services.AddScoped<IEmployeeContextResolver, EmployeeContextResolver>();
            services.AddScoped<EmployeeContextResolver>();
            services.AddScoped<IMyAttendanceService, MyAttendanceService>();
            services.AddScoped<IBreakCalculationService, BreakCalculationService>();
            services.AddScoped<IBreakManagementService, BreakManagementService>();
            services.AddScoped<IFeaturePackService, FeaturePackService>();
            services.AddScoped<IBiometricIngestService, Hrms.Services.Implementation.Biometric.BiometricIngestService>();
            services.AddScoped<IMyLeaveService, MyLeaveService>();
            services.AddScoped<ISpecialPermissionLeaveService, SpecialPermissionLeaveService>();
            services.AddScoped<IMyPayslipService, MyPayslipService>();
            services.AddScoped<PayrollCalculationCoordinator>();
            services.AddScoped<IPeoplePayrollService, PeoplePayrollService>();
            services.AddScoped<IPayrollGlobalStructureService, PayrollGlobalStructureService>();
            services.AddSingleton<ICountryPayrollModule, IndiaCountryPayrollModule>();
            services.AddSingleton<ICountryPayrollModule, UaeCountryPayrollModule>();
            services.AddSingleton<PayrollCountryPackRegistry>();

            // Company scope for Company Loan APIs.
            services.AddScoped<ICurrentUserCompanyScope, CurrentUserCompanyScope>();

            // Global Tax company scope (separate interface from Company Loan).
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ICurrentUserCompanyScope, Hrms.Services.Implementation.Payroll.GlobalTax.CurrentUserCompanyScope>();

            // Global Tax V2 (isolated from India TDS V1).
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ICompanyTaxRouteResolver, Hrms.Services.Implementation.Payroll.GlobalTax.CompanyTaxRouteResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.IGlobalTaxProgramActivationCatalog, Hrms.Services.Implementation.Payroll.GlobalTax.DbGlobalTaxProgramActivationCatalog>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.IndiaSalaryTaxV2Adapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UsFederalFitAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.MauritiusPayeAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeNoPersonalIncomeTaxAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeSocialInsuranceAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeGpssaPensionAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeLegacyPensionAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeGccSocialInsuranceAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeEosGratuityAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxProgramAdapter, Hrms.Services.Implementation.Payroll.GlobalTax.Adapters.UaeEosSavingsAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.IGlobalPayrollTaxEngine, Hrms.Services.Implementation.Payroll.GlobalTax.GlobalPayrollTaxEngine>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.IGlobalTaxConfigurationService, Hrms.Services.Implementation.Payroll.GlobalTax.GlobalTaxConfigurationService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.ITaxWorkspaceService, Hrms.Services.Implementation.Payroll.GlobalTax.TaxWorkspaceService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxConfigurationResolver, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.TaxConfigurationResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxableIncomePreparer, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.TaxableIncomePreparer>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxSnapshotStore, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.TaxSnapshotStore>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxLedger, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.TaxLedgerService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxStrategy, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.PublishedBandPreviewStrategy>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxStrategy, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.UnsupportedTaxStrategy>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Engine.ITaxCalculationOrchestrator, Hrms.Services.Implementation.Payroll.GlobalTax.Engine.TaxCalculationOrchestrator>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Integration.IPayrollTaxIntegrationService, Hrms.Services.Implementation.Payroll.GlobalTax.Integration.PayrollTaxIntegrationService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Uae.IUaeStatutoryEngine, Hrms.Services.Implementation.Payroll.GlobalTax.Uae.UaeStatutoryEngine>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Us.IUsFederalFitEngine, Hrms.Services.Implementation.Payroll.GlobalTax.Us.UsFederalFitEngine>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius.IMauritiusPayeEngine, Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius.MauritiusPayeEngine>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalTax.India.IIndiaSalaryTaxEngine, Hrms.Services.Implementation.Payroll.GlobalTax.India.IndiaSalaryTaxEngine>();

            // Global Payroll Configuration Hub (gp.*) — independent of India V1 pay.*.
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollHubService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollHubService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollCountryPackService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollCountryPackService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollConfigurationTemplateService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollConfigurationTemplateService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollConfigurationProfileService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollConfigurationProfileService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollFormulaService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollFormulaService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollComponentService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollComponentService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IGlobalPayrollStatutoryAdapter, Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IndiaStatutoryAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IGlobalPayrollStatutoryAdapter, Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.UsStatutoryAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IGlobalPayrollStatutoryAdapter, Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.UaeStatutoryAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IGlobalPayrollStatutoryAdapter, Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.UkStatutoryAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.IGlobalPayrollStatutoryAdapter, Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.SriLankaStatutoryAdapter>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory.GlobalPayrollStatutoryAdapterResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollStatutoryRuleService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollStatutoryRuleService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollPolicyService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollPolicyService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollSalaryStructureService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollSalaryStructureService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollEmployeePayrollSetupService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollEmployeePayrollSetupService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollPaymentProtector, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollPaymentProtector>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollPaymentRevealService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollPaymentRevealService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollTimeMastersMappingService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollTimeMastersMappingService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollApprovedAttendanceReader, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollApprovedAttendanceReader>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollFormulaEvaluatorFacade, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollFormulaEvaluatorFacade>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollConfigurationResolver, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollConfigurationResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollComponentEvaluator, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollComponentEvaluator>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollStatutoryResolver, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollStatutoryResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollPolicyResolver, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollPolicyResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollAttendanceResolver, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollAttendanceResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollEligibilityResolver, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollEligibilityResolver>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollCalculationValidator, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollCalculationValidator>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollCalculationTraceService, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollCalculationTraceService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.IGlobalPayrollCalculationCoordinator, Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation.GlobalPayrollCalculationCoordinator>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollCalculationSettingsService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollCalculationSettingsService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollPayslipTemplateService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollPayslipTemplateService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollRunService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollRunService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollPayslipService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollPayslipService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollReportService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollReportService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages.IGlobalPayrollDemoPackageService, Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages.GlobalPayrollDemoPackageService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping.IGlobalPayrollIndiaConfigurationMapper, Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping.GlobalPayrollIndiaConfigurationMapper>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping.IGlobalPayrollUaeConfigurationMapper, Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping.GlobalPayrollUaeConfigurationMapper>();
            services.AddHostedService<Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollSchemaPatchHostedService>();

            // Global Onboarding (Phase 1 & 2 — isolated `gob` schema, independent of existing onboarding)
            services.AddScoped<Hrms.Services.Implementation.GlobalOnboarding.IGlobalOnboardingService, Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingService>();
            services.AddScoped<Hrms.Services.Implementation.GlobalOnboarding.IGlobalOnboardingAssignmentService, Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingAssignmentService>();
            services.AddScoped<Hrms.Services.Implementation.GlobalOnboarding.IGlobalOnboardingPortalService, Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingPortalService>();
            services.AddScoped<Hrms.Services.Implementation.GlobalOnboarding.IGlobalOnboardingScreeningService, Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingScreeningService>();
            services.AddScoped<Hrms.Services.Implementation.GlobalOnboarding.IGlobalOnboardingRuntimeService, Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingRuntimeService>();
            services.AddHttpClient("Surepass");
            services.AddHostedService<Hrms.Services.Implementation.GlobalOnboarding.GlobalOnboardingSchemaPatchHostedService>();

            // Stage 6 — Company Loan / Salary Advance (additive; recovery gated by CompanyLoanFeatureActivation).
            services.AddScoped<ICompanyLoanLifecycleService, CompanyLoanLifecycleService>();
            services.AddScoped<ILoanPayrollRecoveryService, LoanPayrollRecoveryService>();
            services.AddScoped<Hrms.Services.Implementation.Payroll.GlobalPayroll.IGlobalPayrollLoanRecoveryService, Hrms.Services.Implementation.Payroll.GlobalPayroll.GlobalPayrollLoanRecoveryService>();
            services.AddScoped<IPayrollCompensationService, PayrollCompensationService>();
            services.AddScoped<IOrganizationMasterService, OrganizationMasterService>();
            services.AddScoped<ITimeMasterService, TimeMasterService>();
            services.AddScoped<IAttendanceRequestPolicyService, AttendanceRequestPolicyService>();
            services.AddScoped<IAccessControlService, AccessControlService>();
            services.AddScoped<ICompanyModuleService, Hrms.Services.Implementation.Access.CompanyModuleService>();
            services.AddScoped<IUserEntityAccessAdminService, UserEntityAccessAdminService>();
            services.AddScoped<ICompanyPolicyService, CompanyPolicyService>();
            services.AddScoped<IMyExitService, MyExitService>();
            services.AddScoped<IOffboardingParallelApprovalService, OffboardingParallelApprovalService>();
            services.AddScoped<IOffboardingApproverConfigService, OffboardingApproverConfigService>();
            services.AddScoped<ISystemMasterService, SystemMasterService>();
            services.AddScoped<IntegrationConfigResolver>();
            services.AddScoped<IIntegrationConfigResolver>(sp => sp.GetRequiredService<IntegrationConfigResolver>());
            services.AddScoped<IIntegrationService, IntegrationService>();
            services.AddScoped<IEmailSender, SmtpEmailSender>();
            services.AddScoped<IMyInductionService, MyInductionService>();
            services.AddScoped<IPeopleInductionService, PeopleInductionService>();
            services.AddScoped<ITimeOperationsService, TimeOperationsService>();
            services.AddScoped<IAssetService, AssetService>();
            services.AddScoped<TeamContextResolver>();
            services.AddScoped<ITeamEmployeeService, TeamEmployeeService>();
            services.AddScoped<IAttendanceApprovalService, AttendanceApprovalService>();
            services.AddScoped<ILeaveApprovalService, LeaveApprovalService>();
            services.AddScoped<IResignationApprovalService, ResignationApprovalService>();
            services.AddScoped<ICrudService<LookupCategoryDto, LookupCategoryListDto, LookupCategoryWriteDto, LookupCategoryWriteDto>, LookupCategoryService>();
            services.AddScoped<IWorkplaceService, WorkplaceService>();
            services.AddScoped<IReportsService, Hrms.Services.Implementation.Reports.ReportsService>();
            services.AddSingleton<EmsScreenshotFileStore>();
            services.AddScoped<IEmsDeviceCredentialService, EmsDeviceCredentialService>();
            services.AddScoped<IEmsAgentIngestService, EmsAgentIngestService>();
            services.AddScoped<IEmsTrackingService, EmsTrackingService>();
            services.AddHostedService<EmsRetentionHostedService>();
            services.AddHttpClient("EmsMaster", (sp, client) =>
            {
                var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmsMasterOptions>>().Value;
                var baseUrl = (opts.BaseUrl ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(baseUrl))
                {
                    if (!baseUrl.EndsWith('/'))
                        baseUrl += '/';
                    client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
                }

                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 5, 300));
                if (!string.IsNullOrWhiteSpace(opts.AdminApiKey))
                    client.DefaultRequestHeaders.Add("X-Admin-ApiKey", opts.AdminApiKey);
            });
            services.AddScoped<IEmsMasterClient, EmsMasterClient>();
            services.AddScoped<IEmsBridgeService, EmsBridgeService>();
            services.AddScoped<IEmsEmployeeAccessService, EmsEmployeeAccessService>();
            services.AddScoped<IAtsService, AtsService>();
            services.AddSingleton<IResumeTextExtractor, DocumentResumeTextExtractor>();
            services.AddScoped<IReferralApplicationService, ReferralApplicationService>();
            services.AddScoped<IInternalCareersService, InternalCareersService>();
            services.AddHostedService<AtsSchemaPatchHostedService>();
            services.AddHostedService<AtsReminderHostedService>();
            // Auth/org column patches first so login and later payroll patches see Company.CountryCode.
            services.AddHostedService<OrganizationHierarchySchemaPatchHostedService>();
            services.AddHostedService<AuthSchemaPatchHostedService>();
            services.AddHostedService<AttendanceSchemaPatchHostedService>();
            services.AddHostedService<PayrollSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.Payroll.CompanyLoan.CompanyLoanSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.Offboarding.OffboardingSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.Offboarding.OffboardingApproverConfigSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.Leave.SplSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.Access.CompanyModuleSchemaPatchHostedService>();
            services.AddHostedService<Hrms.Services.Implementation.CandidateOnboarding.CandidateOnboardingSchemaPatchHostedService>();
            services.AddHostedService<EmsSchemaPatchHostedService>();
            services.AddHostedService<DevBootstrapHostedService>();
            services.AddHostedService<MultiEntityHrAdminSeedHostedService>();
            services.AddHostedService<MemberLegalEntityAccessBackfillHostedService>();
        }

        services.AddHrmsModules();
        return services;
    }

    static object ApiResponseFail(string message, IEnumerable<KeyValuePair<string, string[]>> fieldErrors) =>
        Hrms.Models.Common.ApiResponse<object>.Fail(message, fieldErrors);

    static AppOptions BindApp(IConfiguration configuration)
    {
        var options = configuration.GetSection(AppOptions.SectionName).Get<AppOptions>() ?? new AppOptions();
        options.PublicUrl = NormalizeHttpOrigin(options.PublicUrl, "App:PublicUrl");
        options.ApiBaseUrl = NormalizeHttpOrigin(options.ApiBaseUrl, "App:ApiBaseUrl");
        return options;
    }

    static JwtOptions BindJwt(IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("Jwt configuration is required.");
        if (string.IsNullOrWhiteSpace(jwt.SecretKey) || Encoding.UTF8.GetByteCount(jwt.SecretKey) < 32)
            throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 bytes.");
        if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience))
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience are required.");
        if (jwt.AccessTokenMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be greater than zero.");
        return jwt;
    }

    static string NormalizeHttpOrigin(string url, string settingName)
    {
        var trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"{settingName} must be an absolute http or https URL.");
        }

        return uri.GetLeftPart(UriPartial.Authority);
    }
}

public static class ModuleRegistry
{
    public static IServiceCollection AddHrmsModules(this IServiceCollection services) => services;
}
