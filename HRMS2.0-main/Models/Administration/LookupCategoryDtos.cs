namespace Hrms.Models.Administration;

public sealed record LookupCategoryListDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record LookupCategoryDto(Guid Id, string Code, string Name, string? Description, bool IsActive);

public sealed record LookupCategoryWriteDto(string Code, string Name, string? Description, bool IsActive);
