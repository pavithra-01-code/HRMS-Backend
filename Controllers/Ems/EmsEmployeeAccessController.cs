using Hrms.Controllers.Base;
using Hrms.Models.Ems;
using Hrms.Services.Implementation.Ems;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Mvc;

namespace Hrms.Controllers.Ems;

[Route("api/v{version:apiVersion}/ems-bridge/employee-access")]
public sealed class EmsEmployeeAccessController(IEmsEmployeeAccessService access) : ApiControllerBase
{
    [HttpGet("stats")]
    public Task<IActionResult> Stats(CancellationToken cancellationToken) =>
        Run(() => access.GetStatsAsync(cancellationToken));

    [HttpGet]
    public Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] long? departmentId,
        [FromQuery] string? emsAccess,
        [FromQuery] string? agentStatus,
        [FromQuery] string? sortBy,
        [FromQuery] bool sortDesc = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        Run(() => access.GetListAsync(
            search,
            departmentId,
            emsAccess,
            agentStatus,
            sortBy,
            sortDesc,
            page,
            pageSize,
            cancellationToken));

    [HttpGet("{employeePublicId:guid}")]
    public Task<IActionResult> Detail(Guid employeePublicId, CancellationToken cancellationToken) =>
        Run(() => access.GetDetailAsync(employeePublicId, cancellationToken));

    [HttpPost("{employeePublicId:guid}/enable")]
    public Task<IActionResult> Enable(Guid employeePublicId, CancellationToken cancellationToken) =>
        RunVoid(() => access.EnableAsync(employeePublicId, cancellationToken));

    [HttpPost("{employeePublicId:guid}/disable")]
    public Task<IActionResult> Disable(Guid employeePublicId, CancellationToken cancellationToken) =>
        RunVoid(() => access.DisableAsync(employeePublicId, cancellationToken));

    [HttpPost("bulk-enable")]
    public Task<IActionResult> BulkEnable(
        [FromBody] EmsEmployeeAccessBulkRequest? request,
        CancellationToken cancellationToken) =>
        Run(() => access.BulkEnableAsync(request?.EmployeePublicIds ?? [], cancellationToken));

    [HttpPost("bulk-disable")]
    public Task<IActionResult> BulkDisable(
        [FromBody] EmsEmployeeAccessBulkRequest? request,
        CancellationToken cancellationToken) =>
        Run(() => access.BulkDisableAsync(request?.EmployeePublicIds ?? [], cancellationToken));

    [HttpPut("global")]
    public Task<IActionResult> Global(
        [FromBody] EmsGlobalAccessRequest? request,
        CancellationToken cancellationToken) =>
        RunVoid(() => access.SetGlobalEnabledAsync(request?.Enabled ?? false, cancellationToken));

    [HttpGet("departments")]
    public Task<IActionResult> Departments(CancellationToken cancellationToken) =>
        Run(() => access.GetDepartmentsAsync(cancellationToken));

    [HttpPost("departments/preview")]
    public Task<IActionResult> DepartmentPreview(
        [FromBody] EmsDepartmentAccessRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null || request.DepartmentId <= 0)
            return Task.FromResult(Fail("DepartmentId is required."));
        return Run(() => access.PreviewDepartmentAsync(request.DepartmentId, request.Enabled, cancellationToken));
    }

    [HttpPut("departments")]
    public Task<IActionResult> ConfigureDepartment(
        [FromBody] EmsDepartmentAccessRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null || request.DepartmentId <= 0)
            return Task.FromResult(Fail("DepartmentId is required."));
        return RunVoid(() => access.ConfigureDepartmentAsync(request.DepartmentId, request.Enabled, cancellationToken));
    }

    [HttpPost("{employeePublicId:guid}/enrollment-ticket")]
    public Task<IActionResult> EnrollmentTicket(
        Guid employeePublicId,
        [FromQuery] int? ttlMinutes,
        CancellationToken cancellationToken) =>
        Run(() => access.GenerateTicketAsync(employeePublicId, ttlMinutes, cancellationToken));

    async Task<IActionResult> Run<T>(Func<Task<T>> call)
    {
        try
        {
            return OkData(await call());
        }
        catch (EmsBridgeDisabledException ex)
        {
            return Fail(ex.Message, StatusCodes.Status503ServiceUnavailable);
        }
        catch (EmsBridgeAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (EmsMasterHttpException ex)
        {
            return Fail(ex.Message, ex.StatusCode >= 400 ? ex.StatusCode : StatusCodes.Status502BadGateway);
        }
    }

    async Task<IActionResult> RunVoid(Func<Task> call)
    {
        try
        {
            await call();
            return OkData(new { success = true });
        }
        catch (EmsBridgeDisabledException ex)
        {
            return Fail(ex.Message, StatusCodes.Status503ServiceUnavailable);
        }
        catch (EmsBridgeAccessException ex)
        {
            return Fail(ex.Message, StatusCodes.Status403Forbidden);
        }
        catch (KeyNotFoundException ex)
        {
            return Fail(ex.Message, StatusCodes.Status404NotFound);
        }
        catch (EmsMasterHttpException ex)
        {
            return Fail(ex.Message, ex.StatusCode >= 400 ? ex.StatusCode : StatusCodes.Status502BadGateway);
        }
    }
}
