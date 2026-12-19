using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hrms.Services.Implementation.Payroll;

public sealed record PayslipDetail(string Label, string Value);

public sealed record PayslipIdentityField(string Key, string Label, bool Enabled = true);

public sealed record PayslipSectionFlags(
    bool ShowMasterSalaryColumn = true,
    bool ShowAttendanceBlock = true,
    bool ShowLopRow = true,
    bool ShowEmployerContributions = true,
    bool ShowRuleVersions = true,
    bool ShowAmountInWords = true,
    bool ShowBankDetails = true,
    bool ShowSignatureBlock = false);

public sealed record PayslipLook(
    string Brand,
    string Address,
    string Phone,
    string Footer,
    string? LogoBase64 = null,
    IReadOnlyList<PayslipDetail>? Details = null,
    string CountryCode = "IN",
    string CurrencyCode = "INR",
    string Locale = "en-IN",
    string DocumentTitle = PayslipAppearance.DefaultDocumentTitle,
    IReadOnlyList<PayslipIdentityField>? IdentityFields = null,
    PayslipSectionFlags? Sections = null);

public static class PayslipAppearance
{
    public const string DefaultFooter = "This is a computer-generated payslip. No signature is required.";
    public const string DefaultDocumentTitle = "Salary Slip for the Month of {Month}";

    public static IReadOnlyList<PayslipIdentityField> DefaultIdentityFields(string? countryCode)
    {
        var country = NormalizeCountryCode(countryCode);
        return country switch
        {
            "AE" =>
            [
                new("NATIONAL_ID", "Emirates ID", true),
                new("UAN", "Labour Card / MOL ID", true),
                new("BANK", "IBAN / Bank Account", true)
            ],
            "US" =>
            [
                new("TAX_ID", "SSN (Last 4)", true),
                new("UAN", "Filing Status / State", true),
                new("BANK", "Direct Deposit Account", true)
            ],
            "GB" =>
            [
                new("NATIONAL_ID", "NI Number", true),
                new("TAX_ID", "Tax Code", true),
                new("BANK", "Bank Account", true)
            ],
            "SG" =>
            [
                new("NATIONAL_ID", "NRIC / FIN", true),
                new("UAN", "CPF Account No.", true),
                new("BANK", "Bank Account", true)
            ],
            _ =>
            [
                new("PAN", "PAN Number", true),
                new("UAN", "UAN Number", true),
                new("ESI", "ESI Number", true)
            ]
        };
    }

