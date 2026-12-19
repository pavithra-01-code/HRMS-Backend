using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Identity;

public sealed partial class DemoDataSeeder
{
    static readonly (string Code, string Name, string ItemType, string Dept, string Role, string Prefix, int Life, bool Serial, bool License, bool Ack, bool ReturnExit, int Order)[] AssetCatalog =
    [
        ("IDCARD", "Identity Card / Employee ID Card", "Accessory", "HR", "HR Admin", "IDC", 24, false, false, true, true, 10),
        ("LAPTOP", "Laptop / Desktop", "Asset", "Engineering", "Infrastructure Team", "LAP", 36, true, true, true, true, 20),
        ("MOBILE", "Mobile Phone", "Asset", "Engineering", "Infrastructure Team", "MOB", 24, true, false, true, true, 30),
        ("SIM", "SIM Card / Corporate Mobile Number", "Accessory", "Engineering", "IT", "SIM", 24, false, false, true, true, 40),
        ("MONITOR", "Monitor", "Asset", "Engineering", "Infrastructure Team", "MON", 60, true, false, true, true, 50),
        ("KEYBOARD", "Keyboard / Mouse", "Accessory", "Engineering", "Infrastructure Team", "KBM", 24, false, false, false, true, 60),
        ("HEADSET", "Headset", "Accessory", "Engineering", "Infrastructure Team", "HDS", 24, false, false, false, true, 70),
        ("DOCK", "Docking Station", "Asset", "Engineering", "Infrastructure Team", "DOK", 48, true, false, true, true, 80),
        ("PRINTER", "Printer", "Asset", "Engineering", "Infrastructure Team", "PRT", 60, true, false, false, false, 90),
        ("ACCESS", "Access Card", "Accessory", "Operations", "Admin", "ACC", 36, false, false, true, true, 100),
        ("KEYS", "Office Keys", "Accessory", "Operations", "Admin", "KEY", 60, false, false, true, true, 110),
        ("LOCKER", "Locker", "Asset", "Operations", "Admin", "LCK", 84, false, false, true, false, 120),
        ("DESK", "Desk / Workstation", "Asset", "Operations", "Admin", "DSK", 84, false, false, true, false, 130),
        ("CHAIR", "Office Chair", "Asset", "Operations", "Admin", "CHR", 60, false, false, true, false, 140),
        ("FURN", "Table / Furniture", "Asset", "Operations", "Admin", "FRN", 84, false, false, true, false, 150),
        ("VEHICLE", "Company Vehicle", "Asset", "Operations", "Admin", "VEH", 60, true, false, true, true, 160),
        ("VKEY", "Vehicle Key", "Accessory", "Operations", "Admin", "VKY", 60, false, false, true, true, 170),
        ("FUEL", "Fuel Card", "Accessory", "Finance", "Finance", "FUL", 36, false, false, true, true, 180),
        ("CCARD", "Corporate Credit Card", "Accessory", "Finance", "Finance", "CCD", 36, false, false, true, true, 190),
        ("SWLIC", "Software License", "Asset", "Engineering", "Infrastructure Team", "LIC", 12, false, true, true, true, 200),
        ("M365", "Microsoft 365 / Email Account", "Asset", "Engineering", "Infrastructure Team", "M365", 12, false, true, true, true, 210),
        ("VPN", "VPN Access", "Asset", "Engineering", "Infrastructure Team", "VPN", 12, false, true, true, true, 220),
        ("MFA", "Security Token / MFA Device", "Asset", "Engineering", "Infrastructure Team", "MFA", 36, true, false, true, true, 230),
        ("CCTV", "CCTV / Security Equipment", "Asset", "Operations", "Security", "CTV", 60, true, false, false, false, 240),
        ("BIO", "Biometric Device", "Asset", "Engineering", "IT", "BIO", 60, true, false, false, false, 250),
        ("PROJ", "Projector", "Asset", "Engineering", "Infrastructure Team", "PRJ", 60, true, false, true, false, 260),
        ("CAMERA", "Camera / Video Equipment", "Asset", "Engineering", "IT", "CAM", 48, true, false, true, true, 270),
        ("UNIFORM", "Company Uniform", "Accessory", "HR", "HR Admin", "UNI", 24, false, false, true, true, 280),
        ("PPE", "Safety Equipment / PPE", "Accessory", "Operations", "Admin", "PPE", 24, false, false, true, true, 290),
        ("TOOLS", "Tools / Equipment", "Asset", "Operations", "Facilities", "TLS", 60, true, false, true, true, 300),
        ("DOCS", "Company Documents / Files", "Accessory", "HR", "HR Admin", "DOC", 60, false, false, true, true, 310),
        ("OTHER", "Other / Custom Asset", "Accessory", "HR", "HR Admin", "OTH", 36, false, false, true, true, 320)
    ];

