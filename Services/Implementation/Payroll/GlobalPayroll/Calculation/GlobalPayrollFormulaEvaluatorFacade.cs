#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

/// <summary>
/// Thin wrapper around the sandboxed Formula AST evaluator.
/// Isolated from India V1 SalaryCalculationEngine.
/// </summary>
public interface IGlobalPayrollFormulaEvaluatorFacade
{
    FormulaEvaluationResult Evaluate(
        FormulaNode? root,
        IReadOnlyDictionary<string, decimal> context,
        int precision = 2,
        string rounding = "HalfUp");

    FormulaEvaluationResult EvaluateJson(
        string? astJson,
        IReadOnlyDictionary<string, decimal> context,
        int precision = 2,
        string rounding = "HalfUp");
}

public sealed class GlobalPayrollFormulaEvaluatorFacade : IGlobalPayrollFormulaEvaluatorFacade
{
    public FormulaEvaluationResult Evaluate(
        FormulaNode? root,
        IReadOnlyDictionary<string, decimal> context,
        int precision = 2,
        string rounding = "HalfUp") =>
        GlobalPayrollFormulaEvaluator.Evaluate(root, context, precision, rounding);

    public FormulaEvaluationResult EvaluateJson(
        string? astJson,
        IReadOnlyDictionary<string, decimal> context,
        int precision = 2,
        string rounding = "HalfUp")
    {
        var node = FormulaNode.Deserialize(astJson);
        return Evaluate(node, context, precision, rounding);
    }
}
