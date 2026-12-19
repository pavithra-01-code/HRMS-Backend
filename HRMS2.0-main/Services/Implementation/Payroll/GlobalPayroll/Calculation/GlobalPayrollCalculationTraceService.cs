#nullable enable
using System.Text.Json;
using Hrms.Models.Payroll.GlobalPayrollHub;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public interface IGlobalPayrollCalculationTraceService
{
    GlobalPayrollCalculationTraceBuilder Create();
    string Serialize(IReadOnlyList<GlobalPayrollCalculationTraceStepDto> steps);
}

public sealed class GlobalPayrollCalculationTraceService : IGlobalPayrollCalculationTraceService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public GlobalPayrollCalculationTraceBuilder Create() => new();

    public string Serialize(IReadOnlyList<GlobalPayrollCalculationTraceStepDto> steps) =>
        JsonSerializer.Serialize(steps, JsonOptions);
}

public sealed class GlobalPayrollCalculationTraceBuilder
{
    readonly List<GlobalPayrollCalculationTraceStepDto> _steps = [];

    public void Add(string phase, string message) =>
        _steps.Add(new GlobalPayrollCalculationTraceStepDto(phase, message, DateTime.UtcNow));

    public IReadOnlyList<GlobalPayrollCalculationTraceStepDto> Build() => _steps.ToList();
}
