using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Hrms.Models.Employees;

namespace Hrms.Services.Implementation.Employees;

public static class EmployeeWorkbook
{
    public static readonly string[] TemplateHeaders =
    [
        "FirstName", "LastName", "OfficialEmail", "Phone",
        "Organization", "Department", "Designation", "Location",
        "Shift", "ReportingManageID",
        "JoinDate", "EmploymentType", "EmploymentStatus", "Role",
        "EmployeeID"
    ];

    static readonly string[] ExportHeaders =
    [
        "Employee Code", "Full Name", "Email", "Phone",
        "Department", "Designation", "Branch", "Organization", "Location",
        "Reporting Manager", "Shift",
        "Employment Type", "Employment Status",
        "Join Date", "Date of Birth", "Age", "Is Active"
    ];

    public static byte[] BuildExport(IEnumerable<EmployeeExportRow> employees, DateTime exportedAt)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Employees");
        sheet.Cell(1, 1).Value = $"Employee Directory — exported {exportedAt:dd MMM yyyy}";
        sheet.Range(1, 1, 1, ExportHeaders.Length).Merge();
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 13;
        sheet.Cell(1, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#1a1f2e");
        sheet.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#c98f30");

        for (var i = 0; i < ExportHeaders.Length; i++)
        {
            var cell = sheet.Cell(2, i + 1);
            cell.Value = ExportHeaders[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E79");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.BottomBorderColor = XLColor.FromHtml("#c98f30");
        }

        sheet.SheetView.FreezeRows(2);
        var rowNum = 3;
        foreach (var row in employees)
        {
            var column = 1;
            sheet.Cell(rowNum, column++).Value = row.EmployeeCode;
            sheet.Cell(rowNum, column++).Value = row.FullName;
            sheet.Cell(rowNum, column++).Value = row.Email;
            sheet.Cell(rowNum, column++).Value = row.Phone;
            sheet.Cell(rowNum, column++).Value = row.Department;
            sheet.Cell(rowNum, column++).Value = row.Designation;
            sheet.Cell(rowNum, column++).Value = row.Branch;
            sheet.Cell(rowNum, column++).Value = row.Organization;
            sheet.Cell(rowNum, column++).Value = row.Location;
            sheet.Cell(rowNum, column++).Value = row.ReportingManager;
            sheet.Cell(rowNum, column++).Value = row.Shift;
            sheet.Cell(rowNum, column++).Value = row.EmploymentType;
            sheet.Cell(rowNum, column++).Value = row.EmploymentStatus;
            sheet.Cell(rowNum, column++).Value = row.JoinDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            sheet.Cell(rowNum, column++).Value = row.DateOfBirth?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";
            sheet.Cell(rowNum, column++).Value = row.Age.HasValue ? row.Age.Value : "";
            sheet.Cell(rowNum, column++).Value = row.IsActive ? "Yes" : "No";
            if (rowNum % 2 == 0)
                sheet.Row(rowNum).Style.Fill.BackgroundColor = XLColor.FromHtml("#f5f7fa");
            rowNum++;
        }

        if (rowNum > 3)
        {
            sheet.Range(2, 1, rowNum - 1, ExportHeaders.Length).SetAutoFilter();
            sheet.Range(2, 1, rowNum - 1, ExportHeaders.Length).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            sheet.Range(2, 1, rowNum - 1, ExportHeaders.Length).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        }

        sheet.Columns().AdjustToContents(10, 45);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static byte[] BuildTemplate(DirectoryLookupsDto lookups)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Employees");
        for (var i = 0; i < TemplateHeaders.Length; i++)
            sheet.Cell(1, i + 1).Value = TemplateHeaders[i];

        var sampleOrg = lookups.Organizations.FirstOrDefault();
        var sampleDept = lookups.Departments.FirstOrDefault(item => item.OrganizationId == sampleOrg?.Id) ?? lookups.Departments.FirstOrDefault();
        var sampleTitle = lookups.Designations.FirstOrDefault(item => item.OrganizationId == sampleOrg?.Id) ?? lookups.Designations.FirstOrDefault();
        var sampleShift = lookups.Shifts.FirstOrDefault(item => item.OrganizationId == sampleOrg?.Id) ?? lookups.Shifts.FirstOrDefault();
        var sampleManager = lookups.Managers.FirstOrDefault(item => item.OrganizationId == sampleOrg?.Id) ?? lookups.Managers.FirstOrDefault();
        var sampleRole = lookups.Roles.FirstOrDefault(item =>
            item.Name.Equals("Employee", StringComparison.OrdinalIgnoreCase)
            || item.Name.Equals("Member", StringComparison.OrdinalIgnoreCase)) ?? lookups.Roles.FirstOrDefault();
        var samplePlace = lookups.Locations.FirstOrDefault(item => item.OrganizationId == sampleOrg?.Id) ?? lookups.Locations.FirstOrDefault();

        sheet.Cell(2, 1).Value = "John";
        sheet.Cell(2, 2).Value = "Doe";
        sheet.Cell(2, 3).Value = "john.doe@aetraminfotech.com";
        sheet.Cell(2, 4).Value = "9876543210";
        sheet.Cell(2, 5).Value = sampleOrg?.Name ?? "Aetram Infotech";
        sheet.Cell(2, 6).Value = sampleDept?.Name ?? "Engineering";
        sheet.Cell(2, 7).Value = sampleTitle?.Name ?? "Developer";
        sheet.Cell(2, 8).Value = samplePlace?.Name ?? "Chennai";
        sheet.Cell(2, 9).Value = sampleShift?.Name ?? "General";
        sheet.Cell(2, 10).Value = sampleManager?.Code ?? sampleManager?.Id ?? "";
        sheet.Cell(2, 11).Value = DateTime.UtcNow.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        sheet.Cell(2, 12).Value = "FullTime";
        sheet.Cell(2, 13).Value = "Active";
        sheet.Cell(2, 14).Value = sampleRole?.Name ?? "Employee";
        sheet.Cell(2, 15).Value = "";
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();

        AddInstructions(workbook);
        AddReference(workbook, "Reference_Organizations", ["Organization", "Code"], lookups.Organizations.Select(item => new[] { item.Name, item.Code ?? "" }));
        AddReference(workbook, "Reference_Departments", ["Organization", "Department"],
            lookups.Departments.Select(item => new[] { OrgName(lookups, item.OrganizationId), item.Name }));
        AddReference(workbook, "Reference_Designations", ["Organization", "Designation"],
            lookups.Designations.Select(item => new[] { OrgName(lookups, item.OrganizationId), item.Name }));
        AddReference(workbook, "Reference_Shifts", ["Shift", "Code", "Organization"],
            lookups.Shifts.Select(item => new[] { item.Name, item.Code ?? "", OrgName(lookups, item.OrganizationId) }));
        AddReference(workbook, "Reference_Managers", ["EmployeeCode", "Name", "Organization"],
            lookups.Managers.Select(item => new[] { item.Code ?? item.Id, item.Name, OrgName(lookups, item.OrganizationId) }));
        AddReference(workbook, "Reference_Roles", ["Role"], lookups.Roles.Select(item => new[] { item.Name }));
        AddReference(workbook, "Reference_Locations", ["Location", "Organization"],
            lookups.Locations.Select(item => new[] { item.Name, OrgName(lookups, item.OrganizationId) }));

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static IReadOnlyList<ParsedEmployeeImportRow> Parse(Stream stream, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        copy.Position = 0;
        return extension switch
        {
            ".csv" => ParseCsv(copy),
            ".xlsx" or ".xlsm" or ".xls" => ParseExcel(copy),
            _ => throw new InvalidOperationException("Unsupported file type. Upload .xlsx or .csv.")
        };
    }

    static IReadOnlyList<ParsedEmployeeImportRow> ParseExcel(Stream stream)
    {
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(stream);
        }
        catch (Exception)
        {
            throw new InvalidOperationException("Could not read this spreadsheet. Save as .xlsx or .csv and try again.");
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault(item =>
                            string.Equals(item.Name, "Employees", StringComparison.OrdinalIgnoreCase))
                        ?? workbook.Worksheets.First();
            var headerRow = sheet.FirstRowUsed() ?? throw new InvalidOperationException("Import file does not contain a header row.");
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in headerRow.CellsUsed())
            {
                var name = cell.GetString().Trim();
                if (name.Length > 0 && !map.ContainsKey(name))
                    map[name] = cell.Address.ColumnNumber;
            }

            foreach (var required in new[] { "FirstName", "LastName", "Organization", "Department", "Designation", "Shift", "JoinDate" })
            {
                if (!map.ContainsKey(required))
                    throw new InvalidOperationException($"Import file is missing required column '{required}'.");
            }

            var rows = new List<ParsedEmployeeImportRow>();
            foreach (var row in sheet.RowsUsed().Where(item => item.RowNumber() > headerRow.RowNumber()))
            {
                var parsed = ReadRow(row.RowNumber(), key => CellText(row, map, key));
                if (parsed is null) continue;
                rows.Add(parsed);
            }

            return rows;
        }
    }

