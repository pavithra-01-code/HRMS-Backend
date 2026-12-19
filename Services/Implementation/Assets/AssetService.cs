using Hrms.Access;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Assets;
using Hrms.Models.Common;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Interface;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Assets;

public sealed class AssetService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IWebHostEnvironment environment) : IAssetService
{
    static readonly HashSet<string> InvoiceExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".doc", ".docx"
    };

    public async Task<AssetAccessContextDto> GetAccessContextAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var ess = AccessRules.IsSelfServiceOnly(currentUser.IsSystemAdmin, currentUser.Roles);
        return new AssetAccessContextDto
        {
            Scope = actor.IsAdmin ? "Admin" : "Self",
            CanManageAssets = actor.IsAdmin,
            CanManageCategories = actor.IsAdmin,
            CanRequest = true,
            CanApprove = actor.CanApprove,
            CanAllocate = actor.IsAdmin,
            CanViewRegister = actor.IsAdmin,
            CanViewHistory = actor.IsAdmin,
            CanRequestForOthers = actor.IsAdmin,
            EmployeeId = actor.EmployeeId,
            DepartmentId = actor.DepartmentId,
            DepartmentName = actor.DepartmentName
        };
    }

    public async Task<AssetLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var companyId = actor.CompanyId;

        var categories = await db.AssetCategories.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.DisplayOrder).ThenBy(row => row.CategoryName)
            .Select(row => new AssetCategoryOptionDto
            {
                Id = row.Id,
                Name = row.CategoryName,
                Code = row.CategoryCode,
                ItemType = row.ItemType,
                IsLicensable = row.IsLicensable,
                DefaultAssetLifeMonths = row.DefaultAssetLifeMonths,
                CodePrefix = row.CodePrefix
            })
            .ToListAsync(cancellationToken);

        var available = await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.AssetStatus == AssetRules.Available)
            .GroupBy(row => row.AssetCategoryId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var availableMap = available.ToDictionary(row => row.Key, row => row.Count);
        foreach (var category in categories)
            category.AvailableCount = availableMap.GetValueOrDefault(category.Id);

        var employeesQuery = db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive);
        if (AccessRules.IsSelfServiceOnly(currentUser.IsSystemAdmin, currentUser.Roles) && actor.EmployeeId is long selfId)
            employeesQuery = employeesQuery.Where(row => row.Id == selfId);
        var employees = await employeesQuery
            .OrderBy(row => row.FirstName).ThenBy(row => row.LastName)
            .Select(row => new AssetOptionDto { Id = row.Id, Name = row.FirstName + " " + row.LastName, Code = row.EmployeeCode })
            .ToListAsync(cancellationToken);

        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Name)
            .Select(row => new AssetOptionDto { Id = row.Id, Name = row.Name, Code = row.Code })
            .ToListAsync(cancellationToken);

        var locations = await db.Branches.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .OrderBy(row => row.Name)
            .Select(row => new AssetOptionDto { Id = row.Id, Name = row.Name, Code = row.Code })
            .ToListAsync(cancellationToken);

        return new AssetLookupsDto
        {
            Categories = categories,
            Employees = employees,
            Departments = departments,
            Locations = locations,
            ItemTypes = AssetRules.ItemTypes,
            Statuses = AssetRules.Statuses,
            Conditions = AssetRules.Conditions,
            LicenseTypes = AssetRules.LicenseTypes,
            DepreciationMethods = AssetRules.DepreciationMethods,
            RequestStatuses = AssetRules.RequestStatuses,
            AllocationStatuses = AssetRules.AllocationStatuses,
            FollowUpReasons = AssetRules.FollowUpReasons
        };
    }

    public async Task<AssetDashboardKpiDto> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var companyId = (await ActorAsync(cancellationToken)).CompanyId;
        var soon = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));

        var assets = await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.ItemType, row.AssetStatus })
            .ToListAsync(cancellationToken);

        var pendingApproval = await db.AssetRequests.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && (row.RequestStatus == AssetRules.PendingApproval || row.RequestStatus == "Submitted"), cancellationToken);
        var awaiting = await db.AssetRequestItems.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.FulfilmentStatus == AssetRules.AwaitingStock, cancellationToken);
        var pendingAck = await db.AssetAllocations.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.IsCurrent && row.AllocationStatus == AssetRules.PendingAcknowledgement, cancellationToken);
        var licenses = await db.AssetLicenses.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.ExpiryDate != null && row.ExpiryDate <= soon, cancellationToken);

        return new AssetDashboardKpiDto
        {
            TotalAssets = assets.Count(row => row.ItemType == AssetRules.Asset),
            TotalAccessories = assets.Count(row => row.ItemType == AssetRules.Accessory),
            Available = assets.Count(row => row.AssetStatus == AssetRules.Available),
            Allocated = assets.Count(row => row.AssetStatus == AssetRules.Allocated),
            PendingApproval = pendingApproval,
            AwaitingStock = awaiting,
            PendingAcknowledgement = pendingAck,
            LicensesExpiringSoon = licenses
        };
    }

    public async Task<PagedResult<AssetCategoryListItemDto>> GetCategoriesAsync(AssetCategoryFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = (await ActorAsync(cancellationToken)).CompanyId;
        var query = db.AssetCategories.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (request.IsActive is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.ItemType)) query = query.Where(row => row.ItemType == request.ItemType);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            query = query.Where(row => row.CategoryName.Contains(term) || row.CategoryCode.Contains(term));
        }

        var rows = await query
            .OrderBy(row => row.DisplayOrder).ThenBy(row => row.CategoryName)
            .Select(row => new
            {
                row.Id,
                row.CategoryCode,
                row.CategoryName,
                row.Description,
                row.ItemType,
                row.ResponsibleDepartmentId,
                DepartmentName = row.ResponsibleDepartment != null ? row.ResponsibleDepartment.Name : null,
                row.ResponsibleRole,
                row.CodePrefix,
                row.DefaultAssetLifeMonths,
                row.RequiresSerialNumber,
                row.IsLicensable,
                row.RequiresAcknowledgement,
                row.RequiresReturnOnExit,
                row.IsActive
            })
            .ToListAsync(cancellationToken);

        var counts = await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .GroupBy(row => row.AssetCategoryId)
            .Select(group => new { group.Key, Total = group.Count(), Available = group.Count(row => row.AssetStatus == AssetRules.Available) })
            .ToListAsync(cancellationToken);
        var countMap = counts.ToDictionary(row => row.Key);

        var items = rows.Select(row =>
        {
            countMap.TryGetValue(row.Id, out var stock);
            return new AssetCategoryListItemDto
            {
                AssetCategoryId = row.Id,
                CategoryCode = row.CategoryCode,
                CategoryName = row.CategoryName,
                Description = row.Description,
                ItemType = row.ItemType,
                ResponsibleDepartmentId = row.ResponsibleDepartmentId,
                ResponsibleDepartmentName = row.DepartmentName,
                ResponsibleRole = row.ResponsibleRole,
                CodePrefix = row.CodePrefix,
                DefaultAssetLifeMonths = row.DefaultAssetLifeMonths,
                RequiresSerialNumber = row.RequiresSerialNumber,
                IsLicensable = row.IsLicensable,
                RequiresAcknowledgement = row.RequiresAcknowledgement,
                RequiresReturnOnExit = row.RequiresReturnOnExit,
                IsActive = row.IsActive,
                AssetCount = stock?.Total ?? 0,
                AvailableCount = stock?.Available ?? 0
            };
        }).ToList();

        return Page(items, request);
    }

    public async Task<AssetCategoryListItemDto> GetCategoryAsync(long categoryId, CancellationToken cancellationToken)
    {
        var page = await GetCategoriesAsync(new AssetCategoryFilterRequest { PageSize = 500 }, cancellationToken);
        return page.Items.FirstOrDefault(row => row.AssetCategoryId == categoryId)
            ?? throw new KeyNotFoundException("Asset category not found.");
    }

    public async Task<AssetCategoryListItemDto> CreateCategoryAsync(AssetCategoryUpsertRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireManage(actor);
        var name = RequireText(request.CategoryName, "Name", 150);
        var itemType = AssetRules.NormalizeItemType(request.ItemType);
        var code = string.IsNullOrWhiteSpace(request.CategoryCode)
            ? await UniqueCategoryCodeAsync(actor.CompanyId, request.CodePrefix, name, cancellationToken)
            : request.CategoryCode.Trim().ToUpperInvariant();
        if (await db.AssetCategories.AnyAsync(row => row.CompanyId == actor.CompanyId && row.CategoryCode == code, cancellationToken))
            throw new ProfileRuleException("A category with this code already exists.");

        var row = new AssetCategory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            CategoryCode = code,
            CategoryName = name,
            Description = Trim(request.Description, 500),
            ItemType = itemType,
            ResponsibleDepartmentId = request.ResponsibleDepartmentId,
            ResponsibleRole = Trim(request.ResponsibleRole, 80),
            AssignmentMethod = "DepartmentQueue",
            CodePrefix = Trim(request.CodePrefix, 10)?.ToUpperInvariant(),
            DefaultAssetLifeMonths = request.DefaultAssetLifeMonths,
            RequiresSerialNumber = request.RequiresSerialNumber,
            IsLicensable = request.IsLicensable,
            RequiresAcknowledgement = request.RequiresAcknowledgement,
            RequiresReturnOnExit = request.RequiresReturnOnExit,
            DisplayOrder = 400,
            IsActive = request.IsActive,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.AssetCategories.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return await GetCategoryAsync(row.Id, cancellationToken);
    }

    public async Task<AssetCategoryListItemDto> UpdateCategoryAsync(long categoryId, AssetCategoryUpsertRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireManage(actor);
        var row = await db.AssetCategories.FirstOrDefaultAsync(item => item.Id == categoryId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset category not found.");
        row.CategoryName = RequireText(request.CategoryName, "Name", 150);
        row.ItemType = AssetRules.NormalizeItemType(request.ItemType);
        row.Description = Trim(request.Description, 500);
        row.ResponsibleDepartmentId = request.ResponsibleDepartmentId;
        row.ResponsibleRole = Trim(request.ResponsibleRole, 80);
        row.CodePrefix = Trim(request.CodePrefix, 10)?.ToUpperInvariant();
        row.DefaultAssetLifeMonths = request.DefaultAssetLifeMonths;
        row.RequiresSerialNumber = request.RequiresSerialNumber;
        row.IsLicensable = request.IsLicensable;
        row.RequiresAcknowledgement = request.RequiresAcknowledgement;
        row.RequiresReturnOnExit = request.RequiresReturnOnExit;
        row.IsActive = request.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetCategoryAsync(row.Id, cancellationToken);
    }

    public async Task<PagedResult<AssetListItemDto>> GetAssetsAsync(AssetFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = (await ActorAsync(cancellationToken)).CompanyId;
        var query = db.Assets.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(request.ItemType)) query = query.Where(row => row.ItemType == request.ItemType);
        if (request.AssetCategoryId is > 0) query = query.Where(row => row.AssetCategoryId == request.AssetCategoryId);
        if (!string.IsNullOrWhiteSpace(request.AssetStatus)) query = query.Where(row => row.AssetStatus == request.AssetStatus);
        if (request.LocationId is > 0) query = query.Where(row => row.BranchId == request.LocationId);
        if (request.AvailableOnly)
        {
            query = query.Where(row => row.AssetStatus == AssetRules.Available
                && !db.AssetAllocations.Any(allocation => allocation.AssetId == row.Id && allocation.IsCurrent));
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            query = query.Where(row =>
                row.AssetName.Contains(term) || row.AssetCode.Contains(term) || (row.SerialNumber != null && row.SerialNumber.Contains(term)));
        }

        var rows = await query
            .OrderBy(row => row.AssetName)
            .Select(row => new
            {
                row.Id,
                row.AssetCode,
                row.AssetName,
                row.ItemType,
                row.AssetCategoryId,
                CategoryName = row.AssetCategory.CategoryName,
                row.SerialNumber,
                row.AssetStatus,
                LocationName = row.Branch != null ? row.Branch.Name : null,
                row.InvoiceFileId
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(row => row.Id).ToList();
        var assigned = await db.AssetAllocations.AsNoTracking()
            .Where(row => row.IsCurrent && ids.Contains(row.AssetId))
            .Select(row => new { row.AssetId, Name = row.Employee.FirstName + " " + row.Employee.LastName })
            .ToListAsync(cancellationToken);
        var assignedMap = assigned.ToDictionary(row => row.AssetId, row => row.Name);

        var licenses = await db.AssetLicenses.AsNoTracking()
            .Where(row => ids.Contains(row.AssetId))
            .Select(row => new { row.AssetId, row.ExpiryDate })
            .ToListAsync(cancellationToken);
        var licenseMap = licenses.ToDictionary(row => row.AssetId, row => row.ExpiryDate);

        var files = await db.FileStorages.AsNoTracking()
            .Where(row => rows.Select(item => item.InvoiceFileId).Contains(row.Id))
            .Select(row => new { row.Id, row.FileName })
            .ToListAsync(cancellationToken);
        var fileMap = files.ToDictionary(row => row.Id, row => row.FileName);

        var items = rows.Select(row => new AssetListItemDto
        {
            AssetId = row.Id,
            AssetCode = row.AssetCode,
            AssetName = row.AssetName,
            ItemType = row.ItemType,
            AssetCategoryId = row.AssetCategoryId,
            CategoryName = row.CategoryName,
            SerialNumber = row.SerialNumber,
            IsLicensed = licenseMap.ContainsKey(row.Id),
            LicenseExpiryDate = licenseMap.GetValueOrDefault(row.Id),
            AssignedEmployee = assignedMap.GetValueOrDefault(row.Id),
            AssetStatus = row.AssetStatus,
            LocationName = row.LocationName,
            InvoiceDocumentUrl = row.InvoiceFileId is long fileId ? $"/api/v1/assets/{row.Id}/invoice" : null,
            InvoiceDocumentName = row.InvoiceFileId is long id ? fileMap.GetValueOrDefault(id) : null
        }).ToList();

        return Page(items, request);
    }

    public async Task<AssetDetailDto> GetAssetAsync(long assetId, CancellationToken cancellationToken)
    {
        var companyId = (await ActorAsync(cancellationToken)).CompanyId;
        var row = await db.Assets.AsNoTracking()
            .Where(item => item.Id == assetId && item.CompanyId == companyId)
            .Select(item => new
            {
                item.Id,
                item.AssetCode,
                item.AssetName,
                item.ItemType,
                item.AssetCategoryId,
                CategoryName = item.AssetCategory.CategoryName,
                item.SerialNumber,
                item.AssetStatus,
                LocationName = item.Branch != null ? item.Branch.Name : null,
                item.InvoiceFileId,
                item.AssetTag,
                item.Brand,
                item.ModelNumber,
                item.AssetLifeMonths,
                item.DepreciationMethod,
                item.SalvageValue,
                item.DepreciationStartDate,
                item.VendorName,
                item.InvoiceNumber,
                item.PoNumber,
                item.PurchaseDate,
                item.PurchaseCost,
                item.WarrantyExpiryDate,
                item.AssetCondition,
                item.BranchId,
                item.Remarks
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Asset not found.");

        var license = await db.AssetLicenses.AsNoTracking().FirstOrDefaultAsync(item => item.AssetId == row.Id, cancellationToken);
        var assigned = await db.AssetAllocations.AsNoTracking()
            .Where(item => item.AssetId == row.Id && item.IsCurrent)
            .Select(item => item.Employee.FirstName + " " + item.Employee.LastName)
            .FirstOrDefaultAsync(cancellationToken);
        var fileName = row.InvoiceFileId is long fileId
            ? await db.FileStorages.AsNoTracking().Where(item => item.Id == fileId).Select(item => item.FileName).FirstOrDefaultAsync(cancellationToken)
            : null;
        var history = await db.AssetHistories.AsNoTracking()
            .Where(item => item.AssetId == row.Id)
            .OrderByDescending(item => item.ActionDate)
            .Select(item => new AssetHistoryItemDto
            {
                ActionDate = item.ActionDate,
                Action = item.Action,
                PreviousStatus = item.PreviousStatus,
                NewStatus = item.NewStatus,
                PreviousEmployeeName = item.PreviousEmployee != null ? item.PreviousEmployee.FirstName + " " + item.PreviousEmployee.LastName : null,
                NewEmployeeName = item.NewEmployee != null ? item.NewEmployee.FirstName + " " + item.NewEmployee.LastName : null,
                Remarks = item.Remarks
            })
            .ToListAsync(cancellationToken);

        return new AssetDetailDto
        {
            AssetId = row.Id,
            AssetCode = row.AssetCode,
            AssetName = row.AssetName,
            ItemType = row.ItemType,
            AssetCategoryId = row.AssetCategoryId,
            CategoryName = row.CategoryName,
            SerialNumber = row.SerialNumber,
            IsLicensed = license is not null,
            LicenseExpiryDate = license?.ExpiryDate,
            AssignedEmployee = assigned,
            AssetStatus = row.AssetStatus,
            LocationName = row.LocationName,
            InvoiceDocumentUrl = row.InvoiceFileId is null ? null : $"/api/v1/assets/{row.Id}/invoice",
            InvoiceDocumentName = fileName,
            AssetTag = row.AssetTag,
            Brand = row.Brand,
            ModelNumber = row.ModelNumber,
            AssetLifeMonths = row.AssetLifeMonths,
            DepreciationMethod = row.DepreciationMethod,
            SalvageValue = row.SalvageValue,
            DepreciationStartDate = row.DepreciationStartDate,
            LicenseType = license?.LicenseType,
            LicenseSeats = license?.Seats,
            LicenseStartDate = license?.StartDate,
            LicenseVendor = license?.Vendor,
            VendorName = row.VendorName,
            InvoiceNumber = row.InvoiceNumber,
            PoNumber = row.PoNumber,
            PurchaseDate = row.PurchaseDate,
            PurchaseCost = row.PurchaseCost,
            WarrantyExpiryDate = row.WarrantyExpiryDate,
            AssetCondition = row.AssetCondition,
            LocationId = row.BranchId,
            Remarks = row.Remarks,
            History = history
        };
    }

    public async Task<AssetDetailDto> CreateAssetAsync(AssetUpsertRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireManage(actor);
        var category = await db.AssetCategories.FirstOrDefaultAsync(row => row.Id == request.AssetCategoryId, cancellationToken)
            ?? throw new ProfileRuleException("Select a category.");
        var name = RequireText(request.AssetName, "Name", 200);
        var itemType = AssetRules.NormalizeItemType(request.ItemType);
        if (category.RequiresSerialNumber && string.IsNullOrWhiteSpace(request.SerialNumber) && itemType == AssetRules.Asset)
            throw new ProfileRuleException("Serial number is required for this category.");
        var status = string.IsNullOrWhiteSpace(request.AssetStatus) ? AssetRules.Available : request.AssetStatus.Trim();
        if (!AssetRules.Statuses.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new ProfileRuleException("Select a valid status.");
        if (string.Equals(status, AssetRules.Allocated, StringComparison.OrdinalIgnoreCase))
            status = AssetRules.Available;

        var quantity = itemType == AssetRules.Accessory && string.IsNullOrWhiteSpace(request.SerialNumber)
            ? Math.Clamp(request.Quantity <= 0 ? 1 : request.Quantity, 1, 50)
            : 1;
        var existingCodes = await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && row.AssetCategoryId == category.Id)
            .Select(row => row.AssetCode)
            .ToListAsync(cancellationToken);

        Asset? first = null;
        for (var i = 0; i < quantity; i++)
        {
            var code = AssetRules.NextCode(category.CodePrefix, existingCodes);
            existingCodes.Add(code);
            var row = BuildAsset(actor, category.Id, request, name, itemType, code, status);
            db.Assets.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            await UpsertLicenseAsync(actor, row, request, cancellationToken);
            AddHistory(actor, row.Id, "Created", null, row.AssetStatus, null, null, "Asset added to the register.");
            first ??= row;
        }
        await db.SaveChangesAsync(cancellationToken);
        await RefreshFulfilmentForCategoryAsync(actor.CompanyId, category.Id, cancellationToken);
        return await GetAssetAsync(first!.Id, cancellationToken);
    }

    public async Task<AssetDetailDto> UpdateAssetAsync(long assetId, AssetUpsertRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireManage(actor);
        var row = await db.Assets.FirstOrDefaultAsync(item => item.Id == assetId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset not found.");
        var previous = row.AssetStatus;
        ApplyAssetFields(row, request);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await UpsertLicenseAsync(actor, row, request, cancellationToken);
        if (!string.Equals(previous, row.AssetStatus, StringComparison.OrdinalIgnoreCase))
            AddHistory(actor, row.Id, "Updated", previous, row.AssetStatus, null, null, row.Remarks);
        await db.SaveChangesAsync(cancellationToken);
        await RefreshFulfilmentForCategoryAsync(actor.CompanyId, row.AssetCategoryId, cancellationToken);
        return await GetAssetAsync(row.Id, cancellationToken);
    }

    public async Task<AssetUploadedFileDto> UploadInvoiceAsync(Stream content, string? fileName, string? contentType, long fileSize, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireManage(actor);
        if (fileSize <= 0 || fileSize > 5_000_000)
            throw new ProfileRuleException("Invoice file must be 5 MB or smaller.");
        var extension = Path.GetExtension(fileName ?? "");
        if (!InvoiceExtensions.Contains(extension))
            throw new ProfileRuleException("Invoice must be a PDF, Word, or image file.");
        var safeName = string.IsNullOrWhiteSpace(fileName) ? $"invoice{extension}" : Path.GetFileName(fileName);
        if (safeName.Length > 260) safeName = safeName[..260];
        var publicId = Guid.NewGuid();
        var relative = Path.Combine("asset-invoices", $"{publicId:N}{extension}");
        var path = Path.Combine(environment.ContentRootPath, "App_Data", relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var file = File.Create(path))
            await content.CopyToAsync(file, cancellationToken);

        var stored = new FileStorage
        {
            PublicId = publicId,
            CompanyId = actor.CompanyId,
            StorageMode = "Local",
            ObjectKey = relative.Replace('\\', '/'),
            LocalRelativePath = relative.Replace('\\', '/'),
            FileName = safeName,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            FileSizeBytes = fileSize,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        return new AssetUploadedFileDto { FileId = stored.Id, Url = $"/api/v1/assets/files/{stored.PublicId}", FileName = safeName };
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> DownloadInvoiceAsync(long assetId, CancellationToken cancellationToken)
    {
        var asset = await db.Assets.AsNoTracking().FirstOrDefaultAsync(row => row.Id == assetId, cancellationToken)
            ?? throw new KeyNotFoundException("Asset not found.");
        if (asset.InvoiceFileId is not long fileId)
            throw new KeyNotFoundException("No invoice is attached.");
        var stored = await db.FileStorages.AsNoTracking().FirstOrDefaultAsync(row => row.Id == fileId, cancellationToken)
            ?? throw new KeyNotFoundException("Invoice file was not found.");
        var relative = stored.LocalRelativePath ?? stored.ObjectKey;
        var path = Path.Combine(environment.ContentRootPath, "App_Data", relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path)) throw new KeyNotFoundException("Invoice file was not found.");
        return (File.OpenRead(path), stored.ContentType ?? "application/octet-stream", stored.FileName);
    }

    public async Task<PagedResult<AssetRequestListItemDto>> GetRequestsAsync(AssetRequestFilterRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var companyId = actor.CompanyId;
        var query = db.AssetRequests.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (AccessRules.IsSelfServiceOnly(currentUser.IsSystemAdmin, currentUser.Roles))
        {
            if (actor.EmployeeId is not long selfId)
                return Page(new List<AssetRequestListItemDto>(), request);
            query = query.Where(row => row.EmployeeId == selfId);
        }
        if (!string.IsNullOrWhiteSpace(request.Status)) query = query.Where(row => row.RequestStatus == request.Status);
        if (request.ApprovalQueueOnly)
            query = query.Where(row => row.RequestStatus == AssetRules.PendingApproval || row.RequestStatus == "Submitted");
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            query = query.Where(row =>
                row.RequestNumber.Contains(term)
                || row.Employee.FirstName.Contains(term)
                || row.Employee.LastName.Contains(term)
                || row.Employee.EmployeeCode.Contains(term));
        }

        var rows = await query
            .OrderByDescending(row => row.RequestedDate)
            .Select(row => new
            {
                row.Id,
                row.RequestNumber,
                row.EmployeeId,
                EmployeeCode = row.Employee.EmployeeCode,
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                ManagerName = row.ReportingManager != null ? row.ReportingManager.FirstName + " " + row.ReportingManager.LastName : null,
                row.RequestSource,
                row.RequestStatus,
                row.RequestedDate
            })
            .ToListAsync(cancellationToken);

        var qty = await db.AssetRequestItems.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .GroupBy(row => row.AssetRequestId)
            .Select(group => new { group.Key, Requested = group.Sum(item => item.RequestedQuantity), Allocated = group.Sum(item => item.AllocatedQuantity) })
            .ToListAsync(cancellationToken);
        var qtyMap = qty.ToDictionary(row => row.Key);

        var items = rows.Select(row =>
        {
            qtyMap.TryGetValue(row.Id, out var numbers);
            return new AssetRequestListItemDto
            {
                AssetRequestId = row.Id,
                RequestNumber = row.RequestNumber,
                EmployeeId = row.EmployeeId,
                EmployeeCode = row.EmployeeCode,
                EmployeeName = row.EmployeeName,
                ReportingManagerName = row.ManagerName,
                RequestSource = row.RequestSource,
                RequestedQuantity = numbers?.Requested ?? 0,
                AllocatedQuantity = numbers?.Allocated ?? 0,
                RequestStatus = row.RequestStatus,
                RequestedDate = row.RequestedDate
            };
        }).ToList();
        return Page(items, request);
    }

    public async Task<AssetRequestDetailDto> GetRequestAsync(long requestId, CancellationToken cancellationToken)
    {
        var list = await GetRequestsAsync(new AssetRequestFilterRequest { PageSize = 500 }, cancellationToken);
        var header = list.Items.FirstOrDefault(row => row.AssetRequestId == requestId)
            ?? throw new KeyNotFoundException("Request not found.");
        var request = await db.AssetRequests.AsNoTracking().FirstAsync(row => row.Id == requestId, cancellationToken);
        var lines = await db.AssetRequestItems.AsNoTracking()
            .Where(row => row.AssetRequestId == requestId)
            .Select(row => new { row.Id, row.AssetCategoryId, CategoryName = row.AssetCategory.CategoryName, row.RequestedQuantity, row.ApprovedQuantity, row.AllocatedQuantity, row.Purpose, row.FulfilmentStatus })
            .ToListAsync(cancellationToken);
        var available = await AvailableByCategoryAsync(request.CompanyId, cancellationToken);
        return new AssetRequestDetailDto
        {
            AssetRequestId = header.AssetRequestId,
            RequestNumber = header.RequestNumber,
            EmployeeId = header.EmployeeId,
            EmployeeCode = header.EmployeeCode,
            EmployeeName = header.EmployeeName,
            ReportingManagerName = header.ReportingManagerName,
            RequestSource = header.RequestSource,
            RequestedQuantity = header.RequestedQuantity,
            AllocatedQuantity = header.AllocatedQuantity,
            RequestStatus = header.RequestStatus,
            RequestedDate = header.RequestedDate,
            RequiredDate = request.RequiredDate,
            Remarks = request.Remarks,
            Items = lines.Select(row => new AssetRequestItemDto
            {
                AssetRequestItemId = row.Id,
                AssetCategoryId = row.AssetCategoryId,
                CategoryName = row.CategoryName,
                RequestedQuantity = row.RequestedQuantity,
                ApprovedQuantity = row.ApprovedQuantity,
                AllocatedQuantity = row.AllocatedQuantity,
                AvailableQuantity = available.GetValueOrDefault(row.AssetCategoryId),
                Purpose = row.Purpose,
                FulfilmentStatus = row.FulfilmentStatus
            }).ToList()
        };
    }

    public async Task<AssetRequestDetailDto> SaveRequestAsync(AssetRequestUpsertRequest request, bool submit, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (request.Items.Count == 0) throw new ProfileRuleException("Add at least one request line.");
        var employeeId = actor.IsAdmin && request.EmployeeId > 0 ? request.EmployeeId : actor.EmployeeId
            ?? throw new ProfileRuleException("Your user is not linked to an employee.");
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.Id == employeeId, cancellationToken)
            ?? throw new ProfileRuleException("Employee was not found.");
        var source = actor.IsAdmin && actor.EmployeeId != employeeId ? "HR Onboarding" : "Self";
        if (!string.IsNullOrWhiteSpace(request.RequestSource) && AssetRules.RequestSources.Contains(request.RequestSource))
            source = request.RequestSource;

        AssetRequest row;
        if (request.AssetRequestId > 0)
        {
            row = await db.AssetRequests.FirstOrDefaultAsync(item => item.Id == request.AssetRequestId, cancellationToken)
                ?? throw new KeyNotFoundException("Request not found.");
            if (row.RequestStatus != AssetRules.Draft)
                throw new ProfileRuleException("Only draft requests can be edited.");
            row.EmployeeId = employee.Id;
            row.ReportingManagerId = employee.ReportingManagerId;
            row.RequiredDate = request.RequiredDate;
            row.Remarks = Trim(request.Remarks, 1000);
            row.RequestSource = source;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = actor.UserId;
            var existing = await db.AssetRequestItems.Where(item => item.AssetRequestId == row.Id).ToListAsync(cancellationToken);
            db.AssetRequestItems.RemoveRange(existing);
        }
        else
        {
            row = new AssetRequest
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                RequestNumber = await NextRequestNumberAsync(actor.CompanyId, cancellationToken),
                EmployeeId = employee.Id,
                RequestSource = source,
                RequestedByUserId = actor.UserId,
                RequestedDate = DateTime.UtcNow,
                RequiredDate = request.RequiredDate,
                ReportingManagerId = employee.ReportingManagerId,
                RequestStatus = AssetRules.Draft,
                Remarks = Trim(request.Remarks, 1000),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.AssetRequests.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            AddRequestHistory(actor, row.Id, "Created", null, AssetRules.Draft, null);
        }

        foreach (var line in request.Items)
        {
            if (line.AssetCategoryId <= 0) throw new ProfileRuleException("Select a category for each line.");
            db.AssetRequestItems.Add(new AssetRequestItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                AssetRequestId = row.Id,
                AssetCategoryId = line.AssetCategoryId,
                RequestedQuantity = Math.Max(1, line.RequestedQuantity),
                ApprovedQuantity = 0,
                AllocatedQuantity = 0,
                FulfilmentStatus = "Pending",
                Purpose = Trim(line.Purpose, 500),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            });
        }

        if (submit)
        {
            row.RequestStatus = AssetRules.PendingApproval;
            AddRequestHistory(actor, row.Id, "Submitted", AssetRules.Draft, AssetRules.PendingApproval, row.Remarks);
        }
        await db.SaveChangesAsync(cancellationToken);
        return await GetRequestAsync(row.Id, cancellationToken);
    }

    public async Task<AssetRequestDetailDto> ApproveRequestAsync(long requestId, AssetApprovalDecisionRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireApprove(actor);
        var row = await db.AssetRequests.FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken)
            ?? throw new KeyNotFoundException("Request not found.");
        if (!AssetRules.IsAwaitingApproval(row.RequestStatus))
            throw new ProfileRuleException("This request is not waiting for approval.");
        var lines = await db.AssetRequestItems.Where(item => item.AssetRequestId == row.Id).ToListAsync(cancellationToken);
        var available = await AvailableByCategoryAsync(row.CompanyId, cancellationToken);
        foreach (var line in lines)
        {
            var approved = request.Items.FirstOrDefault(item => item.AssetRequestItemId == line.Id)?.ApprovedQuantity ?? line.RequestedQuantity;
            line.ApprovedQuantity = Math.Max(0, approved);
            line.FulfilmentStatus = line.ApprovedQuantity == 0
                ? "Cancelled"
                : available.GetValueOrDefault(line.AssetCategoryId) > 0 ? AssetRules.ReadyToAllocate : AssetRules.AwaitingStock;
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = actor.UserId;
        }
        row.RequestStatus = AssetRules.Approved;
        row.ApprovedByUserId = actor.UserId;
        row.ApprovedDate = DateTime.UtcNow;
        row.Remarks = Trim(request.Remarks, 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        AddRequestHistory(actor, row.Id, "Approved", AssetRules.PendingApproval, AssetRules.Approved, request.Remarks);
        await db.SaveChangesAsync(cancellationToken);
        return await GetRequestAsync(row.Id, cancellationToken);
    }

    public async Task<AssetRequestDetailDto> RejectRequestAsync(long requestId, AssetApprovalDecisionRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireApprove(actor);
        var row = await db.AssetRequests.FirstOrDefaultAsync(item => item.Id == requestId, cancellationToken)
            ?? throw new KeyNotFoundException("Request not found.");
        if (!AssetRules.IsAwaitingApproval(row.RequestStatus))
            throw new ProfileRuleException("This request is not waiting for approval.");
        var reason = RequireText(request.RejectionReason ?? request.Remarks, "Rejection reason", 1000);
        row.RequestStatus = AssetRules.Rejected;
        row.RejectionReason = reason;
        row.ApprovedByUserId = actor.UserId;
        row.ApprovedDate = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        var lines = await db.AssetRequestItems.Where(item => item.AssetRequestId == row.Id).ToListAsync(cancellationToken);
        foreach (var line in lines) line.FulfilmentStatus = "Cancelled";
        AddRequestHistory(actor, row.Id, "Rejected", AssetRules.PendingApproval, AssetRules.Rejected, reason);
        await db.SaveChangesAsync(cancellationToken);
        return await GetRequestAsync(row.Id, cancellationToken);
    }

    public async Task<PagedResult<AssetFulfilmentItemDto>> GetFulfilmentQueueAsync(AssetFulfilmentFilterRequest request, CancellationToken cancellationToken)
    {
        var companyId = (await ActorAsync(cancellationToken)).CompanyId;
        var waiting = request.AwaitingStockOnly;
        var status = waiting ? AssetRules.AwaitingStock : AssetRules.ReadyToAllocate;
        var rows = await db.AssetRequestItems.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.FulfilmentStatus == status)
            .Select(row => new
            {
                row.Id,
                row.AssetRequestId,
                RequestNumber = row.AssetRequest.RequestNumber,
                EmployeeId = row.AssetRequest.EmployeeId,
                row.AssetCategoryId,
                CategoryName = row.AssetCategory.CategoryName,
                ItemType = row.AssetCategory.ItemType,
                Pending = row.ApprovedQuantity - row.AllocatedQuantity,
                row.FulfilmentStatus,
                row.ExpectedAvailabilityDate,
                row.LastFollowUpDate,
                row.FollowUpRemarks,
                row.AssetRequest.RequestedDate
            })
            .ToListAsync(cancellationToken);

        var employees = await db.Employees.AsNoTracking()
            .Where(row => rows.Select(item => item.EmployeeId).Contains(row.Id))
            .Select(row => new { row.Id, Name = row.FirstName + " " + row.LastName })
            .ToListAsync(cancellationToken);
        var names = employees.ToDictionary(row => row.Id, row => row.Name);
        var available = await AvailableByCategoryAsync(companyId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var items = rows.Select(row => new AssetFulfilmentItemDto
        {
            AssetRequestItemId = row.Id,
            AssetRequestId = row.AssetRequestId,
            RequestNumber = row.RequestNumber,
            EmployeeName = names.GetValueOrDefault(row.EmployeeId, "—"),
            AssetCategoryId = row.AssetCategoryId,
            CategoryName = row.CategoryName,
            ItemType = row.ItemType,
            PendingQuantity = Math.Max(0, row.Pending),
            AvailableQuantity = available.GetValueOrDefault(row.AssetCategoryId),
            FulfilmentStatus = row.FulfilmentStatus,
            ExpectedAvailabilityDate = row.ExpectedAvailabilityDate,
            LastFollowUpDate = row.LastFollowUpDate,
            FollowUpRemarks = row.FollowUpRemarks,
            AgeingDays = Math.Max(0, (int)(DateTime.UtcNow - row.RequestedDate).TotalDays),
            IsEtaOverdue = row.ExpectedAvailabilityDate is DateOnly eta && eta < today
        }).ToList();
        return Page(items, request);
    }

    public async Task<AssetFulfilmentItemDto> RecordFollowUpAsync(long requestItemId, AssetFollowUpRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var row = await db.AssetRequestItems.FirstOrDefaultAsync(item => item.Id == requestItemId, cancellationToken)
            ?? throw new KeyNotFoundException("Fulfilment line not found.");
        row.ExpectedAvailabilityDate = request.ExpectedAvailabilityDate;
        row.LastFollowUpDate = DateTime.UtcNow;
        row.FollowUpRemarks = Trim(AssetRules.CombineFollowUp(request.FollowUpReason, request.FollowUpRemarks), 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        var page = await GetFulfilmentQueueAsync(new AssetFulfilmentFilterRequest { PageSize = 500, AwaitingStockOnly = true }, cancellationToken);
        return page.Items.FirstOrDefault(item => item.AssetRequestItemId == requestItemId)
            ?? throw new KeyNotFoundException("Fulfilment line not found.");
    }

    public async Task<PagedResult<AssetAllocationListItemDto>> GetAllocationsAsync(AssetAllocationFilterRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var companyId = actor.CompanyId;
        var query = db.AssetAllocations.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (AccessRules.IsSelfServiceOnly(currentUser.IsSystemAdmin, currentUser.Roles))
        {
            if (actor.EmployeeId is not long selfId)
                return Page(new List<AssetAllocationListItemDto>(), request);
            query = query.Where(row => row.EmployeeId == selfId);
        }
        if (request.EmployeeId is > 0)
            query = query.Where(row => row.EmployeeId == request.EmployeeId);
        if (request.EmployeePublicId is Guid employeePublicId && employeePublicId != Guid.Empty)
            query = query.Where(row => row.Employee.PublicId == employeePublicId);
        if (request.CurrentOnly)
            query = query.Where(row => row.IsCurrent);
        if (!string.IsNullOrWhiteSpace(request.Status)) query = query.Where(row => row.AllocationStatus == request.Status);
        if (request.ReturnQueueOnly)
            query = query.Where(row => row.AllocationStatus == AssetRules.ReturnRequested || row.AllocationStatus == AssetRules.ReturnApproved);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm;
            query = query.Where(row =>
                row.Asset.AssetName.Contains(term)
                || row.Asset.AssetCode.Contains(term)
                || row.Employee.FirstName.Contains(term)
                || row.Employee.LastName.Contains(term));
        }

        var items = await query
            .OrderByDescending(row => row.AllocatedDate)
            .Select(row => new AssetAllocationListItemDto
            {
                AssetAllocationId = row.Id,
                AllocationPublicId = row.PublicId,
                AssetId = row.AssetId,
                AssetCode = row.Asset.AssetCode,
                AssetName = row.Asset.AssetName,
                CategoryName = row.Asset.AssetCategory != null ? row.Asset.AssetCategory.CategoryName : null,
                SerialNumber = row.Asset.SerialNumber,
                Brand = row.Asset.Brand,
                ModelNumber = row.Asset.ModelNumber,
                EmployeeId = row.EmployeeId,
                EmployeePublicId = row.Employee.PublicId,
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                EmployeeCode = row.Employee.EmployeeCode,
                AllocatedDate = row.AllocatedDate,
                ExpectedReturnDate = row.ExpectedReturnDate,
                ConditionAtAllocation = row.ConditionAtAllocation,
                AllocationStatus = row.AllocationStatus,
                EmployeeAcknowledged = row.EmployeeAcknowledged,
                AcknowledgedDate = row.AcknowledgedDate,
                IsCurrent = row.IsCurrent,
                ReturnRequestDate = row.ReturnRequestDate,
                ReturnRequestReason = row.ReturnRequestReason,
                Remarks = row.Remarks
            })
            .ToListAsync(cancellationToken);
        return Page(items, request);
    }

    public Task<PagedResult<AssetAllocationListItemDto>> GetReturnsAsync(AssetAllocationFilterRequest request, CancellationToken cancellationToken)
    {
        request.ReturnQueueOnly = true;
        return GetAllocationsAsync(request, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> AllocateAsync(AssetAllocationCreateRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var line = await db.AssetRequestItems.FirstOrDefaultAsync(row => row.Id == request.AssetRequestItemId, cancellationToken)
            ?? throw new ProfileRuleException("Request line was not found.");
        var header = await db.AssetRequests.FirstAsync(row => row.Id == line.AssetRequestId, cancellationToken);
        return await AllocateCoreAsync(actor, request.AssetId, header.EmployeeId, line, request.ConditionAtAllocation, request.ExpectedReturnDate, request.Remarks, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> AllocateAdHocAsync(AssetAdHocAllocationCreateRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var employeeId = await ResolveEmployeeIdAsync(actor.CompanyId, request.EmployeeId, request.EmployeePublicId, cancellationToken);
        return await AllocateCoreAsync(
            actor,
            request.AssetId,
            employeeId,
            null,
            request.ConditionAtAllocation,
            request.ExpectedReturnDate,
            request.Remarks,
            cancellationToken,
            request.RequiresAcknowledgement);
    }

    public async Task<IReadOnlyList<AssetAllocationListItemDto>> AssignOnboardingAsync(AssetOnboardingAssignRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        if (request.AssetIds is null || request.AssetIds.Count == 0)
            throw new ProfileRuleException("Select at least one asset.");
        var employeeId = await ResolveEmployeeIdAsync(actor.CompanyId, request.EmployeeId, request.EmployeePublicId, cancellationToken);
        var results = new List<AssetAllocationListItemDto>();
        foreach (var assetId in request.AssetIds.Distinct())
        {
            results.Add(await AllocateCoreAsync(
                actor,
                assetId,
                employeeId,
                null,
                request.ConditionAtAllocation,
                request.ExpectedReturnDate,
                request.Remarks,
                cancellationToken,
                request.RequiresAcknowledgement));
        }
        return results;
    }

    public async Task<AssetAllocationListItemDto> AssignOnboardingCustomAsync(AssetOnboardingCustomAssignRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        RequireManage(actor);
        var employeeId = await ResolveEmployeeIdAsync(actor.CompanyId, request.EmployeeId, request.EmployeePublicId, cancellationToken);
        var category = await db.AssetCategories.FirstOrDefaultAsync(
                row => row.Id == request.AssetCategoryId && row.CompanyId == actor.CompanyId && row.IsActive,
                cancellationToken)
            ?? throw new ProfileRuleException("Select a category.");
        var name = RequireText(request.AssetName, "Asset name", 200);
        var itemType = AssetRules.NormalizeItemType(string.IsNullOrWhiteSpace(request.ItemType) ? category.ItemType : request.ItemType);
        if (category.RequiresSerialNumber && string.IsNullOrWhiteSpace(request.SerialNumber) && itemType == AssetRules.Asset)
            throw new ProfileRuleException("Serial number is required for this category.");

        var existingCodes = await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && row.AssetCategoryId == category.Id)
            .Select(row => row.AssetCode)
            .ToListAsync(cancellationToken);
        var code = AssetRules.NextCode(category.CodePrefix, existingCodes);
        var upsert = new AssetUpsertRequest
        {
            ItemType = itemType,
            AssetCategoryId = category.Id,
            AssetName = name,
            AssetTag = request.AssetTag,
            Brand = request.Brand,
            ModelNumber = request.ModelNumber,
            SerialNumber = request.SerialNumber,
            AssetStatus = AssetRules.Available,
            AssetCondition = string.IsNullOrWhiteSpace(request.ConditionAtAllocation) ? "Good" : request.ConditionAtAllocation.Trim(),
            LocationId = request.LocationId,
            Remarks = Trim(request.Remarks, 1000)
        };
        var asset = BuildAsset(actor, category.Id, upsert, name, itemType, code, AssetRules.Available);
        db.Assets.Add(asset);
        await db.SaveChangesAsync(cancellationToken);
        AddHistory(actor, asset.Id, "Created", null, AssetRules.Available, null, null, "Custom onboarding asset created.");
        await db.SaveChangesAsync(cancellationToken);

        return await AllocateCoreAsync(
            actor,
            asset.Id,
            employeeId,
            null,
            request.ConditionAtAllocation,
            request.ExpectedReturnDate,
            request.Remarks,
            cancellationToken,
            request.RequiresAcknowledgement);
    }

    public async Task<AssetOnboardingSummaryDto> GetEmployeeAllocationSummaryAsync(long? employeeId, Guid? employeePublicId, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var resolved = await ResolveEmployeeIdAsync(actor.CompanyId, employeeId ?? 0, employeePublicId, cancellationToken);
        var current = await db.AssetAllocations.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && row.EmployeeId == resolved && row.IsCurrent)
            .Select(row => new { row.AllocationStatus, row.EmployeeAcknowledged })
            .ToListAsync(cancellationToken);
        var available = await db.Assets.AsNoTracking()
            .CountAsync(row => row.CompanyId == actor.CompanyId && row.AssetStatus == AssetRules.Available, cancellationToken);
        return new AssetOnboardingSummaryDto
        {
            Assigned = current.Count,
            PendingAcknowledgement = current.Count(row =>
                !row.EmployeeAcknowledged && row.AllocationStatus == AssetRules.PendingAcknowledgement),
            Acknowledged = current.Count(row => row.EmployeeAcknowledged || row.AllocationStatus == AssetRules.Allocated),
            AvailableInventory = available
        };
    }

    public async Task<AssetAllocationListItemDto> CancelPendingAllocationAsync(long allocationId, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var row = await db.AssetAllocations.FirstOrDefaultAsync(item => item.Id == allocationId && item.CompanyId == actor.CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Allocation not found.");
        if (!row.IsCurrent)
            throw new ProfileRuleException("This allocation is no longer active.");
        if (row.EmployeeAcknowledged)
            throw new ProfileRuleException("Acknowledged allocations cannot be removed. Start a return instead.");
        if (row.AllocationStatus is not (AssetRules.PendingAcknowledgement or AssetRules.Allocated))
            throw new ProfileRuleException("Only pending or newly allocated assets can be removed.");

        var asset = await db.Assets.FirstAsync(item => item.Id == row.AssetId, cancellationToken);
        var previous = asset.AssetStatus;
        row.IsCurrent = false;
        row.AllocationStatus = "Cancelled";
        row.ActualReturnDate = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        asset.AssetStatus = AssetRules.Available;
        asset.ModifiedDate = DateTime.UtcNow;
        asset.ModifiedBy = actor.UserId;
        AddHistory(actor, asset.Id, "AssignmentCancelled", previous, AssetRules.Available, row.EmployeeId, null, row.Remarks);
        await db.SaveChangesAsync(cancellationToken);
        await RefreshFulfilmentForCategoryAsync(actor.CompanyId, asset.AssetCategoryId, cancellationToken);
        return await AllocationDtoAsync(row.Id, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> TransferAsync(long allocationId, AssetTransferRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var current = await db.AssetAllocations.FirstOrDefaultAsync(row => row.Id == allocationId, cancellationToken)
            ?? throw new KeyNotFoundException("Allocation not found.");
        if (!current.IsCurrent || !AssetRules.IsCurrentHeld(current.AllocationStatus))
            throw new ProfileRuleException("This allocation cannot be transferred.");
        if (request.ToEmployeeId <= 0 || request.ToEmployeeId == current.EmployeeId)
            throw new ProfileRuleException("Select a different employee.");
        var asset = await db.Assets.FirstAsync(row => row.Id == current.AssetId, cancellationToken);
        current.IsCurrent = false;
        current.AllocationStatus = AssetRules.TransferredOut;
        current.ActualReturnDate = DateTime.UtcNow;
        current.ModifiedDate = DateTime.UtcNow;
        current.ModifiedBy = actor.UserId;

        var next = NewAllocation(actor, asset.Id, request.ToEmployeeId, current.AssetRequestItemId, request.ConditionAtTransfer, null, request.TransferReason);
        next.AllocationStatus = AssetRules.Transferred;
        db.AssetAllocations.Add(next);
        AddHistory(actor, asset.Id, "Transferred", asset.AssetStatus, asset.AssetStatus, current.EmployeeId, request.ToEmployeeId, request.TransferReason);
        await db.SaveChangesAsync(cancellationToken);
        return await AllocationDtoAsync(next.Id, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> ApproveReturnAsync(long allocationId, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var row = await db.AssetAllocations.FirstOrDefaultAsync(item => item.Id == allocationId, cancellationToken)
            ?? throw new KeyNotFoundException("Allocation not found.");
        if (row.AllocationStatus != AssetRules.ReturnRequested)
            throw new ProfileRuleException("This return is not waiting for approval.");
        row.AllocationStatus = AssetRules.ReturnApproved;
        row.ReturnApprovedByUserId = actor.UserId;
        row.ReturnApprovedDate = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await AllocationDtoAsync(row.Id, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> RejectReturnAsync(long allocationId, AssetReturnDecisionRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var row = await db.AssetAllocations.FirstOrDefaultAsync(item => item.Id == allocationId, cancellationToken)
            ?? throw new KeyNotFoundException("Allocation not found.");
        if (row.AllocationStatus != AssetRules.ReturnRequested)
            throw new ProfileRuleException("This return is not waiting for approval.");
        row.AllocationStatus = row.EmployeeAcknowledged ? AssetRules.Allocated : AssetRules.PendingAcknowledgement;
        row.ReturnRejectionReason = RequireText(request.RejectionReason, "Reason", 1000);
        row.ReturnRequestDate = null;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await AllocationDtoAsync(row.Id, cancellationToken);
    }

    public async Task<AssetAllocationListItemDto> ReceiveReturnAsync(long allocationId, AssetReturnReceiveRequest request, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireAllocate(actor);
        var row = await db.AssetAllocations.FirstOrDefaultAsync(item => item.Id == allocationId, cancellationToken)
            ?? throw new KeyNotFoundException("Allocation not found.");
        if (!AssetRules.CanReceive(row.AllocationStatus))
            throw new ProfileRuleException("This allocation cannot be received yet.");
        var asset = await db.Assets.FirstAsync(item => item.Id == row.AssetId, cancellationToken);
        var previous = asset.AssetStatus;
        var nextStatus = request.SendForMaintenance
            ? AssetRules.UnderMaintenance
            : (string.IsNullOrWhiteSpace(request.ReturnStatus) ? AssetRules.Available : request.ReturnStatus.Trim());
        if (!AssetRules.Statuses.Contains(nextStatus, StringComparer.OrdinalIgnoreCase))
            throw new ProfileRuleException("Select a valid asset status.");

        row.IsCurrent = false;
        row.AllocationStatus = AssetRules.Returned;
        row.ActualReturnDate = DateTime.UtcNow;
        row.ConditionAtReturn = string.IsNullOrWhiteSpace(request.ConditionAtReturn) ? "Good" : request.ConditionAtReturn.Trim();
        row.RecoveryCost = request.RecoveryCost;
        row.Remarks = Trim(request.Remarks, 1000);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        asset.AssetStatus = nextStatus;
        asset.AssetCondition = row.ConditionAtReturn;
        asset.ModifiedDate = DateTime.UtcNow;
        asset.ModifiedBy = actor.UserId;
        db.AssetReturns.Add(new AssetReturn
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            AssetAllocationId = row.Id,
            ReturnDate = DateTime.UtcNow,
            ReceivedByUserId = actor.UserId,
            ConditionAtReturn = row.ConditionAtReturn!,
            ReturnStatus = nextStatus,
            DamageDescription = Trim(request.DamageDescription, 1000),
            RecoveryCost = request.RecoveryCost,
            SendForMaintenance = request.SendForMaintenance,
            Remarks = Trim(request.Remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        if (row.AssetRequestItemId is long lineId)
        {
            var line = await db.AssetRequestItems.FirstOrDefaultAsync(item => item.Id == lineId, cancellationToken);
            if (line is not null)
                await RefreshFulfilmentForCategoryAsync(actor.CompanyId, line.AssetCategoryId, cancellationToken);
        }
        else
            await RefreshFulfilmentForCategoryAsync(actor.CompanyId, asset.AssetCategoryId, cancellationToken);
        AddHistory(actor, asset.Id, "Returned", previous, nextStatus, row.EmployeeId, null, request.Remarks);
        await db.SaveChangesAsync(cancellationToken);
        return await AllocationDtoAsync(row.Id, cancellationToken);
    }

    async Task<AssetAllocationListItemDto> AllocateCoreAsync(
        Actor actor, long assetId, long employeeId, AssetRequestItem? line,
        string? condition, DateOnly? expectedReturn, string? remarks, CancellationToken cancellationToken,
        bool requiresAcknowledgement = true)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(row => row.Id == assetId && row.CompanyId == actor.CompanyId, cancellationToken)
            ?? throw new ProfileRuleException("Select an available asset.");
        if (!AssetRules.IsAllocatable(asset.AssetStatus))
            throw new ProfileRuleException("That unit is not available.");
        if (await db.AssetAllocations.AnyAsync(row => row.AssetId == asset.Id && row.IsCurrent, cancellationToken))
            throw new ProfileRuleException("That asset is already allocated.");
        if (line is not null && asset.AssetCategoryId != line.AssetCategoryId)
            throw new ProfileRuleException("Choose an asset from the requested category.");
        if (line is not null && line.ApprovedQuantity - line.AllocatedQuantity <= 0)
            throw new ProfileRuleException("This line is already fulfilled.");

        var allocation = NewAllocation(actor, asset.Id, employeeId, line?.Id, condition, expectedReturn, remarks);
        if (!requiresAcknowledgement)
            allocation.AllocationStatus = AssetRules.Allocated;
        db.AssetAllocations.Add(allocation);
        var previous = asset.AssetStatus;
        asset.AssetStatus = AssetRules.Allocated;
        asset.ModifiedDate = DateTime.UtcNow;
        asset.ModifiedBy = actor.UserId;
        if (line is not null)
        {
            line.AllocatedQuantity += 1;
            line.FulfilmentStatus = line.AllocatedQuantity >= line.ApprovedQuantity ? AssetRules.Allocated : AssetRules.PartiallyAllocated;
            line.ModifiedDate = DateTime.UtcNow;
            line.ModifiedBy = actor.UserId;
            var header = await db.AssetRequests.FirstAsync(row => row.Id == line.AssetRequestId, cancellationToken);
            var siblings = await db.AssetRequestItems.Where(row => row.AssetRequestId == header.Id).ToListAsync(cancellationToken);
            header.RequestStatus = siblings.All(row => row.AllocatedQuantity >= row.ApprovedQuantity)
                ? AssetRules.FullyAllocated
                : AssetRules.PartiallyAllocated;
        }
        AddHistory(actor, asset.Id, "Allocated", previous, AssetRules.Allocated, null, employeeId, remarks);
        await db.SaveChangesAsync(cancellationToken);
        await RefreshFulfilmentForCategoryAsync(actor.CompanyId, asset.AssetCategoryId, cancellationToken);
        return await AllocationDtoAsync(allocation.Id, cancellationToken);
    }

    async Task RefreshFulfilmentForCategoryAsync(long companyId, long categoryId, CancellationToken cancellationToken)
    {
        var available = await db.Assets.CountAsync(row => row.CompanyId == companyId && row.AssetCategoryId == categoryId && row.AssetStatus == AssetRules.Available, cancellationToken);
        var lines = await db.AssetRequestItems
            .Where(row => row.CompanyId == companyId && row.AssetCategoryId == categoryId
                && (row.FulfilmentStatus == AssetRules.AwaitingStock || row.FulfilmentStatus == AssetRules.ReadyToAllocate || row.FulfilmentStatus == AssetRules.PartiallyAllocated))
            .ToListAsync(cancellationToken);
        foreach (var line in lines)
        {
            if (line.AllocatedQuantity >= line.ApprovedQuantity)
            {
                line.FulfilmentStatus = AssetRules.Allocated;
                continue;
            }
            line.FulfilmentStatus = available > 0 ? AssetRules.ReadyToAllocate : AssetRules.AwaitingStock;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    async Task UpsertLicenseAsync(Actor actor, Asset asset, AssetUpsertRequest request, CancellationToken cancellationToken)
    {
        var existing = await db.AssetLicenses.FirstOrDefaultAsync(row => row.AssetId == asset.Id, cancellationToken);
        if (!request.IsLicensed)
        {
            if (existing is not null)
            {
                existing.IsDeleted = true;
                existing.DeletedDate = DateTime.UtcNow;
                existing.DeletedBy = actor.UserId;
            }
            return;
        }

        existing ??= new AssetLicense
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            AssetId = asset.Id,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        existing.LicenseType = Trim(request.LicenseType, 40);
        if (!string.IsNullOrWhiteSpace(request.LicenseKey))
            existing.LicenseKeyEncrypted = request.LicenseKey.Trim();
        existing.Seats = request.LicenseSeats;
        existing.StartDate = request.LicenseStartDate;
        existing.ExpiryDate = request.LicenseExpiryDate;
        existing.Vendor = Trim(request.LicenseVendor, 150);
        existing.IsDeleted = false;
        existing.ModifiedDate = DateTime.UtcNow;
        existing.ModifiedBy = actor.UserId;
        if (existing.Id == 0) db.AssetLicenses.Add(existing);
    }

    Asset BuildAsset(Actor actor, long categoryId, AssetUpsertRequest request, string name, string itemType, string code, string status) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            AssetCategoryId = categoryId,
            ItemType = itemType,
            AssetCode = code,
            AssetTag = Trim(request.AssetTag, 60),
            AssetName = name,
            SerialNumber = Trim(request.SerialNumber, 120),
            Brand = Trim(request.Brand, 120),
            ModelNumber = Trim(request.ModelNumber, 120),
            AssetLifeMonths = request.AssetLifeMonths,
            DepreciationMethod = Trim(request.DepreciationMethod, 30),
            SalvageValue = request.SalvageValue,
            DepreciationStartDate = request.DepreciationStartDate,
            VendorName = Trim(request.VendorName, 150),
            InvoiceNumber = Trim(request.InvoiceNumber, 80),
            InvoiceFileId = request.InvoiceFileId,
            PoNumber = Trim(request.PoNumber, 80),
            PurchaseDate = request.PurchaseDate,
            PurchaseCost = request.PurchaseCost,
            CurrencyCode = "INR",
            WarrantyExpiryDate = request.WarrantyExpiryDate,
            AssetStatus = status,
            AssetCondition = string.IsNullOrWhiteSpace(request.AssetCondition) ? "New" : request.AssetCondition.Trim(),
            BranchId = request.LocationId,
            Remarks = Trim(request.Remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };

    void ApplyAssetFields(Asset row, AssetUpsertRequest request)
    {
        row.ItemType = AssetRules.NormalizeItemType(request.ItemType);
        row.AssetCategoryId = request.AssetCategoryId;
        row.AssetName = RequireText(request.AssetName, "Name", 200);
        row.AssetTag = Trim(request.AssetTag, 60);
        row.Brand = Trim(request.Brand, 120);
        row.ModelNumber = Trim(request.ModelNumber, 120);
        row.SerialNumber = Trim(request.SerialNumber, 120);
        row.AssetLifeMonths = request.AssetLifeMonths;
        row.DepreciationMethod = Trim(request.DepreciationMethod, 30);
        row.SalvageValue = request.SalvageValue;
        row.DepreciationStartDate = request.DepreciationStartDate;
        row.VendorName = Trim(request.VendorName, 150);
        row.InvoiceNumber = Trim(request.InvoiceNumber, 80);
        if (request.InvoiceFileId is not null) row.InvoiceFileId = request.InvoiceFileId;
        row.PoNumber = Trim(request.PoNumber, 80);
        row.PurchaseDate = request.PurchaseDate;
        row.PurchaseCost = request.PurchaseCost;
        row.WarrantyExpiryDate = request.WarrantyExpiryDate;
        if (!string.IsNullOrWhiteSpace(request.AssetStatus) && AssetRules.Statuses.Contains(request.AssetStatus))
            row.AssetStatus = request.AssetStatus.Trim();
        row.AssetCondition = string.IsNullOrWhiteSpace(request.AssetCondition) ? row.AssetCondition : request.AssetCondition.Trim();
        row.BranchId = request.LocationId;
        row.Remarks = Trim(request.Remarks, 1000);
    }

    AssetAllocation NewAllocation(Actor actor, long assetId, long employeeId, long? requestItemId, string? condition, DateOnly? expectedReturn, string? remarks) =>
        new()
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            AssetId = assetId,
            EmployeeId = employeeId,
            AssetRequestItemId = requestItemId,
            AllocatedDate = DateTime.UtcNow,
            ExpectedReturnDate = expectedReturn,
            ConditionAtAllocation = string.IsNullOrWhiteSpace(condition) ? "Good" : condition.Trim(),
            AllocationStatus = AssetRules.PendingAcknowledgement,
            IsCurrent = true,
            AllocatedByUserId = actor.UserId,
            Remarks = Trim(remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };

    void AddHistory(Actor actor, long assetId, string action, string? previous, string? next, long? fromEmployee, long? toEmployee, string? remarks) =>
        db.AssetHistories.Add(new AssetHistory
        {
            CompanyId = actor.CompanyId,
            AssetId = assetId,
            ActionDate = DateTime.UtcNow,
            Action = action,
            PreviousStatus = previous,
            NewStatus = next,
            PreviousEmployeeId = fromEmployee,
            NewEmployeeId = toEmployee,
            ProcessedByUserId = actor.UserId,
            Remarks = Trim(remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });

    void AddRequestHistory(Actor actor, long requestId, string action, string? previous, string? next, string? remarks) =>
        db.AssetRequestHistories.Add(new AssetRequestHistory
        {
            CompanyId = actor.CompanyId,
            AssetRequestId = requestId,
            Action = action,
            PreviousStatus = previous,
            NewStatus = next,
            ProcessedByUserId = actor.UserId,
            Remarks = Trim(remarks, 1000),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });

    async Task<AssetAllocationListItemDto> AllocationDtoAsync(long id, CancellationToken cancellationToken)
    {
        var page = await GetAllocationsAsync(new AssetAllocationFilterRequest { PageSize = 500 }, cancellationToken);
        return page.Items.FirstOrDefault(row => row.AssetAllocationId == id)
            ?? throw new KeyNotFoundException("Allocation not found.");
    }

    async Task<Dictionary<long, int>> AvailableByCategoryAsync(long companyId, CancellationToken cancellationToken) =>
        await db.Assets.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.AssetStatus == AssetRules.Available)
            .GroupBy(row => row.AssetCategoryId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);

    async Task<string> NextRequestNumberAsync(long companyId, CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"AR-{year}-";
        var last = await db.AssetRequests.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.RequestNumber.StartsWith(prefix))
            .Select(row => row.RequestNumber)
            .ToListAsync(cancellationToken);
        var max = 0;
        foreach (var number in last)
        {
            if (int.TryParse(number[prefix.Length..], out var n) && n > max) max = n;
        }
        return $"{prefix}{(max + 1):0000}";
    }

    async Task<string> UniqueCategoryCodeAsync(long companyId, string? prefix, string name, CancellationToken cancellationToken)
    {
        var seed = string.IsNullOrWhiteSpace(prefix)
            ? new string(name.Where(char.IsLetterOrDigit).Take(6).ToArray()).ToUpperInvariant()
            : prefix.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(seed)) seed = "CAT";
        var code = seed;
        var i = 1;
        while (await db.AssetCategories.AnyAsync(row => row.CompanyId == companyId && row.CategoryCode == code, cancellationToken))
            code = $"{seed}{i++}";
        return code;
    }

    async Task<Actor> ActorAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId)
            throw new ProfileRuleException("Sign in again.");
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(row => row.Id == userId, cancellationToken)
            ?? throw new ProfileRuleException("Sign in again.");
        Employee? employee = null;
        if (user.EmployeeId is long employeeId)
            employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(row => row.Id == employeeId, cancellationToken);
        var companyId = employee?.CompanyId ?? user.CompanyId;
        string? department = null;
        if (employee?.DepartmentId is long departmentId)
            department = await db.Departments.AsNoTracking().Where(row => row.Id == departmentId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        var isOps = currentUser.IsSystemAdmin
            || currentUser.Roles.Any(role =>
                AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
        var canApprove = isOps || AccessRules.HasTeamManagementRole(currentUser.Roles);
        return new Actor(userId, companyId, isOps, canApprove, employee?.Id, employee?.DepartmentId, department);
    }

    static void RequireManage(Actor actor)
    {
        if (!actor.IsAdmin) throw new ProfileRuleException("You cannot manage assets.");
    }

    static void RequireApprove(Actor actor)
    {
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve asset requests.");
    }

    static void RequireAllocate(Actor actor)
    {
        if (!actor.IsAdmin) throw new ProfileRuleException("You cannot allocate assets.");
    }

    static PagedResult<T> Page<T>(IReadOnlyList<T> items, PagedRequest request) =>
        PagedResult<T>.Create(items, items.Count, request.PageNumber, request.PageSize);

    static string RequireText(string? value, string label, int max)
    {
        var text = Trim(value, max);
        if (string.IsNullOrWhiteSpace(text)) throw new ProfileRuleException($"{label} is required.");
        return text;
    }

    static string? Trim(string? value, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length <= max ? text : text[..max];
    }

    async Task<long> ResolveEmployeeIdAsync(long companyId, long employeeId, Guid? employeePublicId, CancellationToken cancellationToken)
    {
        if (employeeId > 0)
        {
            var exists = await db.Employees.AsNoTracking()
                .AnyAsync(row => row.Id == employeeId && row.CompanyId == companyId, cancellationToken);
            if (!exists) throw new ProfileRuleException("Select a valid employee.");
            return employeeId;
        }
        if (employeePublicId is Guid publicId && publicId != Guid.Empty)
        {
            var id = await db.Employees.AsNoTracking()
                .Where(row => row.PublicId == publicId && row.CompanyId == companyId)
                .Select(row => row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (id > 0) return id;
        }
        throw new ProfileRuleException("Select an employee.");
    }

    sealed record Actor(long UserId, long CompanyId, bool IsAdmin, bool CanApprove, long? EmployeeId, long? DepartmentId, string? DepartmentName);
}
