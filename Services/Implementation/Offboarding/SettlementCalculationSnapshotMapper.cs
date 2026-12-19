using System.Text.Json;
using System.Text.Json.Serialization;
using Hrms.Entities;
using Hrms.Models.Offboarding;

namespace Hrms.Services.Implementation.Offboarding;

public static class SettlementCalculationSnapshotMapper
{
    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public sealed record SnapshotAttendance(
        decimal WorkingDays,
        decimal DaysWorked,
        decimal LeaveDays,
        decimal LateDays,
        decimal PaidLeaveDays,
        decimal NightShiftDays,
        int AttendanceRowCount);

    public sealed record SnapshotComponent(string Code, string Name, string ComponentType, decimal Amount);

    public sealed record SnapshotRecoveryItem(
        string Category,
        string LineKey,
        string Kind,
        Guid SourceId,
        string SourceType,
        string Reference,
        decimal SuggestedAmount,
        decimal AppliedAmount,
        string Eligibility,
        string Explanation,
        string? ExclusionReason = null);

    public sealed record SnapshotLeaveEncashment(
        Guid LeaveTypePublicId,
        long LeaveTypeId,
        string LeaveTypeCode,
        string LeaveTypeName,
        decimal BalanceDays,
        decimal AlreadyEncachedDays,
        decimal EligibleDays,
        decimal EncashableDays,
        string? SalaryBasis,
        decimal? DayDivisor,
        decimal? DailyRate,
        decimal Amount,
        string Eligibility,
        string Explanation,
        string Formula);

    public sealed record SnapshotStatutoryItem(
        string Code,
        string Name,
        decimal Amount,
        bool IsEmployeeDeduction,
        string Eligibility,
        string Explanation);

    public sealed record Snapshot(
        Guid OffboardingId,
        Guid EmployeeId,
        DateOnly PeriodStart,
        DateOnly PeriodEnd,
        DateOnly ConfirmedLwd,
        DateOnly? PaidThroughDate,
        DateOnly JoinDate,
        string PeriodBasisNote,
        decimal MasterSalary,
        string? SalaryStructureName,
        decimal GrossEarnings,
        decimal TotalDeductions,
        decimal NetPay,
        decimal PendingSalaryAmount,
        decimal? PreviousEnginePendingSalary,
        DateTime CalculatedAt,
        SnapshotAttendance Attendance,
        IReadOnlyList<SnapshotComponent> EarningsBreakdown,
        IReadOnlyList<SnapshotComponent> DeductionBreakdown,
        string Engine,
        string MappingNote,
        IReadOnlyList<SnapshotRecoveryItem>? Recoveries = null,
        IReadOnlyList<string>? ManualLineKeys = null,
        IReadOnlyDictionary<string, decimal>? EngineLineAmounts = null,
        IReadOnlyList<string>? Warnings = null,
        IReadOnlyList<SnapshotLeaveEncashment>? LeaveEncashments = null,
        IReadOnlyList<SnapshotStatutoryItem>? StatutoryItems = null);