    static IReadOnlyList<ParsedEmployeeImportRow> ParseCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var headerLine = reader.ReadLine() ?? throw new InvalidOperationException("Import file does not contain a header row.");
        var headers = SplitCsv(headerLine);
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Length; i++)
        {
            var name = headers[i].Trim();
            if (name.Length > 0 && !map.ContainsKey(name))
                map[name] = i;
        }

        var rows = new List<ParsedEmployeeImportRow>();
        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var values = SplitCsv(line);
            string Value(string key) => map.TryGetValue(key, out var index) && index < values.Length ? values[index].Trim() : "";
            var parsed = ReadRow(lineNumber, Value);
            if (parsed is not null) rows.Add(parsed);
        }

        return rows;
    }

    static ParsedEmployeeImportRow? ReadRow(int rowNumber, Func<string, string> value)
    {
        var first = value("FirstName");
        var last = value("LastName");
        var org = value("Organization");
        if (string.IsNullOrWhiteSpace(first) && string.IsNullOrWhiteSpace(last) && string.IsNullOrWhiteSpace(org))
            return null;
        return new ParsedEmployeeImportRow(
            rowNumber,
            first,
            last,
            value("OfficialEmail"),
            value("Phone"),
            org,
            value("Department"),
            value("Designation"),
            value("Location"),
            value("Shift"),
            value("ReportingManageID"),
            value("JoinDate"),
            value("EmploymentType"),
            value("EmploymentStatus"),
            value("Role"),
            value("EmployeeID"));
    }

    static string CellText(IXLRow row, Dictionary<string, int> map, string key)
    {
        if (!map.TryGetValue(key, out var column)) return "";
        var cell = row.Cell(column);
        if (cell.IsEmpty()) return "";
        if (cell.DataType == XLDataType.DateTime)
            return cell.GetDateTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (cell.DataType == XLDataType.Number && cell.TryGetValue(out DateTime date))
            return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return cell.GetFormattedString().Trim();
    }

    static string[] SplitCsv(string line)
    {
        var values = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else quoted = !quoted;
                continue;
            }

            if (ch == ',' && !quoted)
            {
                values.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(ch);
        }

        values.Add(current.ToString());
        return values.ToArray();
    }

    static void AddInstructions(XLWorkbook workbook)
    {
        var sheet = workbook.Worksheets.Add("Instructions");
        var lines = new[]
        {
            "Employee bulk import — current structure",
            "",
            "1. Fill rows on the Employees sheet. Do not rename header columns.",
            "2. Required columns: FirstName, LastName, Organization, Department, Designation, Shift, JoinDate.",
            "3. JoinDate format: dd/MM/yyyy (example: 23/07/2026). Join date cannot be in the future.",
            "4. Organization must match a name or code from Reference_Organizations.",
            "5. Department and Designation must belong to the selected Organization.",
            "6. Shift must match Reference_Shifts (name or code) for that organization.",
            "7. ReportingManageID may be an existing manager EmployeeCode/GUID or an EmployeeID from this same file. Leave blank for a root manager.",
            "8. Role is optional and defaults to Employee.",
            "9. EmployeeID is optional. If blank, the code is generated from the organization code.",
            "10. EmploymentType examples: FullTime, PartTime, Contract, Intern.",
            "11. Delete the sample row before importing production data.",
            "12. Supported files: .xlsx / .csv. If any row is invalid, no employees are imported."
        };
        for (var i = 0; i < lines.Length; i++)
            sheet.Cell(i + 1, 1).Value = lines[i];
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Column(1).Width = 110;
    }

    static void AddReference(XLWorkbook workbook, string name, string[] headers, IEnumerable<string[]> rows)
    {
        var sheet = workbook.Worksheets.Add(name);
        for (var i = 0; i < headers.Length; i++)
            sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Row(1).Style.Font.Bold = true;
        var rowNumber = 2;
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Length; i++)
                sheet.Cell(rowNumber, i + 1).Value = row[i];
            rowNumber++;
        }

        sheet.Columns().AdjustToContents();
    }

    static string OrgName(DirectoryLookupsDto lookups, string? organizationId) =>
        lookups.Organizations.FirstOrDefault(item => item.Id == organizationId)?.Name ?? "";
}

public sealed record ParsedEmployeeImportRow(
    int RowNumber,
    string FirstName,
    string LastName,
    string OfficialEmail,
    string Phone,
    string Organization,
    string Department,
    string Designation,
    string Location,
    string Shift,
    string ReportingManageId,
    string JoinDate,
    string EmploymentType,
    string EmploymentStatus,
    string Role,
    string EmployeeId);
