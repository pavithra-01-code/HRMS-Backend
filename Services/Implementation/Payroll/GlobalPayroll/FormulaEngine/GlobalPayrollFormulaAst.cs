#nullable enable
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

/// <summary>
/// Controlled AST for Global Payroll formulas. Never executes arbitrary JS/C#/SQL.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(LiteralNode), "literal")]
[JsonDerivedType(typeof(VariableNode), "variable")]
[JsonDerivedType(typeof(BinaryOpNode), "binary")]
[JsonDerivedType(typeof(UnaryOpNode), "unary")]
[JsonDerivedType(typeof(ConditionalNode), "conditional")]
[JsonDerivedType(typeof(FunctionCallNode), "function")]
public abstract class FormulaNode
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static FormulaNode? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Trim() is "{}" or "null")
            return null;
        return JsonSerializer.Deserialize<FormulaNode>(json, JsonOptions);
    }

    public static string Serialize(FormulaNode node) =>
        JsonSerializer.Serialize(node, JsonOptions);

    public abstract string ToPreview();
}

public sealed class LiteralNode : FormulaNode
{
    public decimal? Number { get; set; }
    public bool? Boolean { get; set; }

    public override string ToPreview()
    {
        if (Boolean is bool b) return b ? "true" : "false";
        return Number?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0";
    }
}

public sealed class VariableNode : FormulaNode
{
    public string Name { get; set; } = "";

    public override string ToPreview() => Name;
}

public sealed class BinaryOpNode : FormulaNode
{
    /// <summary>Canonical operator property (JSON: "operator").</summary>
    public string Operator { get; set; } = "+";

    /// <summary>
    /// Deserialize-only alias for older UAE catalog AST JSON that used "op" instead of "operator".
    /// Getter returns null so camelCase serialization writes only "operator".
    /// </summary>
    [JsonPropertyName("op")]
    public string? Op
    {
        get => null;
        set
        {
            if (!string.IsNullOrWhiteSpace(value))
                Operator = value.Trim();
        }
    }

    public FormulaNode Left { get; set; } = new LiteralNode { Number = 0 };
    public FormulaNode Right { get; set; } = new LiteralNode { Number = 0 };

    public override string ToPreview() =>
        $"({Left.ToPreview()} {Operator} {Right.ToPreview()})";
}

public sealed class UnaryOpNode : FormulaNode
{
    public string Operator { get; set; } = "-";
    public FormulaNode Operand { get; set; } = new LiteralNode { Number = 0 };

    public override string ToPreview() => $"({Operator}{Operand.ToPreview()})";
}

public sealed class ConditionalNode : FormulaNode
{
    public FormulaNode Condition { get; set; } = new LiteralNode { Boolean = true };
    public FormulaNode Then { get; set; } = new LiteralNode { Number = 0 };
    public FormulaNode Else { get; set; } = new LiteralNode { Number = 0 };

    public override string ToPreview() =>
        $"IF {Condition.ToPreview()} THEN {Then.ToPreview()} ELSE {Else.ToPreview()}";
}

public sealed class FunctionCallNode : FormulaNode
{
    public string Name { get; set; } = "Min";
    public List<FormulaNode> Arguments { get; set; } = [];

    public override string ToPreview() =>
        $"{Name}({string.Join(", ", Arguments.Select(a => a.ToPreview()))})";
}

public static class FormulaAstFactory
{
    public static LiteralNode Number(decimal value) => new() { Number = value };
    public static LiteralNode Bool(bool value) => new() { Boolean = value };
    public static VariableNode Var(string name) => new() { Name = name };

    public static BinaryOpNode Binary(string op, FormulaNode left, FormulaNode right) =>
        new() { Operator = op, Left = left, Right = right };

    public static ConditionalNode If(FormulaNode condition, FormulaNode then, FormulaNode @else) =>
        new() { Condition = condition, Then = then, Else = @else };

    public static FunctionCallNode Call(string name, params FormulaNode[] args) =>
        new() { Name = name, Arguments = args.ToList() };
}

public static class FormulaAstWalker
{
    public const int MaxDepth = 32;

    public static IReadOnlyList<string> CollectVariables(FormulaNode? node)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Walk(node, 0, n =>
        {
            if (n is VariableNode v && !string.IsNullOrWhiteSpace(v.Name))
                set.Add(v.Name.Trim());
        });
        return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static int MeasureDepth(FormulaNode? node) => Measure(node);

    static int Measure(FormulaNode? node)
    {
        if (node is null) return 0;
        return node switch
        {
            LiteralNode or VariableNode => 1,
            UnaryOpNode u => 1 + Measure(u.Operand),
            BinaryOpNode b => 1 + Math.Max(Measure(b.Left), Measure(b.Right)),
            ConditionalNode c => 1 + Math.Max(
                Measure(c.Condition),
                Math.Max(Measure(c.Then), Measure(c.Else))),
            FunctionCallNode f => 1 + (f.Arguments.Count == 0
                ? 0
                : f.Arguments.Max(Measure)),
            _ => 1,
        };
    }

    public static void Walk(FormulaNode? node, int depth, Action<FormulaNode> visit)
    {
        if (node is null) return;
        if (depth > MaxDepth) return;
        visit(node);
        switch (node)
        {
            case UnaryOpNode u:
                Walk(u.Operand, depth + 1, visit);
                break;
            case BinaryOpNode b:
                Walk(b.Left, depth + 1, visit);
                Walk(b.Right, depth + 1, visit);
                break;
            case ConditionalNode c:
                Walk(c.Condition, depth + 1, visit);
                Walk(c.Then, depth + 1, visit);
                Walk(c.Else, depth + 1, visit);
                break;
            case FunctionCallNode f:
                foreach (var arg in f.Arguments)
                    Walk(arg, depth + 1, visit);
                break;
        }
    }
}
