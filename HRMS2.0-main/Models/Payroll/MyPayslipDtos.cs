namespace Hrms.Models.Payroll;

public sealed record MyPayslipDto(
    Guid Id,
    int Year,
    int Month,
    string Period,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    string Status,
    string EmployeeCode,
    string EmployeeName,
    string CurrencyCode = "INR",
    string Locale = "en-IN");

public sealed record MyPayslipFile(byte[] Content, string FileName, string ContentType);

public sealed record PayslipLineViewDto(string Code, string Name, string ComponentType, decimal Amount);

public sealed record PayslipDetailDto(string Label, string Value);

public sealed record PayslipIdentityFieldDto(
    string Key,
    string Label,
    bool Enabled = true,
    string? Value = null);

public sealed record PayslipSectionFlagsDto(
    bool ShowMasterSalaryColumn = true,
    bool ShowAttendanceBlock = true,
    bool ShowLopRow = true,
    bool ShowEmployerContributions = true,
    bool ShowRuleVersions = true,
    bool ShowAmountInWords = true,
    bool ShowBankDetails = true,
    bool ShowSignatureBlock = false);

public sealed record PayslipViewDto(
    Guid Id,
    int Year,
    int Month,
    string Period,
    string Brand,
    string CompanyName,
    string CompanyAddress,
    string CompanyPhone,
    string Footer,
    string EmployeeCode,
    string EmployeeName,
    string Designation,
    string Location,
    string Pan,
    string Uan,
    string Esi,
    string JoinDate,
    decimal WorkingDays,
    decimal DaysWorked,
    decimal LeaveDays,
    decimal LateDays,
    decimal PaidLeaveDays,
    decimal NightShiftDays,
    decimal MasterSalary,
    IReadOnlyList<PayslipLineViewDto> Lines,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    string PasswordHint,
    IReadOnlyList<PayslipDetailDto> Details,
    string? LogoBase64,
    IReadOnlyList<PayslipLineViewDto>? EmployerLines = null,
    string? RuleVersions = null,
    string? CalculationTrace = null,
    decimal LopDays = 0,
    decimal LopDeductionAmount = 0,
    decimal OtherApprovedPaidDays = 0,
    decimal PayableDays = 0,
    string CurrencyCode = "INR",
    string Locale = "en-IN",
    string CountryCode = "IN",
    string DocumentTitle = "Salary Slip for the Month of {Month}",
    string? Department = null,
    string? PayDate = null,
    string? BankName = null,
    string? BankAccountMasked = null,
    string? AmountInWords = null,
    IReadOnlyList<PayslipIdentityFieldDto>? IdentityFields = null,
    PayslipSectionFlagsDto? Sections = null,
    /// <summary>Global Payroll content JSON for UAE/India GP preview parity with Release Payslip.</summary>
    string? ContentJson = null,
    DateOnly? PeriodStart = null,
    DateOnly? PeriodEnd = null,
    string? Source = null);

public sealed record PayslipTemplateDto(
    Guid Id,
    string Brand,
    string Address,
    string Phone,
    string Footer,
    string PasswordType,
    string? LogoBase64,
    IReadOnlyList<PayslipDetailDto> Details,
    string CountryCode = "IN",
    string CurrencyCode = "INR",
    string Locale = "en-IN",
    string DocumentTitle = "Salary Slip for the Month of {Month}",
    IReadOnlyList<PayslipIdentityFieldDto>? IdentityFields = null,
    PayslipSectionFlagsDto? Sections = null,
    string Code = "DEFAULT",
    string Name = "Classic",
    string? Description = null,
    string LayoutStyle = "Classic",
    bool IsDefault = true,
    bool IsActive = true);

public sealed record PayslipTemplateCardDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string LayoutStyle,
    bool IsDefault,
    bool IsActive);

public sealed class SavePayslipTemplateDto
{
    /// <summary>When set, updates that template's look; otherwise updates the company default.</summary>
    public Guid? TemplateId { get; set; }
    public string Brand { get; set; } = "";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Footer { get; set; } = "";
    public string PasswordType { get; set; } = "Pan";
    public string? LogoBase64 { get; set; }
    public List<PayslipDetailDto>? Details { get; set; }
    public string? CountryCode { get; set; }
    public string? CurrencyCode { get; set; }
    public string? Locale { get; set; }
    public string? DocumentTitle { get; set; }
    public List<PayslipIdentityFieldDto>? IdentityFields { get; set; }
    public PayslipSectionFlagsDto? Sections { get; set; }
}
