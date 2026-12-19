using Hrms.Services.Implementation.Employees;

namespace Hrms.Services.Implementation.Leave;

public static class LeaveRequestRules
{
    public static string Validate(
        DateOnly start,
        DateOnly end,
        bool halfDay,
        string? halfDaySession,
        bool descriptionMandatory,
        string? reason,
        bool requiresCertificate,
        bool hasCertificate,
        bool optionalHoliday,
        bool coversOptionalHoliday,
        int? advanceNoticeDays,
        int graceDays,
        bool isNew,
        DateOnly today,
        bool allNonWorking)
    {
        if (start == default) throw new ProfileRuleException("Start Date is required.");
        if (end == default) throw new ProfileRuleException("End Date is required.");
        if (end < start) throw new ProfileRuleException("End Date cannot be earlier than Start Date.");
        if (allNonWorking)
            throw new ProfileRuleException("The selected dates are weekly offs or holidays for this employee's shift.");
        var text = (reason ?? "").Trim();
        if (descriptionMandatory)
        {
            if (text.Length == 0) throw new ProfileRuleException("Reason is required.");
            if (text.Length < 5) throw new ProfileRuleException("Reason must be at least 5 characters.");
        }
        else if (text.Length > 0 && text.Length < 5) throw new ProfileRuleException("Reason must be at least 5 characters.");
        if (text.Length > 100) throw new ProfileRuleException("Reason cannot exceed 100 characters.");
        if (text.Length > 0 && text.All(char.IsDigit)) throw new ProfileRuleException("Reason cannot be numbers only.");
        if (text.Length > 0 && text.Count(char.IsLetter) < 2) throw new ProfileRuleException("Reason must contain meaningful text.");
        if (halfDay)
        {
            if (halfDaySession is not ("FirstHalf" or "SecondHalf"))
                throw new ProfileRuleException("Please select a half-day session (First Half or Second Half).");
            if (end != start)
                throw new ProfileRuleException("Half-day leave must have the same start and end date.");
        }
        if (optionalHoliday && !coversOptionalHoliday)
            throw new ProfileRuleException("Optional holiday leave can only be applied on a published optional holiday date.");
        if (requiresCertificate && !hasCertificate)
            throw new ProfileRuleException("Sick Leave Certificate is required. Upload the certificate to submit this request.");
        var grace = Math.Max(0, graceDays);
        var pastLimit = today.AddDays(-grace);
        if (start < pastLimit && isNew)
            throw new ProfileRuleException($"Leave requests cannot be submitted for dates more than {grace} days in the past.");
        if (advanceNoticeDays is int notice && notice > 0 && isNew)
        {
            var earliest = today.AddDays(notice);
            if (start < earliest)
                throw new ProfileRuleException($"This leave type needs {notice} days advance notice.");
        }
        return text;
    }

    public static decimal TotalDays(bool halfDay, DateOnly start, DateOnly end) =>
        halfDay ? 0.5m : end.DayNumber - start.DayNumber + 1;

    public static void EnsurePending(string status, string action)
    {
        if (status == "Pending") return;
        throw new ProfileRuleException(action switch
        {
            "edit" => "Only a pending request can be edited.",
            "cancel" => "Only a pending request can be cancelled.",
            _ => "Only a pending request can be reviewed."
        });
    }

    public static decimal LopDays(bool rejected, bool paid, decimal totalDays) =>
        rejected || paid ? 0 : totalDays;

    public static bool CanRead(long callerCompanyId, long recordCompanyId, long callerEmployeeId, long recordEmployeeId, bool companyWide, bool managesEmployee) =>
        callerCompanyId == recordCompanyId && (companyWide || managesEmployee || callerEmployeeId == recordEmployeeId);
}
