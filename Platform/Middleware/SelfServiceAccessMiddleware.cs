using Hrms.Access;
using Hrms.Models.Common;
using Hrms.Services.Implementation;
using Hrms.Services.Implementation.Payroll;

namespace Hrms.Platform.Middleware;

public sealed class SelfServiceAccessMiddleware(RequestDelegate next)
{
    public const string GateMessage = "You do not have access to this page.";

    public async Task Invoke(HttpContext context, HttpCurrentUserService currentUser)
    {
        if (currentUser.IsAuthenticated)
        {
            var path = context.Request.Path.Value;
            var method = context.Request.Method;
            var payrollPath = AccessRules.IsPayrollOperationsApi(path);
            var payrollOperator = payrollPath && PeoplePayrollRules.HasOperationalPermission(
                currentUser.IsSystemAdmin,
                currentUser.Roles,
                currentUser.Permissions);
            if (payrollPath && !payrollOperator)
            {
                await DenyAsync(context);
                return;
            }

            if (!currentUser.IsSystemAdmin)
            {
                var blocked = currentUser.IsSelfServiceOnly && !AccessRules.IsAllowedSelfServiceApi(path, method)
                    || currentUser.IsLineManagerOnly && !AccessRules.IsAllowedLineManagerApi(path, method);
                if (blocked && !payrollOperator)
                {
                    await DenyAsync(context);
                    return;
                }
            }
        }

        await next(context);
    }

    static async Task DenyAsync(HttpContext context)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(ApiResponse.Fail(GateMessage));
    }
}