    public static PayslipLook Parse(
        string? json,
        string companyName,
        string companyAddress,
        string companyPhone,
        string? defaultCountryCode = null,
        string? defaultCurrencyCode = null,
        string? defaultLocale = null)
    {
        var brand = FirstWord(companyName);
        var address = companyAddress;
        var phone = companyPhone;
        var footer = DefaultFooter;
        var countryCode = NormalizeCountryCode(defaultCountryCode);
        var currencyCode = NormalizeCurrencyCode(defaultCurrencyCode, countryCode);
        var locale = NormalizeLocale(defaultLocale, countryCode);
        var documentTitle = DefaultDocumentTitle;
        string? logo = null;
        IReadOnlyList<PayslipDetail> details = [];
        IReadOnlyList<PayslipIdentityField>? identityFields = null;
        var sections = new PayslipSectionFlags();

        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                brand = Read(root, "brand") ?? brand;
                address = Read(root, "address") ?? address;
                phone = Read(root, "phone") ?? phone;
                footer = Read(root, "footer") ?? footer;
                logo = Read(root, "logo");
                details = ReadDetails(root);
                var parsedCountry = Read(root, "countryCode");
                if (!string.IsNullOrWhiteSpace(parsedCountry))
                    countryCode = NormalizeCountryCode(parsedCountry);
                var parsedCurrency = Read(root, "currencyCode");
                currencyCode = NormalizeCurrencyCode(parsedCurrency ?? defaultCurrencyCode, countryCode);
                var parsedLocale = Read(root, "locale");
                locale = NormalizeLocale(parsedLocale ?? defaultLocale, countryCode);
                documentTitle = Read(root, "documentTitle") ?? DefaultDocumentTitle;
                identityFields = ReadIdentityFields(root);
                sections = ReadSections(root);
            }
            catch (JsonException)
            {
                // keep company defaults
            }
        }

        return new PayslipLook(
            brand,
            address,
            phone,
            footer,
            logo,
            details,
            countryCode,
            currencyCode,
            locale,
            documentTitle,
            identityFields is { Count: > 0 } ? identityFields : DefaultIdentityFields(countryCode),
            sections);
    }

    public static string Serialize(PayslipLook look)
    {
        var countryCode = NormalizeCountryCode(look.CountryCode);
        var currencyCode = NormalizeCurrencyCode(look.CurrencyCode, countryCode);
        var locale = NormalizeLocale(look.Locale, countryCode);
        var sections = look.Sections ?? new PayslipSectionFlags();
        var fields = look.IdentityFields is { Count: > 0 }
            ? look.IdentityFields
            : DefaultIdentityFields(countryCode);
        return JsonSerializer.Serialize(new
        {
            brand = look.Brand,
            address = look.Address,
            phone = look.Phone,
            footer = look.Footer,
            logo = string.IsNullOrWhiteSpace(look.LogoBase64) ? null : look.LogoBase64,
            details = (look.Details ?? []).Select(row => new { label = row.Label, value = row.Value }),
            countryCode,
            currencyCode,
            locale,
            documentTitle = string.IsNullOrWhiteSpace(look.DocumentTitle) ? DefaultDocumentTitle : look.DocumentTitle.Trim(),
            identityFields = fields.Select(row => new { key = row.Key, label = row.Label, enabled = row.Enabled }),
            sections = new
            {
                showMasterSalaryColumn = sections.ShowMasterSalaryColumn,
                showAttendanceBlock = sections.ShowAttendanceBlock,
                showLopRow = sections.ShowLopRow,
                showEmployerContributions = sections.ShowEmployerContributions,
                showRuleVersions = sections.ShowRuleVersions,
                showAmountInWords = sections.ShowAmountInWords,
                showBankDetails = sections.ShowBankDetails,
                showSignatureBlock = sections.ShowSignatureBlock
            }
        });
    }

    public static string NormalizeCountryCode(string? value)
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        return code.Length == 2 ? code : "IN";
    }

    public static string NormalizeCurrencyCode(string? value, string countryCode = "IN")
    {
        var code = (value ?? "").Trim().ToUpperInvariant();
        if (code.Length == 3) return code;
        return NormalizeCountryCode(countryCode) switch
        {
            "AE" => "AED",
            "US" => "USD",
            "GB" => "GBP",
            "SG" => "SGD",
            "EU" => "EUR",
            _ => "INR"
        };
    }

    public static string NormalizeLocale(string? value, string countryCode = "IN")
    {
        var text = (value ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(text)) return text;
        return NormalizeCountryCode(countryCode) switch
        {
            "AE" => "en-AE",
            "US" => "en-US",
            "GB" => "en-GB",
            "SG" => "en-SG",
            _ => "en-IN"
        };
    }

    public static IReadOnlyList<PayslipDetail> NormalizeDetails(IEnumerable<PayslipDetail>? details)
    {
        var rows = (details ?? []).Select(row => new PayslipDetail((row.Label ?? "").Trim(), (row.Value ?? "").Trim())).ToList();
        if (rows.Count > 12)
            throw new InvalidOperationException("You can add up to 12 payslip details.");
        if (rows.Any(row => row.Label.Length == 0))
            throw new InvalidOperationException("Enter a label for each payslip detail.");
        if (rows.Any(row => row.Label.Length > 60))
            throw new InvalidOperationException("A payslip detail label can be at most 60 characters.");
        if (rows.Any(row => row.Value.Length > 200))
            throw new InvalidOperationException("A payslip detail value can be at most 200 characters.");
        if (rows.Select(row => row.Label.ToUpperInvariant()).Distinct().Count() != rows.Count)
            throw new InvalidOperationException("Payslip detail labels must be unique.");
        return rows;
    }

    public static IReadOnlyList<PayslipIdentityField> NormalizeIdentityFields(
        IEnumerable<PayslipIdentityField>? fields,
        string countryCode)
    {
        var list = (fields ?? [])
            .Select(row => new PayslipIdentityField(
                (row.Key ?? "").Trim().ToUpperInvariant(),
                (row.Label ?? "").Trim(),
                row.Enabled))
            .Where(row => row.Key.Length > 0 && row.Label.Length > 0)
            .Take(6)
            .ToList();
        return list.Count > 0 ? list : DefaultIdentityFields(countryCode);
    }

    public static void EnsureTextLengths(string brand, string address, string phone, string footer, string? documentTitle = null)
    {
        if (brand.Length > 120) throw new InvalidOperationException("Company name can be at most 120 characters.");
        if (address.Length > 500) throw new InvalidOperationException("Address can be at most 500 characters.");
        if (phone.Length > 80) throw new InvalidOperationException("Phone can be at most 80 characters.");
        if (footer.Length > 240) throw new InvalidOperationException("Footer can be at most 240 characters.");
        if (documentTitle is { Length: > 140 }) throw new InvalidOperationException("Document title can be at most 140 characters.");
    }

    public static string NormalizePasswordType(string? value)
    {
        var key = (value ?? "Pan").Trim().Replace("_", "").Replace("-", "");
        if (key.Equals("NONE", StringComparison.OrdinalIgnoreCase)) return "None";
        if (key.Equals("DOB", StringComparison.OrdinalIgnoreCase)) return "Dob";
        if (key.Equals("NAMEDOB", StringComparison.OrdinalIgnoreCase)) return "NameDob";
        if (key.Equals("CODEDOB", StringComparison.OrdinalIgnoreCase)) return "CodeDob";
        if (key.Equals("EMPLOYEECODE", StringComparison.OrdinalIgnoreCase)) return "EmployeeCode";
        if (key.Equals("NATIONALID", StringComparison.OrdinalIgnoreCase)) return "NationalId";
        if (key.Equals("TAXID", StringComparison.OrdinalIgnoreCase)) return "TaxId";
        return "Pan";
    }

    public static string PasswordHint(string passwordType, string? countryCode = null)
    {
        var kind = NormalizePasswordType(passwordType);
        var country = NormalizeCountryCode(countryCode);
        return kind switch
        {
            "None" => "This payslip is not password protected.",
            "Dob" => "PDF password is your date of birth (DDMMYYYY).",
            "NameDob" => "PDF password is the first 4 letters of your first name plus DDMM.",
            "CodeDob" => "PDF password is your employee code plus birth year.",
            "EmployeeCode" => "PDF password is your employee code.",
            "NationalId" => country == "AE"
                ? "PDF password is your Emirates ID / National ID."
                : "PDF password is your National ID.",
            "TaxId" => "PDF password is your Tax ID (or employee code if not on file).",
            _ => country == "IN"
                ? "PDF password is your PAN."
                : "PDF password is your Tax ID / PAN (or employee code if not on file)."
        };
    }

    public static string? ResolvePassword(
        string? passwordType,
        string pan,
        string employeeCode,
        string firstName,
        DateOnly? dateOfBirth,
        string? nationalId = null)
    {
        var kind = NormalizePasswordType(passwordType);
        if (kind == "None") return null;
        if (kind == "EmployeeCode")
            return string.IsNullOrWhiteSpace(employeeCode) ? null : employeeCode.Trim();
        if (kind == "NationalId")
            return !string.IsNullOrWhiteSpace(nationalId) ? nationalId.Trim() : Fallback(pan, employeeCode);
        if (kind == "TaxId")
            return Fallback(pan, employeeCode);
        if (kind == "Dob")
            return dateOfBirth is DateOnly dob ? dob.ToString("ddMMyyyy", CultureInfo.InvariantCulture) : Fallback(pan, employeeCode);
        if (kind == "NameDob" && dateOfBirth is DateOnly nameDob)
        {
            var letters = Regex.Replace(firstName ?? "", "[^A-Za-z]", "");
            var prefix = letters.Length == 0 ? "XXXX" : letters.ToUpperInvariant()[..Math.Min(4, letters.Length)].PadRight(4, 'X');
            return prefix + nameDob.ToString("ddMM", CultureInfo.InvariantCulture);
        }
        if (kind == "CodeDob" && dateOfBirth is DateOnly codeDob)
            return (employeeCode ?? "").Trim() + codeDob.ToString("yyyy", CultureInfo.InvariantCulture);
        return Fallback(pan, employeeCode);
    }

    public static string FormatAmountInWords(decimal amount, string? currencyCode, string? countryCode = null)
    {
        var currency = NormalizeCurrencyCode(currencyCode, countryCode ?? "IN");
        var country = NormalizeCountryCode(countryCode);
        var whole = (long)Math.Floor(Math.Abs(amount));
        var cents = (int)Math.Round((Math.Abs(amount) - whole) * 100m, MidpointRounding.AwayFromZero);

        var (majorUnit, minorUnit) = currency switch
        {
            "AED" => ("UAE Dirham", "Fils"),
            "USD" => ("US Dollar", "Cents"),
            "GBP" => ("British Pound", "Pence"),
            "EUR" => ("Euro", "Cents"),
            "SGD" => ("Singapore Dollar", "Cents"),
            "INR" => ("Indian Rupee", "Paise"),
            _ => (currency, "Cents")
        };

        var useIndianGrouping = currency == "INR" || country == "IN";
        var words = useIndianGrouping ? IndianWords(whole) : InternationalWords(whole);
        var minor = cents > 0 ? $" and {BelowHundred(cents)} {minorUnit}" : "";
        return $"{majorUnit} {words}{minor} Only";
    }

    static readonly string[] Ones =
    [
        "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
        "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
        "Seventeen", "Eighteen", "Nineteen"
    ];

    static readonly string[] Tens =
    [
        "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"
    ];

    static string BelowHundred(long value)
    {
        if (value < 20) return Ones[value];
        var tens = Tens[value / 10];
        var ones = Ones[value % 10];
        return string.IsNullOrEmpty(ones) ? tens : $"{tens}-{ones}";
    }

    static string BelowThousand(long value)
    {
        var hundreds = value / 100;
        var rest = value % 100;
        var parts = new List<string>(2);
        if (hundreds > 0) parts.Add($"{Ones[hundreds]} Hundred");
        if (rest > 0) parts.Add(BelowHundred(rest));
        return string.Join(" ", parts);
    }

    static string IndianWords(long value)
    {
        if (value == 0) return "Zero";
        var crore = value / 10_000_000;
        var lakh = (value / 100_000) % 100;
        var thousand = (value / 1000) % 100;
        var rest = value % 1000;
        var parts = new List<string>(4);
        if (crore > 0) parts.Add($"{IndianWords(crore)} Crore");
        if (lakh > 0) parts.Add($"{BelowHundred(lakh)} Lakh");
        if (thousand > 0) parts.Add($"{BelowHundred(thousand)} Thousand");
        if (rest > 0) parts.Add(BelowThousand(rest));
        return string.Join(" ", parts);
    }

    static string InternationalWords(long value)
    {
        if (value == 0) return "Zero";
        var billion = value / 1_000_000_000;
        var million = (value / 1_000_000) % 1000;
        var thousand = (value / 1000) % 1000;
        var rest = value % 1000;
        var parts = new List<string>(4);
        if (billion > 0) parts.Add($"{BelowThousand(billion)} Billion");
        if (million > 0) parts.Add($"{BelowThousand(million)} Million");
        if (thousand > 0) parts.Add($"{BelowThousand(thousand)} Thousand");
        if (rest > 0) parts.Add(BelowThousand(rest));
        return string.Join(" ", parts);
    }

    static string? Fallback(string pan, string employeeCode)
    {
        if (!string.IsNullOrWhiteSpace(pan)) return pan.Trim();
        return string.IsNullOrWhiteSpace(employeeCode) ? null : employeeCode.Trim();
    }

    static string? Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? string.IsNullOrWhiteSpace(value.GetString()) ? null : value.GetString()
            : null;

    static bool ReadBool(JsonElement root, string name, bool fallback) =>
        root.TryGetProperty(name, out var value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
            ? value.GetBoolean()
            : fallback;

    static IReadOnlyList<PayslipDetail> ReadDetails(JsonElement root)
    {
        if (!root.TryGetProperty("details", out var value) || value.ValueKind != JsonValueKind.Array)
            return [];
        var rows = new List<PayslipDetail>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var label = item.TryGetProperty("label", out var labelValue) && labelValue.ValueKind == JsonValueKind.String
                ? labelValue.GetString()
                : null;
            var text = item.TryGetProperty("value", out var textValue) && textValue.ValueKind == JsonValueKind.String
                ? textValue.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(label)) continue;
            rows.Add(new PayslipDetail(label.Trim(), (text ?? "").Trim()));
        }
        return rows;
    }

    static IReadOnlyList<PayslipIdentityField>? ReadIdentityFields(JsonElement root)
    {
        if (!root.TryGetProperty("identityFields", out var value) || value.ValueKind != JsonValueKind.Array)
            return null;
        var rows = new List<PayslipIdentityField>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var key = Read(item, "key");
            var label = Read(item, "label");
            var enabled = ReadBool(item, "enabled", true);
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(label)) continue;
            rows.Add(new PayslipIdentityField(key.Trim().ToUpperInvariant(), label.Trim(), enabled));
        }
        return rows.Count > 0 ? rows : null;
    }

    static PayslipSectionFlags ReadSections(JsonElement root)
    {
        if (!root.TryGetProperty("sections", out var value) || value.ValueKind != JsonValueKind.Object)
            return new PayslipSectionFlags();
        return new PayslipSectionFlags(
            ReadBool(value, "showMasterSalaryColumn", true),
            ReadBool(value, "showAttendanceBlock", true),
            ReadBool(value, "showLopRow", true),
            ReadBool(value, "showEmployerContributions", true),
            ReadBool(value, "showRuleVersions", true),
            ReadBool(value, "showAmountInWords", true),
            ReadBool(value, "showBankDetails", true),
            ReadBool(value, "showSignatureBlock", false));
    }

    static string FirstWord(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "PAYSLIP";
        var word = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return word.Length > 18 ? word[..18] : word;
    }
}
