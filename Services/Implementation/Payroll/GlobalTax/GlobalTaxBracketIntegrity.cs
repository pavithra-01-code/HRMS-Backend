#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalTax;

public sealed record TaxBracketDraft(decimal FromInclusive, decimal? ToInclusive, decimal RatePercent, int SortOrder);

/// <summary>Validates bracket ranges before a ruleset version can be approved.</summary>
public static class GlobalTaxBracketIntegrity
{
    public static IReadOnlyList<string> Validate(IReadOnlyList<TaxBracketDraft> brackets)
    {
        var errors = new List<string>();
        if (brackets.Count == 0)
        {
            errors.Add("At least one bracket is required.");
            return errors;
        }

        var ordered = brackets.OrderBy(row => row.SortOrder).ThenBy(row => row.FromInclusive).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            var row = ordered[i];
            if (row.RatePercent < 0 || row.RatePercent > 100)
                errors.Add($"Bracket #{row.SortOrder}: rate must be between 0 and 100.");
            if (row.ToInclusive is decimal to && to < row.FromInclusive)
                errors.Add($"Bracket #{row.SortOrder}: To must be >= From.");
            if (i == 0) continue;
            var prev = ordered[i - 1];
            if (prev.ToInclusive is null)
            {
                errors.Add($"Bracket #{prev.SortOrder}: open-ended To cannot be followed by another bracket.");
                continue;
            }
            // Contiguous (From == previous To) is allowed; strict overlap (From < previous To) is forbidden.
            if (row.FromInclusive < prev.ToInclusive.Value)
                errors.Add($"Bracket #{row.SortOrder} overlaps bracket #{prev.SortOrder}.");
        }

        return errors;
    }
}
