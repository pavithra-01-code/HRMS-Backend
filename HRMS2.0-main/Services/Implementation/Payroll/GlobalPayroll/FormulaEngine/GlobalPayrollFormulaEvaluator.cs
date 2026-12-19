#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

public enum FormulaValueKind
{
    Decimal,
    Boolean,
}

public readonly struct FormulaValue
{
    public FormulaValueKind Kind { get; }
    public decimal Number { get; }
    public bool Boolean { get; }

    FormulaValue(FormulaValueKind kind, decimal number, bool boolean)
    {
        Kind = kind;
        Number = number;
        Boolean = boolean;
    }

    public static FormulaValue FromDecimal(decimal value) => new(FormulaValueKind.Decimal, value, false);
    public static FormulaValue FromBoolean(bool value) => new(FormulaValueKind.Boolean, 0m, value);

    public decimal AsDecimal() => Kind == FormulaValueKind.Boolean ? (Boolean ? 1m : 0m) : Number;
    public bool AsBoolean() => Kind == FormulaValueKind.Boolean ? Boolean : Number != 0m;

    public override string ToString() =>
        Kind == FormulaValueKind.Boolean
            ? (Boolean ? "true" : "false")
            : Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public sealed class FormulaEvaluationException : Exception
{
    public FormulaEvaluationException(string message) : base(message) { }
}

public sealed class FormulaEvaluationResult
{
    public bool Success { get; init; }
    public FormulaValue? Value { get; init; }
    public string? Error { get; init; }
    public int Steps { get; init; }
    public int Depth { get; init; }

    public static FormulaEvaluationResult Ok(FormulaValue value, int steps, int depth) =>
        new() { Success = true, Value = value, Steps = steps, Depth = depth };

    public static FormulaEvaluationResult Fail(string error, int steps, int depth) =>
        new() { Success = false, Error = error, Steps = steps, Depth = depth };
}

/// <summary>
/// Sandboxed AST evaluator — decimal math only, depth/step caps, no code execution.
/// </summary>
public static class GlobalPayrollFormulaEvaluator
{
    public const int MaxDepth = 32;
    public const int MaxSteps = 500;

    public static FormulaEvaluationResult Evaluate(
        FormulaNode? root,
        IReadOnlyDictionary<string, decimal>? context = null,
        int precision = 2,
        string rounding = "HalfUp")
    {
        if (root is null)
            return FormulaEvaluationResult.Fail("Formula AST is empty.", 0, 0);

        var ctx = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        if (context is not null)
        {
            foreach (var kv in context)
                ctx[kv.Key] = kv.Value;
        }

        var state = new EvalState();
        try
        {
            var value = Eval(root, ctx, state, 0);
            var rounded = Round(value.AsDecimal(), precision, rounding);
            return FormulaEvaluationResult.Ok(
                FormulaValue.FromDecimal(rounded),
                state.Steps,
                state.MaxDepthReached);
        }
        catch (FormulaEvaluationException ex)
        {
            return FormulaEvaluationResult.Fail(ex.Message, state.Steps, state.MaxDepthReached);
        }
    }

    sealed class EvalState
    {
        public int Steps;
        public int MaxDepthReached;
    }

    static FormulaValue Eval(
        FormulaNode node,
        Dictionary<string, decimal> ctx,
        EvalState state,
        int depth)
    {
        if (depth > MaxDepth)
            throw new FormulaEvaluationException($"Formula depth exceeded maximum of {MaxDepth}.");
        state.MaxDepthReached = Math.Max(state.MaxDepthReached, depth);
        state.Steps++;
        if (state.Steps > MaxSteps)
            throw new FormulaEvaluationException($"Formula evaluation exceeded maximum of {MaxSteps} steps.");

        return node switch
        {
            LiteralNode lit => EvalLiteral(lit),
            VariableNode v => EvalVariable(v, ctx),
            UnaryOpNode u => EvalUnary(u, ctx, state, depth),
            BinaryOpNode b => EvalBinary(b, ctx, state, depth),
            ConditionalNode c => EvalConditional(c, ctx, state, depth),
            FunctionCallNode f => EvalFunction(f, ctx, state, depth),
            _ => throw new FormulaEvaluationException($"Unsupported AST node '{node.GetType().Name}'."),
        };
    }

    static FormulaValue EvalLiteral(LiteralNode lit)
    {
        if (lit.Boolean is bool b) return FormulaValue.FromBoolean(b);
        return FormulaValue.FromDecimal(lit.Number ?? 0m);
    }

    static FormulaValue EvalVariable(VariableNode v, Dictionary<string, decimal> ctx)
    {
        var name = (v.Name ?? "").Trim();
        if (string.IsNullOrEmpty(name))
            throw new FormulaEvaluationException("Variable name is empty.");
        if (!ctx.TryGetValue(name, out var value))
            throw new FormulaEvaluationException($"Missing variable '{name}'.");
        return FormulaValue.FromDecimal(value);
    }

    static FormulaValue EvalUnary(
        UnaryOpNode u,
        Dictionary<string, decimal> ctx,
        EvalState state,
        int depth)
    {
        var operand = Eval(u.Operand, ctx, state, depth + 1);
        return u.Operator switch
        {
            "-" => FormulaValue.FromDecimal(-operand.AsDecimal()),
            "!" or "not" or "NOT" => FormulaValue.FromBoolean(!operand.AsBoolean()),
            _ => throw new FormulaEvaluationException($"Unsupported unary operator '{u.Operator}'."),
        };
    }

    static FormulaValue EvalBinary(
        BinaryOpNode b,
        Dictionary<string, decimal> ctx,
        EvalState state,
        int depth)
    {
        var left = Eval(b.Left, ctx, state, depth + 1);
        var right = Eval(b.Right, ctx, state, depth + 1);
        var op = (b.Operator ?? "").Trim();

        return op switch
        {
            "+" => FormulaValue.FromDecimal(left.AsDecimal() + right.AsDecimal()),
            "-" => FormulaValue.FromDecimal(left.AsDecimal() - right.AsDecimal()),
            "*" => FormulaValue.FromDecimal(left.AsDecimal() * right.AsDecimal()),
            "/" => Divide(left.AsDecimal(), right.AsDecimal()),
            "%" => FormulaValue.FromDecimal(left.AsDecimal() % right.AsDecimal()),
            ">" => FormulaValue.FromBoolean(left.AsDecimal() > right.AsDecimal()),
            "<" => FormulaValue.FromBoolean(left.AsDecimal() < right.AsDecimal()),
            ">=" => FormulaValue.FromBoolean(left.AsDecimal() >= right.AsDecimal()),
            "<=" => FormulaValue.FromBoolean(left.AsDecimal() <= right.AsDecimal()),
            "==" or "=" => FormulaValue.FromBoolean(left.AsDecimal() == right.AsDecimal()),
            "!=" or "<>" => FormulaValue.FromBoolean(left.AsDecimal() != right.AsDecimal()),
            "&&" or "and" or "AND" => FormulaValue.FromBoolean(left.AsBoolean() && right.AsBoolean()),
            "||" or "or" or "OR" => FormulaValue.FromBoolean(left.AsBoolean() || right.AsBoolean()),
            _ => throw new FormulaEvaluationException($"Unsupported binary operator '{op}'."),
        };
    }

    static FormulaValue Divide(decimal left, decimal right)
    {
        if (right == 0m)
            throw new FormulaEvaluationException("Division by zero.");
        return FormulaValue.FromDecimal(left / right);
    }

    static FormulaValue EvalConditional(
        ConditionalNode c,
        Dictionary<string, decimal> ctx,
        EvalState state,
        int depth)
    {
        var condition = Eval(c.Condition, ctx, state, depth + 1);
        return condition.AsBoolean()
            ? Eval(c.Then, ctx, state, depth + 1)
            : Eval(c.Else, ctx, state, depth + 1);
    }

    static FormulaValue EvalFunction(
        FunctionCallNode f,
        Dictionary<string, decimal> ctx,
        EvalState state,
        int depth)
    {
        var name = (f.Name ?? "").Trim();
        var args = f.Arguments.Select(a => Eval(a, ctx, state, depth + 1)).ToList();

        return name.ToUpperInvariant() switch
        {
            "MIN" => RequireArgs(name, args, 2, () =>
                FormulaValue.FromDecimal(args.Min(a => a.AsDecimal()))),
            "MAX" => RequireArgs(name, args, 2, () =>
                FormulaValue.FromDecimal(args.Max(a => a.AsDecimal()))),
            "ABS" => RequireArgs(name, args, 1, () =>
                FormulaValue.FromDecimal(Math.Abs(args[0].AsDecimal()))),
            "ROUND" => EvalRound(args),
            _ => throw new FormulaEvaluationException(
                $"Unsupported function '{name}'. Allowed: Min, Max, Round, Abs."),
        };
    }

    static FormulaValue EvalRound(List<FormulaValue> args)
    {
        if (args.Count is < 1 or > 2)
            throw new FormulaEvaluationException("Round expects 1 or 2 arguments.");
        var digits = args.Count == 2 ? (int)args[1].AsDecimal() : 0;
        if (digits < 0 || digits > 8)
            throw new FormulaEvaluationException("Round precision must be between 0 and 8.");
        return FormulaValue.FromDecimal(Math.Round(args[0].AsDecimal(), digits, MidpointRounding.AwayFromZero));
    }

    static FormulaValue RequireArgs(string name, List<FormulaValue> args, int min, Func<FormulaValue> fn)
    {
        if (args.Count < min)
            throw new FormulaEvaluationException($"{name} expects at least {min} argument(s).");
        return fn();
    }

    public static decimal Round(decimal value, int precision, string rounding)
    {
        var digits = Math.Clamp(precision, 0, 8);
        var key = (rounding ?? "HalfUp").Trim().ToUpperInvariant();
        if (key is "TRUNCATE" or "TRUNC")
        {
            var factor = (decimal)Math.Pow(10, digits);
            return value >= 0
                ? Math.Floor(value * factor) / factor
                : Math.Ceiling(value * factor) / factor;
        }

        var mode = key switch
        {
            "HALFEVEN" or "BANKERS" => MidpointRounding.ToEven,
            "FLOOR" => MidpointRounding.ToNegativeInfinity,
            "CEILING" or "CEIL" => MidpointRounding.ToPositiveInfinity,
            _ => MidpointRounding.AwayFromZero, // HalfUp
        };
        return Math.Round(value, digits, mode);
    }
}