    async Task EnsureAssetsAsync(Company abs, Employee localAdmin, Employee? priya, long userId, CancellationToken cancellationToken)
    {
        var departments = await db.Departments.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var item in AssetCatalog)
        {
            if (await db.AssetCategories.IgnoreQueryFilters()
                .AnyAsync(row => row.CompanyId == abs.Id && row.CategoryCode == item.Code && !row.IsDeleted, cancellationToken))
                continue;
            var departmentId = departments.FirstOrDefault(row => row.Name == item.Dept)?.Id;
            db.AssetCategories.Add(new AssetCategory
            {
                PublicId = Stable($"ast-cat:{item.Code}"),
                CompanyId = abs.Id,
                CategoryCode = item.Code,
                CategoryName = item.Name,
                Description = $"Responsible: {item.Dept}",
                ItemType = item.ItemType,
                ResponsibleDepartmentId = departmentId,
                ResponsibleRole = item.Role,
                AssignmentMethod = "DepartmentQueue",
                CodePrefix = item.Prefix,
                DefaultAssetLifeMonths = item.Life,
                RequiresSerialNumber = item.Serial,
                IsLicensable = item.License,
                RequiresAcknowledgement = item.Ack,
                RequiresReturnOnExit = item.ReturnExit,
                DisplayOrder = item.Order,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
        }
        await db.SaveChangesAsync(cancellationToken);

        if (await db.Assets.IgnoreQueryFilters().AnyAsync(row => row.CompanyId == abs.Id && row.AssetCode == "LAP-0001" && !row.IsDeleted, cancellationToken))
            return;

        var categories = await db.AssetCategories.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        long Cat(string code) => categories.First(row => row.CategoryCode == code).Id;
        var chennai = await db.Branches.IgnoreQueryFilters()
            .Where(row => row.CompanyId == abs.Id && row.Name == "Chennai" && !row.IsDeleted)
            .Select(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        Asset AddAsset(string code, string name, string type, string category, string status, string? serial, string? brand, string? model, string condition = "Good")
        {
            var row = new Asset
            {
                PublicId = Stable($"ast:{code}"),
                CompanyId = abs.Id,
                AssetCategoryId = Cat(category),
                ItemType = type,
                AssetCode = code,
                AssetName = name,
                SerialNumber = serial,
                Brand = brand,
                ModelNumber = model,
                AssetStatus = status,
                AssetCondition = condition,
                BranchId = chennai == 0 ? null : chennai,
                CurrencyCode = "INR",
                CreatedDate = now,
                CreatedBy = userId
            };
            db.Assets.Add(row);
            return row;
        }

        var lap1 = AddAsset("LAP-0001", "Dell Latitude 5540", "Asset", "LAPTOP", "Allocated", "DL5540-ABS-001", "Dell", "Latitude 5540");
        var lap2 = AddAsset("LAP-0002", "HP EliteBook 840", "Asset", "LAPTOP", "Available", "HP840-ABS-002", "HP", "EliteBook 840 G10", "New");
        var lap3 = AddAsset("LAP-0003", "Lenovo ThinkPad T14", "Asset", "LAPTOP", "Under Maintenance", "LN-T14-ABS-003", "Lenovo", "ThinkPad T14", "Fair");
        var mob1 = AddAsset("MOB-0001", "Apple iPhone 14", "Asset", "MOBILE", "Allocated", "IMEI-490011223344", "Apple", "iPhone 14");
        var mon1 = AddAsset("MON-0001", "Dell P2422H", "Asset", "MONITOR", "Available", "MON-P2422-001", "Dell", "P2422H", "New");
        var kbm1 = AddAsset("KBM-0001", "Logitech MK270", "Accessory", "KEYBOARD", "Available", null, "Logitech", "MK270", "New");
        var hds1 = AddAsset("HDS-0001", "Jabra Evolve2 65", "Accessory", "HEADSET", "Allocated", null, "Jabra", "Evolve2 65");
        var lic1 = AddAsset("LIC-0001", "Microsoft 365 E3", "Asset", "SWLIC", "Allocated", null, "Microsoft", "365 E3");
        var acc1 = AddAsset("ACC-0001", "Office Access Card", "Accessory", "ACCESS", "Allocated", null, null, null);
        var idc1 = AddAsset("IDC-0001", "Employee ID Card", "Accessory", "IDCARD", "Allocated", null, null, null);
        await db.SaveChangesAsync(cancellationToken);

        db.AssetLicenses.Add(new AssetLicense
        {
            PublicId = Stable("ast-lic:LIC-0001"),
            CompanyId = abs.Id,
            AssetId = lic1.Id,
            LicenseType = "Subscription",
            Seats = 1,
            StartDate = today.AddMonths(-11),
            ExpiryDate = today.AddDays(18),
            Vendor = "Microsoft",
            CreatedDate = now,
            CreatedBy = userId
        });

        void Hist(Asset asset, string action, string? from, string? to, long? employee, string remarks, DateTime when) =>
            db.AssetHistories.Add(new AssetHistory
            {
                CompanyId = abs.Id,
                AssetId = asset.Id,
                ActionDate = when,
                Action = action,
                PreviousStatus = from,
                NewStatus = to,
                NewEmployeeId = employee,
                ProcessedByUserId = userId,
                Remarks = remarks,
                CreatedDate = when,
                CreatedBy = userId
            });

        Hist(lap1, "Created", null, "Available", null, "Asset added to the register.", now.AddDays(-40));
        Hist(lap1, "Allocated", "Available", "Allocated", localAdmin.Id, "Issued to Local Admin.", now.AddDays(-38));
        Hist(lap3, "Returned", "Allocated", "Under Maintenance", localAdmin.Id, "Screen hinge repair.", now.AddDays(-10));
        await db.SaveChangesAsync(cancellationToken);

        AssetRequest AddRequest(string number, Employee employee, string source, string status, DateTime requested, string? remarks, DateOnly? required = null)
        {
            var row = new AssetRequest
            {
                PublicId = Stable($"ast-req:{number}"),
                CompanyId = abs.Id,
                RequestNumber = number,
                EmployeeId = employee.Id,
                RequestSource = source,
                RequestedByUserId = userId,
                RequestedDate = requested,
                RequiredDate = required,
                ReportingManagerId = employee.ReportingManagerId,
                RequestStatus = status,
                Remarks = remarks,
                CreatedDate = requested,
                CreatedBy = userId
            };
            db.AssetRequests.Add(row);
            return row;
        }

        var reqDraft = AddRequest("AR-2026-0001", localAdmin, "Self", "Draft", now.AddDays(-2), "Need a second screen for reports.");
        var reqPending = AddRequest("AR-2026-0002", priya ?? localAdmin, "Self", "Pending Approval", now.AddDays(-4), "Headset for calls.");
        var reqReady = AddRequest("AR-2026-0003", localAdmin, "HR Onboarding", "Approved", now.AddDays(-6), "Spare laptop for travel.", today.AddDays(7));
        var reqWait = AddRequest("AR-2026-0004", priya ?? localAdmin, "Self", "Approved", now.AddDays(-12), "Projector for training room.", today.AddDays(-3));
        var reqDone = AddRequest("AR-2026-0005", localAdmin, "Self", "Fully Allocated", now.AddDays(-40), "Primary laptop.");
        var reqReject = AddRequest("AR-2026-0006", priya ?? localAdmin, "Self", "Rejected", now.AddDays(-20), "Corporate card for vendor visits.");
        reqReject.RejectionReason = "Finance cards are issued after probation.";
        reqReject.ApprovedByUserId = userId;
        reqReject.ApprovedDate = now.AddDays(-18);
        reqReady.ApprovedByUserId = userId;
        reqReady.ApprovedDate = now.AddDays(-5);
        reqWait.ApprovedByUserId = userId;
        reqWait.ApprovedDate = now.AddDays(-11);
        reqDone.ApprovedByUserId = userId;
        reqDone.ApprovedDate = now.AddDays(-39);
        await db.SaveChangesAsync(cancellationToken);

        AssetRequestItem AddLine(AssetRequest request, string category, int requested, int approved, int allocated, string fulfilment, string? purpose, DateOnly? eta = null, DateTime? chased = null, string? follow = null)
        {
            var row = new AssetRequestItem
            {
                PublicId = Stable($"ast-line:{request.RequestNumber}:{category}"),
                CompanyId = abs.Id,
                AssetRequestId = request.Id,
                AssetCategoryId = Cat(category),
                RequestedQuantity = requested,
                ApprovedQuantity = approved,
                AllocatedQuantity = allocated,
                FulfilmentStatus = fulfilment,
                Purpose = purpose,
                ExpectedAvailabilityDate = eta,
                LastFollowUpDate = chased,
                FollowUpRemarks = follow,
                CreatedDate = request.RequestedDate,
                CreatedBy = userId
            };
            db.AssetRequestItems.Add(row);
            return row;
        }

        AddLine(reqDraft, "MONITOR", 1, 0, 0, "Pending", "Dual monitor");
        AddLine(reqPending, "HEADSET", 1, 0, 0, "Pending", "Client calls");
        var readyLine = AddLine(reqReady, "LAPTOP", 1, 1, 0, "Ready to Allocate", "Travel spare");
        AddLine(reqWait, "PROJ", 1, 1, 0, "Awaiting Stock", "Training room", today.AddDays(-3), now.AddDays(-8), "On order / PO: PO-7781");
        var doneLine = AddLine(reqDone, "LAPTOP", 1, 1, 1, "Allocated", "Day-to-day work");
        AddLine(reqReject, "CCARD", 1, 0, 0, "Cancelled", "Vendor payments");
        await db.SaveChangesAsync(cancellationToken);

        void ReqHist(AssetRequest request, string action, string? from, string to, DateTime when, string? remarks = null) =>
            db.AssetRequestHistories.Add(new AssetRequestHistory
            {
                CompanyId = abs.Id,
                AssetRequestId = request.Id,
                Action = action,
                PreviousStatus = from,
                NewStatus = to,
                ProcessedByUserId = userId,
                Remarks = remarks,
                CreatedDate = when,
                CreatedBy = userId
            });

        ReqHist(reqDraft, "Created", null, "Draft", now.AddDays(-2));
        ReqHist(reqPending, "Submitted", "Draft", "Pending Approval", now.AddDays(-4));
        ReqHist(reqReady, "Approved", "Pending Approval", "Approved", now.AddDays(-5));
        ReqHist(reqWait, "Approved", "Pending Approval", "Approved", now.AddDays(-11));
        ReqHist(reqDone, "Approved", "Pending Approval", "Approved", now.AddDays(-39));
        ReqHist(reqDone, "Allocated", "Approved", "Fully Allocated", now.AddDays(-38));
        ReqHist(reqReject, "Rejected", "Pending Approval", "Rejected", now.AddDays(-18), reqReject.RejectionReason);
        await db.SaveChangesAsync(cancellationToken);

        AssetAllocation AddAlloc(Asset asset, Employee employee, string status, bool ack, bool current, DateTime allocated, long? lineId = null, DateTime? returnOn = null, string? returnReason = null)
        {
            var row = new AssetAllocation
            {
                PublicId = Stable($"ast-alloc:{asset.AssetCode}:{status}:{current}"),
                CompanyId = abs.Id,
                AssetId = asset.Id,
                EmployeeId = employee.Id,
                AssetRequestItemId = lineId,
                AllocatedDate = allocated,
                ConditionAtAllocation = "Good",
                AllocationStatus = status,
                IsCurrent = current,
                AllocatedByUserId = userId,
                EmployeeAcknowledged = ack,
                AcknowledgedDate = ack ? allocated.AddHours(6) : null,
                AcknowledgementText = ack ? "I confirm I have received this asset in the stated condition and will return it on request or at exit." : null,
                ReturnRequestDate = returnOn,
                ReturnRequestReason = returnReason,
                CreatedDate = allocated,
                CreatedBy = userId
            };
            db.AssetAllocations.Add(row);
            return row;
        }

        AddAlloc(lap1, localAdmin, "Allocated", true, true, now.AddDays(-38), doneLine.Id);
        AddAlloc(hds1, localAdmin, "Allocated", true, true, now.AddDays(-20));
        AddAlloc(lic1, localAdmin, "Allocated", true, true, now.AddDays(-15));
        if (priya is not null)
            AddAlloc(mob1, priya, "PendingAcknowledgement", false, true, now.AddDays(-3));
        if (priya is not null)
            AddAlloc(acc1, priya, "ReturnRequested", true, true, now.AddDays(-90), null, now.AddDays(-2), "No longer required");
        var idReturn = AddAlloc(idc1, localAdmin, "ReturnApproved", true, true, now.AddDays(-200), null, now.AddDays(-6), "Card reprint");
        idReturn.ReturnApprovedByUserId = userId;
        idReturn.ReturnApprovedDate = now.AddDays(-1);
        var oldLaptop = AddAlloc(lap3, localAdmin, "Returned", true, false, now.AddDays(-200));
        oldLaptop.ActualReturnDate = now.AddDays(-10);
        oldLaptop.ConditionAtReturn = "Fair";
        await db.SaveChangesAsync(cancellationToken);

        db.AssetReturns.Add(new AssetReturn
        {
            PublicId = Stable("ast-ret:LAP-0003"),
            CompanyId = abs.Id,
            AssetAllocationId = oldLaptop.Id,
            ReturnDate = now.AddDays(-10),
            ReceivedByUserId = userId,
            ConditionAtReturn = "Fair",
            ReturnStatus = "Under Maintenance",
            DamageDescription = "Screen hinge wear.",
            SendForMaintenance = true,
            Remarks = "Sent to vendor.",
            CreatedDate = now.AddDays(-10),
            CreatedBy = userId
        });
        await db.SaveChangesAsync(cancellationToken);
        _ = readyLine;
    }
}
