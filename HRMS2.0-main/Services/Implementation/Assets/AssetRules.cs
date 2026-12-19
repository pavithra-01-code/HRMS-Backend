namespace Hrms.Services.Implementation.Assets;

internal static class AssetRules
{
    public const string Asset = "Asset";
    public const string Accessory = "Accessory";
    public const string Available = "Available";
    public const string Allocated = "Allocated";
    public const string PendingApproval = "Pending Approval";
    public const string Draft = "Draft";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string PartiallyAllocated = "Partially Allocated";
    public const string FullyAllocated = "Fully Allocated";
    public const string AwaitingStock = "Awaiting Stock";
    public const string ReadyToAllocate = "Ready to Allocate";
    public const string PendingAcknowledgement = "PendingAcknowledgement";
    public const string ReturnRequested = "ReturnRequested";
    public const string ReturnApproved = "ReturnApproved";
    public const string Returned = "Returned";
    public const string Transferred = "Transferred";
    public const string TransferredOut = "TransferredOut";
    public const string UnderMaintenance = "Under Maintenance";

    public static readonly string[] ItemTypes = [Asset, Accessory];
    public static readonly string[] Statuses =
        [Available, "Reserved", Allocated, UnderMaintenance, "Damaged", "Lost", "Disposed"];
    public static readonly string[] Conditions = ["New", "Excellent", "Good", "Fair", "Damaged"];
    public static readonly string[] LicenseTypes = ["Perpetual", "Subscription", "Named User", "OEM"];
    public static readonly string[] DepreciationMethods = ["Straight Line", "WDV", "None"];
    public static readonly string[] RequestStatuses =
        [Draft, PendingApproval, Approved, Rejected, PartiallyAllocated, FullyAllocated, "Cancelled"];
    public static readonly string[] AllocationStatuses =
        [PendingAcknowledgement, Allocated, ReturnRequested, ReturnApproved, Returned, Transferred, TransferredOut, "Cancelled"];
    public static readonly string[] FollowUpReasons =
        ["On order / PO", "Waiting employee return", "Vendor delay", "Other"];
    public static readonly string[] RequestSources = ["Self", "HR Onboarding", "Manager"];
    public static readonly string[] FulfilmentOpen = [AwaitingStock, ReadyToAllocate, PartiallyAllocated, "Pending"];

    public static string NormalizeItemType(string? value) =>
        string.Equals(value, Accessory, StringComparison.OrdinalIgnoreCase) ? Accessory : Asset;

    public static bool IsAwaitingApproval(string? status) =>
        string.Equals(status, PendingApproval, StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Submitted", StringComparison.OrdinalIgnoreCase);

    public static bool IsAllocatable(string? status) =>
        string.Equals(status, Available, StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, "Reserved", StringComparison.OrdinalIgnoreCase);

    public static bool IsCurrentHeld(string? status) =>
        status is PendingAcknowledgement or Allocated or Transferred or ReturnRequested or ReturnApproved;

    public static bool CanReceive(string? status) =>
        status is ReturnApproved or PendingAcknowledgement or Allocated or Transferred;

    public static string CombineFollowUp(string? reason, string? notes)
    {
        var r = reason?.Trim();
        var n = notes?.Trim();
        if (string.IsNullOrEmpty(r)) return n ?? "";
        if (string.IsNullOrEmpty(n)) return r;
        return $"{r}: {n}";
    }

    public static string NextCode(string? prefix, IEnumerable<string> existing)
    {
        var head = string.IsNullOrWhiteSpace(prefix) ? "AST" : prefix.Trim().ToUpperInvariant();
        var max = 0;
        foreach (var code in existing)
        {
            if (code.StartsWith(head + "-", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(code[(head.Length + 1)..], out var n)
                && n > max)
            {
                max = n;
            }
        }
        return $"{head}-{(max + 1):0000}";
    }

    public static string NameOf(string first, string last) => $"{first} {last}".Trim();
}