    public static Snapshot? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<Snapshot>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    public static PeopleSettlementCalculationDto? ToDto(
        FullAndFinalSettlement settlement,
        IReadOnlyList<PeopleSettlementLineDto> lines,
        string? calculatedByDisplayName)
    {
        var snap = Parse(settlement.CalculationSnapshotJson);
        if (snap is null && settlement.CalculatedAt is null) return null;

        var enginePending = snap?.PendingSalaryAmount
                            ?? lines.FirstOrDefault(line =>
                                string.Equals(line.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase))
                                ?.Amount
                            ?? 0;
        var currentPending = lines.FirstOrDefault(line =>
                string.Equals(line.Key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase))
            ?.Amount ?? enginePending;
        var manuallyAdjusted = Math.Abs(currentPending - enginePending) > 0.009m
                               || (snap?.ManualLineKeys?.Any(key =>
                                   string.Equals(key, FinalSettlementPeriodRules.PendingSalaryLineKey, StringComparison.OrdinalIgnoreCase)) ?? false);

        var recoveries = (snap?.Recoveries ?? [])
            .Select(item =>
            {
                var current = lines.FirstOrDefault(line =>
                    string.Equals(line.Key, item.LineKey, StringComparison.OrdinalIgnoreCase))?.Amount ?? item.AppliedAmount;
                var lineManual = snap?.ManualLineKeys?.Any(key =>
                    string.Equals(key, item.LineKey, StringComparison.OrdinalIgnoreCase)) ?? false;
                return new PeopleSettlementRecoveryItemDto(
                    item.Category,
                    item.LineKey,
                    item.Kind,
                    item.SourceId,
                    item.SourceType,
                    item.Reference,
                    item.SuggestedAmount,
                    current,
                    item.Eligibility,
                    item.Explanation,
                    lineManual || Math.Abs(current - item.AppliedAmount) > 0.009m,
                    item.ExclusionReason);
            })
            .ToList();

        var leaveEncashments = (snap?.LeaveEncashments ?? [])
            .Select(item => new PeopleSettlementLeaveEncashmentDto(
                item.LeaveTypePublicId,
                item.LeaveTypeCode,
                item.LeaveTypeName,
                item.BalanceDays,
                item.AlreadyEncachedDays,
                item.EligibleDays,
                item.EncashableDays,
                item.SalaryBasis,
                item.DayDivisor,
                item.DailyRate,
                item.Amount,
                item.Eligibility,
                item.Explanation,
                item.Formula))
            .ToList();
        var statutoryItems = (snap?.StatutoryItems ?? [])
            .Select(item => new PeopleSettlementStatutoryItemDto(
                item.Code,
                item.Name,
                item.Amount,
                item.IsEmployeeDeduction,
                item.Eligibility,
                item.Explanation))
            .ToList();

        if (snap is null)
        {
            return new PeopleSettlementCalculationDto(
                default,
                default,
                default,
                null,
                default,
                "Calculation metadata unavailable.",
                0,
                null,
                0,
                0,
                0,
                currentPending,
                manuallyAdjusted,
                settlement.CalculatedAt ?? DateTime.UtcNow,
                calculatedByDisplayName,
                new PeopleSettlementAttendanceSnapshotDto(0, 0, 0, 0, 0, 0, 0),
                [],
                [],
                "SalaryCalculationEngine",
                recoveries,
                [],
                [],
                leaveEncashments,
                statutoryItems);
        }

        return new PeopleSettlementCalculationDto(
            snap.PeriodStart,
            snap.PeriodEnd,
            snap.ConfirmedLwd,
            snap.PaidThroughDate,
            snap.JoinDate,
            snap.PeriodBasisNote,
            snap.MasterSalary,
            snap.SalaryStructureName,
            snap.GrossEarnings,
            snap.TotalDeductions,
            snap.NetPay,
            currentPending,
            manuallyAdjusted,
            snap.CalculatedAt,
            calculatedByDisplayName,
            new PeopleSettlementAttendanceSnapshotDto(
                snap.Attendance.WorkingDays,
                snap.Attendance.DaysWorked,
                snap.Attendance.LeaveDays,
                snap.Attendance.LateDays,
                snap.Attendance.PaidLeaveDays,
                snap.Attendance.NightShiftDays,
                snap.Attendance.AttendanceRowCount),
            snap.EarningsBreakdown.Select(item =>
                new PeopleSettlementComponentBreakdownDto(item.Code, item.Name, item.ComponentType, item.Amount)).ToList(),
            snap.DeductionBreakdown.Select(item =>
                new PeopleSettlementComponentBreakdownDto(item.Code, item.Name, item.ComponentType, item.Amount)).ToList(),
            snap.Engine,
            recoveries,
            snap.ManualLineKeys?.ToList() ?? [],
            snap.Warnings?.ToList() ?? [],
            leaveEncashments,
            statutoryItems);
    }
}
