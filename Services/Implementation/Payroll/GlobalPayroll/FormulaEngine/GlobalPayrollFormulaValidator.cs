#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

public sealed class FormulaValidationIssue
{
    public string Code { get; init; } = "";
    public string Message { get; init; } = "";
    public string Severity { get; init; } = "Error";
}

public sealed class FormulaValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public IReadOnlyList<FormulaValidationIssue> Errors { get; init; } = [];
    public IReadOnlyList<FormulaValidationIssue> Warnings { get; init; } = [];
    public IReadOnlyList<string> Variables { get; init; } = [];
    public int Depth { get; init; }
    public string? ExpressionPreview { get; init; }
}

/// <summary>
/// Validates formula AST structure, variables, depth, types, and circular formula dependencies.
/// </summary>
public static class GlobalPayrollFormulaValidator
{
    static readonly HashSet<string> AllowedBinaryOps = new(StringComparer.Ordinal)
    {
        "+", "-", "*", "/", "%", ">", "<", ">=", "<=", "==", "=", "!=", "<>",
        "&&", "||", "and", "AND", "or", "OR",
    };

    static readonly HashSet<string> AllowedUnaryOps = new(StringComparer.Ordinal)
    {
        "-", "!", "not", "NOT",
    };

    static readonly HashSet<string> AllowedFunctions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Min", "Max", "Round", "Abs",
    };

    static readonly HashSet<string> FormulaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Fixed", "Percentage", "DirectInput", "Balance", "Arithmetic", "Conditional", "CapFloor",
    };

    public static bool IsKnownFormulaType(string? type) =>
        !string.IsNullOrWhiteSpace(type) && FormulaTypes.Contains(type.Trim());

    public static FormulaValidationResult Validate(
        FormulaNode? root,
        IReadOnlySet<string>? availableVariables = null,
        string? formulaType = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? formulaDependencyGraph = null,
        string? currentFormulaCode = null)
    {
        var errors = new List<FormulaValidationIssue>();
        var warnings = new List<FormulaValidationIssue>();

        if (root is null)
        {
            errors.Add(Issue("EMPTY_AST", "Formula expression is empty."));
            return new FormulaValidationResult
            {
                Errors = errors,
                Warnings = warnings,
            };
        }

        if (!string.IsNullOrWhiteSpace(formulaType) && !IsKnownFormulaType(formulaType))
            errors.Add(Issue("INVALID_TYPE", $"Unknown formula type '{formulaType}'."));

        var depth = FormulaAstWalker.MeasureDepth(root);
        if (depth > FormulaAstWalker.MaxDepth)
            errors.Add(Issue("MAX_DEPTH", $"Formula depth {depth} exceeds maximum of {FormulaAstWalker.MaxDepth}."));

        var variables = FormulaAstWalker.CollectVariables(root);
        if (availableVariables is not null)
        {
            foreach (var name in variables)
            {
                if (!availableVariables.Contains(name))
                    errors.Add(Issue("MISSING_VAR", $"Variable '{name}' is not in the catalog."));
            }
        }

        ValidateNode(root, 0, errors, warnings);

        if (formulaType is not null)
            ValidateAgainstType(root, formulaType, warnings);

        if (formulaDependencyGraph is not null && !string.IsNullOrWhiteSpace(currentFormulaCode))
        {
            var cycle = DetectCycle(currentFormulaCode, formulaDependencyGraph);
            if (cycle is not null)
                errors.Add(Issue("CIRCULAR_DEP", $"Circular dependency detected: {cycle}."));
        }

        return new FormulaValidationResult
        {
            Errors = errors,
            Warnings = warnings,
            Variables = variables,
            Depth = depth,
            ExpressionPreview = root.ToPreview(),
        };
    }

    static void ValidateAgainstType(FormulaNode root, string formulaType, List<FormulaValidationIssue> warnings)
    {
        var type = formulaType.Trim();
        if (type.Equals("Conditional", StringComparison.OrdinalIgnoreCase) && root is not ConditionalNode)
            warnings.Add(Issue("TYPE_HINT", "Conditional formulas typically use an IF/THEN/ELSE root.", "Warning"));
        if (type.Equals("CapFloor", StringComparison.OrdinalIgnoreCase))
        {
            var isMinMax = root is FunctionCallNode fc
                && (fc.Name.Equals("Min", StringComparison.OrdinalIgnoreCase)
                    || fc.Name.Equals("Max", StringComparison.OrdinalIgnoreCase));
            if (!isMinMax)
                warnings.Add(Issue("TYPE_HINT", "Cap/Floor formulas typically use Min or Max.", "Warning"));
        }
        if (type.Equals("Fixed", StringComparison.OrdinalIgnoreCase) && root is not LiteralNode)
            warnings.Add(Issue("TYPE_HINT", "Fixed formulas typically use a numeric literal.", "Warning"));
        if (type.Equals("Percentage", StringComparison.OrdinalIgnoreCase)
            && root is not BinaryOpNode { Operator: "*" or "/" })
            warnings.Add(Issue("TYPE_HINT", "Percentage formulas typically multiply or divide a base.", "Warning"));
    }

    static void ValidateNode(
        FormulaNode node,
        int depth,
        List<FormulaValidationIssue> errors,
        List<FormulaValidationIssue> warnings)
    {
        if (depth > FormulaAstWalker.MaxDepth) return;

        switch (node)
        {
            case LiteralNode lit:
                if (lit.Number is null && lit.Boolean is null)
                    errors.Add(Issue("INVALID_LITERAL", "Literal must have a number or boolean value."));
                break;

            case VariableNode v:
                if (string.IsNullOrWhiteSpace(v.Name))
                    errors.Add(Issue("INVALID_VAR", "Variable name is required."));
                break;

            case UnaryOpNode u:
                if (!AllowedUnaryOps.Contains(u.Operator ?? ""))
                    errors.Add(Issue("INVALID_OP", $"Unsupported unary operator '{u.Operator}'."));
                ValidateNode(u.Operand, depth + 1, errors, warnings);
                break;

            case BinaryOpNode b:
                if (!AllowedBinaryOps.Contains(b.Operator ?? ""))
                    errors.Add(Issue("INVALID_OP", $"Unsupported binary operator '{b.Operator}'."));
                ValidateNode(b.Left, depth + 1, errors, warnings);
                ValidateNode(b.Right, depth + 1, errors, warnings);
                break;

            case ConditionalNode c:
                ValidateNode(c.Condition, depth + 1, errors, warnings);
                ValidateNode(c.Then, depth + 1, errors, warnings);
                ValidateNode(c.Else, depth + 1, errors, warnings);
                break;

            case FunctionCallNode f:
                if (!AllowedFunctions.Contains(f.Name ?? ""))
                    errors.Add(Issue("INVALID_FN", $"Unsupported function '{f.Name}'. Allowed: Min, Max, Round, Abs."));
                else
                    ValidateFunctionArity(f, errors);
                foreach (var arg in f.Arguments)
                    ValidateNode(arg, depth + 1, errors, warnings);
                break;

            default:
                errors.Add(Issue("UNKNOWN_NODE", $"Unknown AST node '{node.GetType().Name}'."));
                break;
        }
    }

    static void ValidateFunctionArity(FunctionCallNode f, List<FormulaValidationIssue> errors)
    {
        var name = f.Name.Trim().ToUpperInvariant();
        var count = f.Arguments.Count;
        switch (name)
        {
            case "MIN":
            case "MAX":
                if (count < 2)
                    errors.Add(Issue("FN_ARITY", $"{f.Name} requires at least 2 arguments."));
                break;
            case "ABS":
                if (count != 1)
                    errors.Add(Issue("FN_ARITY", "Abs requires exactly 1 argument."));
                break;
            case "ROUND":
                if (count is < 1 or > 2)
                    errors.Add(Issue("FN_ARITY", "Round requires 1 or 2 arguments."));
                break;
        }
    }

    /// <summary>
    /// Detects cycles reachable from <paramref name="startCode"/> in a directed dependency graph
    /// (formula code → depended formula codes).
    /// </summary>
    public static string? DetectCycle(
        string startCode,
        IReadOnlyDictionary<string, IReadOnlyList<string>> graph)
    {
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var path = new List<string>();

        bool Dfs(string code)
        {
            if (visiting.Contains(code))
            {
                path.Add(code);
                return true;
            }
            if (visited.Contains(code)) return false;

            visiting.Add(code);
            path.Add(code);
            if (graph.TryGetValue(code, out var deps))
            {
                foreach (var dep in deps)
                {
                    if (Dfs(dep)) return true;
                }
            }
            path.RemoveAt(path.Count - 1);
            visiting.Remove(code);
            visited.Add(code);
            return false;
        }

        return Dfs(startCode) ? string.Join(" → ", path) : null;
    }

    static FormulaValidationIssue Issue(string code, string message, string severity = "Error") =>
        new() { Code = code, Message = message, Severity = severity };
}

/// <summary>
/// Country-scoped variable catalog for the Formula Builder UI and validation.
/// </summary>
public static class GlobalPayrollFormulaVariableCatalog
{
    public sealed record VariableDef(
        string Code,
        string Label,
        string Group,
        string DataType,
        string? Description = null);

    public static IReadOnlyList<VariableDef> GetVariables(string? countryCode)
    {
        var country = (countryCode ?? "IN").Trim().ToUpperInvariant();
        if (country == "UK")
            country = "GB";
        var list = new List<VariableDef>
        {
            new("Employee.Grade", "Grade", "Employee", "String", "Employee grade / band"),
            new("Employee.Department", "Department", "Employee", "String"),
            new("Employee.Location", "Location", "Employee", "String"),
            new("Employee.Age", "Age", "Employee", "Number"),
            new("Employee.ServiceYears", "Service Years", "Employee", "Number"),

            new("Salary.Basic", "Basic", "Salary", "Number", "Basic salary for the period"),
            new("Salary.Gross", "Gross", "Salary", "Number", "Gross earnings before deductions"),
            new("Salary.CTC", "CTC", "Salary", "Number"),
            new("Salary.Base", "Base Salary", "Salary", "Number", "Base salary assignment"),
            new("Salary.BaseSalary", "Base Salary", "Salary", "Number", "Base salary assignment"),
            new("Salary.MonthlyStipend", "Monthly Stipend", "Salary", "Number", "Effective-dated monthly stipend from Employee Payroll Setup"),
            new("Salary.Annual", "Annual Salary", "Salary", "Number", "Annualised base / CTC"),
            new("BaseSalary", "Base Salary", "Salary", "Number", "Base salary alias"),
            new("CTC", "CTC", "Salary", "Number", "Cost to Company alias"),
            new("Gross", "Gross", "Salary", "Number", "Gross salary alias"),
            new("Salary.HRA", "HRA", "Salary", "Number"),
            new("Salary.SpecialAllowance", "Special Allowance", "Salary", "Number"),
            new("Salary.Conveyance", "Conveyance", "Salary", "Number"),
            new("Basic", "Basic", "Salary", "Number", "Basic alias"),
            new("HRA", "HRA", "Salary", "Number", "HRA alias"),
            new("SpecialAllowance", "Special Allowance", "Salary", "Number", "Special Allowance alias"),
            new("Config.PayPeriodsPerYear", "Pay Periods Per Year", "Config", "Number", "e.g. 12 monthly, 26 biweekly"),

            new("HourlyRate", "Hourly Rate", "Rates", "Number", "Employee hourly rate"),
            new("DailyRate", "Daily Rate", "Rates", "Number", "Employee daily rate"),
            new("Salary.HourlyRate", "Hourly Rate", "Rates", "Number", "Employee hourly rate"),
            new("Salary.DailyRate", "Daily Rate", "Rates", "Number", "Employee daily rate"),

            new("Attendance.PresentDays", "Present Days", "Attendance", "Number"),
            new("Attendance.PaidDays", "Paid Days", "Attendance", "Number"),
            new("Attendance.PayableDays", "Payable Days", "Attendance", "Number"),
            new("Attendance.WorkingDays", "Working Days", "Attendance", "Number"),
            new("Attendance.LOPDays", "LOP Days", "Attendance", "Number"),
            new("Attendance.UnpaidLeave", "Unpaid Leave Days", "Attendance", "Number"),
            new("Attendance.OvertimeHours", "Overtime Hours", "Attendance", "Number"),
            new("Attendance.HoursWorked", "Hours Worked", "Attendance", "Number"),

            new("Variable.KpiScore", "KPI Score", "Variable", "Number", "Performance KPI score (0-100)"),
            new("KPI_Score", "KPI Score", "Variable", "Number", "Performance KPI score alias"),
            new("Variable.SalesVolume", "Sales Volume", "Variable", "Number", "Sales volume achieved"),
            new("SalesVolume", "Sales Volume", "Variable", "Number", "Sales volume alias"),
            new("Variable.CommissionRate", "Commission Rate", "Variable", "Number", "Commission percentage"),
            new("CommissionRate", "Commission Rate", "Variable", "Number", "Commission percentage alias"),
            new("Variable.Bonus", "Bonus Amount", "Variable", "Number", "Variable bonus"),

            new("Config.OvertimeMultiplier", "Overtime Multiplier", "Config", "Number", "Default 1.5"),

            new("Period.WorkingDays", "Working Days", "Period", "Number"),
            new("Period.CalendarDays", "Calendar Days", "Period", "Number"),
            new("Period.Month", "Month", "Period", "Number"),
            new("Period.Year", "Year", "Period", "Number"),

            new("Historical.PrevGross", "Previous Gross", "Historical", "Number"),
            new("Historical.YtdGross", "YTD Gross", "Historical", "Number"),
            new("Historical.YtdTax", "YTD Tax", "Historical", "Number"),

            new("Config.HraPercentHigh", "HRA % High", "Config", "Number", "Default 0.25"),
            new("Config.HraPercentLow", "HRA % Low", "Config", "Number", "Default 0.20"),
            new("Config.GrossThreshold", "Gross Threshold", "Config", "Number", "Default 50000"),
        };

        if (country == "IN")
        {
            list.Add(new("Config.PfWageCeiling", "PF Wage Ceiling", "Config", "Number",
                "Legacy alias for Config.PF.WageCeiling (from Statutory Rules)"));
            list.Add(new(GlobalPayrollIndiaPfFormula.WageCeilingVar, "PF Wage Ceiling", "Config", "Number",
                "India PF wage ceiling from Statutory Rules (PF-IN)"));
            list.Add(new(GlobalPayrollIndiaPfFormula.EmployeeRateVar, "PF Employee Rate %", "Config", "Number",
                "India employee PF rate % from Statutory Rules (PF-IN)"));
            list.Add(new(GlobalPayrollIndiaPfFormula.EmployerRateVar, "PF Employer Rate %", "Config", "Number",
                "India employer PF rate % from Statutory Rules — never deducted from employee net"));
            list.Add(new("Config.EsiWageCeiling", "ESI Wage Ceiling", "Config", "Number",
                "Legacy alias for Config.ESI.WageCeiling (from Statutory Rules)"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.WageCeilingVar, "ESI Wage Ceiling", "Config", "Number",
                "India ESI wage ceiling from Statutory Rules (ESI-IN)"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.EmployeeRateVar, "ESI Employee Rate %", "Config", "Number",
                "India employee ESI rate % from Statutory Rules (ESI-IN)"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.EmployerRateVar, "ESI Employer Rate %", "Config", "Number",
                "India employer ESI rate % from Statutory Rules — never deducted from employee net"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.ContinueCoverageVar, "ESI Continue Coverage", "Config", "Number",
                "1 when contribution-period continuation is enabled on ESI Statutory Rules"));
            list.Add(new("Component.HRA", "HRA Component", "Components", "Number",
                "HRA amount used in ESI eligible wage"));
            list.Add(new("Component.SPECIAL", "Special Allowance Component", "Components", "Number",
                "Special Allowance amount used in ESI eligible wage"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.EligibleWageVar, "ESI Eligible Wage", "Statutory", "Number",
                "Runtime: Basic + HRA + SPECIAL"));
            list.Add(new(GlobalPayrollIndiaEsiFormula.EligibleFlagVar, "ESI Eligible Flag", "Statutory", "Number",
                "Runtime: 1 when ESI applies for the period"));
            list.Add(new("Config.PT.HalfYearlyLiability", "PT Half-Yearly Liability", "Config", "Number",
                "Selected slab liability for the current PT assessment period"));
            list.Add(new("Config.PT.MonthlyInstallment", "PT Monthly Installment", "Config", "Number",
                "FLOOR(HalfYearlyLiability / 6) for months 1-5"));
            list.Add(new("Config.PT.RemainingLiability", "PT Remaining Liability", "Config", "Number",
                "Half-yearly liability minus amounts already deducted"));
            list.Add(new("Config.PT.IsReconciliationMonth", "PT Reconciliation Month Flag", "Config", "Number",
                "1 in the sixth month of the PT assessment period"));
            list.Add(new("Config.PT.AccumulatedWage", "PT Accumulated Wage", "Config", "Number",
                "Half-yearly accumulated PT wage (Basic+HRA+SPECIAL)"));
            list.Add(new("Statutory.PT.MonthlyWage", "PT Monthly Wage", "Statutory", "Number",
                "Basic + HRA + SPECIAL for the payroll month"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.AnnualGrossVar, "TDS Annual Gross", "Config", "Number",
                "Projected annual taxable salary from Statutory Rules (TDS-IN)"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.StandardDeductionVar, "TDS Standard Deduction", "Config", "Number",
                "Standard deduction for the selected TDS regime"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.EligibleDeductionsVar, "TDS Eligible Deductions", "Config", "Number",
                "Eligible exemptions and Chapter VI-A deductions for the selected regime"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.TaxableIncomeVar, "TDS Taxable Annual Income", "Config", "Number",
                "Annual gross minus standard and eligible deductions"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.AnnualTaxVar, "TDS Total Annual Tax", "Config", "Number",
                "Progressive slab tax after rebate, marginal relief, surcharge and cess"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.PriorTdsVar, "TDS Already Deducted", "Config", "Number",
                "Prior YTD + previous employer TDS already withheld"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.RemainingLiabilityVar, "TDS Remaining Annual Liability", "Config", "Number",
                "Calculated Annual Tax minus TDS Already Deducted"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.RemainingMonthsVar, "TDS Remaining Payroll Months", "Config", "Number",
                "Remaining payroll months in the financial year including current month"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.MonthlyTdsVar, "TDS Monthly Deduction", "Config", "Number",
                "Remaining Annual TDS Liability divided by Remaining Payroll Months"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.CessPercentVar, "TDS Cess %", "Config", "Number",
                "Health and Education Cess percentage from TDS-IN Statutory Rule"));
            list.Add(new(GlobalPayrollIndiaTdsFormula.RegimeCodeVar, "TDS Regime Code", "Config", "Number",
                "1 = New Regime, 2 = Old Regime"));
        }
        else if (country is "AE" or "SA")
        {
            // Salary (AED)
            list.Add(new("Salary.MonthlyGross", "Monthly Gross (AED)", "Salary", "Number",
                "Employee contractual monthly gross salary target in AED"));
            list.Add(new("Salary.LastMonthlyWage", "Last Monthly Wage (AED)", "Salary", "Number",
                "Applicable last monthly wage in AED for notice period recovery"));
            list.Add(new("Salary.TransportAllowance", "Transport Allowance (AED)", "Salary", "Number",
                "Employee-specific monthly transport allowance input in AED"));
            list.Add(new("Salary.PartTimeSalary", "Agreed Part-Time Salary (AED)", "Salary", "Number",
                "Employee contractual part-time salary amount in AED"));
            list.Add(new("Salary.InternshipStipend", "Monthly Internship Stipend (AED)", "Salary", "Number",
                "Employee-specific monthly internship stipend in AED"));
            list.Add(new("Input.ApprovedWorkingHours", "Approved Regular Working Hours", "Inputs", "Number",
                "Approved regular working hours for hourly-paid UAE employees"));
            list.Add(new("Input.HourlyRate", "Effective Hourly Wage Rate (AED/hr)", "Inputs", "Number",
                "Effective-dated hourly wage rate in AED for hourly-paid UAE employees"));
            list.Add(new("Input.AgreedPartTimeHours", "Agreed Part-Time Hours", "Inputs", "Number",
                "Effective-dated agreed part-time working hours for proration"));
            list.Add(new("Input.FullTimeReferenceHours", "Full-Time Reference Hours", "Inputs", "Number",
                "Standard full-time reference working hours for part-time proration (0 if fixed part-time salary)"));

            // Fixed Earning Component references (used by UAE_OTHER_BALANCE & dependent formulas)
            list.Add(new("Component.BASIC", "BASIC Component (AED)", "Components", "Number",
                "Calculated BASIC component amount in AED"));
            list.Add(new("Component.HOUSING", "HOUSING Component (AED)", "Components", "Number",
                "Calculated HOUSING component amount in AED"));
            list.Add(new("Component.TRANSPORT", "TRANSPORT Component (AED)", "Components", "Number",
                "Calculated TRANSPORT component amount in AED"));
            list.Add(new("Component.OTHER", "OTHER Component (AED)", "Components", "Number",
                "Calculated OTHER fixed allowance amount in AED"));

            // Approved Employee / Period Inputs (AED or Days/Hours)
            list.Add(new("Input.ApprovedSalesAmount", "Approved Sales Amount (AED)", "Inputs", "Number",
                "Approved sales volume for SALES_INCENTIVE (requires HR/Finance approval)"));
            list.Add(new("Input.SalesIncentiveApproved", "Sales Incentive Approved Flag (1/0)", "Inputs", "Number",
                "1 when the sales incentive transaction is formally approved, else 0"));
            list.Add(new("Input.SalesDuplicateTransactionFlag", "Sales Duplicate Guard Flag (1/0)", "Inputs", "Number",
                "1 when a duplicate sales incentive transaction for the same source/period is detected, else 0"));
            list.Add(new("Input.ApprovedVariablePay", "Approved Variable Pay (AED)", "Inputs", "Number",
                "Approved variable pay / bonus amount for VARIABLE_PAY"));
            list.Add(new("Input.VariablePayApproved", "Variable Pay Approved Flag (1/0)", "Inputs", "Number",
                "1 when the variable pay transaction is formally approved, else 0"));
            list.Add(new("Input.VariablePayDuplicateFlag", "Variable Pay Duplicate Guard Flag (1/0)", "Inputs", "Number",
                "1 when a duplicate variable pay transaction is detected, else 0"));
            list.Add(new("Input.ApprovedClaimAmount", "Approved Travel Claim (AED)", "Inputs", "Number",
                "Approved travel reimbursement claim in AED (separate from fixed salary)"));
            list.Add(new("Input.ApprovedOvertimeHours", "Approved Overtime Hours", "Inputs", "Number",
                "Approved overtime hours from Time Masters / attendance snapshot"));
            list.Add(new("Input.NormalOvertimeHours", "Approved Normal OT Hours", "Inputs", "Number",
                "Approved normal working-day overtime hours"));
            list.Add(new("Input.NightOvertimeHours", "Approved Night OT Hours", "Inputs", "Number",
                "Approved night overtime hours (10pm–4am)"));
            list.Add(new("Input.RestDayOvertimeHours", "Approved Rest-Day OT Hours", "Inputs", "Number",
                "Approved rest-day overtime hours (when cash payment chosen instead of substitute rest day)"));
            list.Add(new("Input.RestDaysWorked", "Weekly Rest Days Worked", "Inputs", "Number",
                "Approved weekly rest days worked for UAE Weekly Rest Day Overtime"));
            list.Add(new("Input.SubstituteRestDays", "Approved Substitute Rest Days", "Inputs", "Number",
                "Approved substitute rest days granted (suppresses cash rest-day overtime to prevent duplicate compensation)"));
            list.Add(new("Input.IsShiftWorker", "Shift Worker Flag (1/0)", "Inputs", "Number",
                "1 when employee is a shift worker (excluded from UAE Article 19 special night OT premium by default), 0 otherwise"));
            list.Add(new("Input.OvertimeApprovedFlag", "Overtime Approved Flag (1/0)", "Inputs", "Number",
                "1 when overtime records are formally approved for payroll payout, 0 otherwise"));
            list.Add(new("Input.OvertimeDuplicateFlag", "Overtime Duplicate Guard (1/0)", "Inputs", "Number",
                "1 when duplicate approved overtime is detected for the same period, 0 otherwise"));
            list.Add(new("Config.OvertimeDailyDivisor", "Overtime Daily Wage Divisor", "Config", "Number",
                "Configurable daily wage divisor for UAE Overtime (default 30)"));
            list.Add(new("Config.NormalOtMultiplier", "Normal Overtime Multiplier", "Config", "Number",
                "Configurable Normal OT multiplier (UAE reference minimum 1.25 / +25%)"));
            list.Add(new("Config.NormalOtMaxHours", "Normal Overtime Maximum Hours", "Config", "Number",
                "Optional maximum Normal OT hours cap (0 = disabled)"));
            list.Add(new("Config.NightOtMultiplier", "Night Overtime Multiplier", "Config", "Number",
                "Configurable Night OT multiplier (UAE reference minimum 1.50 / +50%)"));
            list.Add(new("Config.NightOtMaxHours", "Night Overtime Maximum Hours", "Config", "Number",
                "Optional maximum Night OT hours cap (0 = disabled)"));
            list.Add(new("Config.NightOtExcludeShiftWorkers", "Exclude Shift Workers from Night OT (1/0)", "Config", "Number",
                "1 excludes shift workers from special UAE Article 19 night OT premium (default), 0 allows policy override"));
            list.Add(new("Config.RestDayCompensationPaid", "Rest Day Paid Compensation Flag (1/0)", "Config", "Number",
                "1 for Paid Compensation alternative, 0 for Substitute Rest Day"));
            list.Add(new("Config.RestDayOtMultiplier", "Weekly Rest Day Multiplier", "Config", "Number",
                "Configurable Weekly Rest Day paid compensation multiplier (UAE reference minimum 1.50 / +50%)"));
            list.Add(new("Input.PublicHolidayOvertimeHours", "Approved Public-Holiday OT Hours", "Inputs", "Number",
                "Approved UAE public-holiday overtime hours"));
            list.Add(new("Input.EligibleUnusedLeaveDays", "Eligible Unused Leave Days", "Inputs", "Number",
                "Approved eligible unused annual leave days for LEAVE_ENCASHMENT"));
            list.Add(new("Config.LeaveWageDivisor", "Leave Encashment Daily Wage Divisor", "Config", "Number",
                "Configurable daily wage divisor for UAE termination leave encashment (default 30)"));
            list.Add(new("Config.MaxEncashableDays", "Maximum Encashable Leave Days", "Config", "Number",
                "Optional configurable cap on encashable leave days"));
            list.Add(new("Config.LeaveEncashmentMaxPayout", "Leave Encashment Maximum Payout (AED)", "Config", "Number",
                "Optional configurable maximum payout cap for termination leave encashment"));
            list.Add(new("Input.LeaveEncashmentDuplicateFlag", "Leave Encashment Duplicate Guard", "Inputs", "Number",
                "1 when duplicate leave encashment is detected for the same settlement run"));
            list.Add(new("Input.ApprovedAdvanceInstalment", "Approved Advance Instalment (AED)", "Inputs", "Number",
                "Approved monthly salary advance recovery instalment in AED"));
            list.Add(new("Input.OutstandingAdvanceBalance", "Outstanding Advance Balance (AED)", "Inputs", "Number",
                "Remaining unpaid employee salary advance balance in AED"));
            list.Add(new("Input.ApprovedEMI", "Approved Loan EMI (AED)", "Inputs", "Number",
                "Approved scheduled monthly loan EMI recovery in AED"));
            list.Add(new("Input.OutstandingLoanBalance", "Outstanding Loan Balance (AED)", "Inputs", "Number",
                "Remaining principal/balance of active approved employee loan in AED"));
            list.Add(new("Input.ApprovedFineAmount", "Approved Fine Amount (AED)", "Inputs", "Number",
                "Authorized disciplinary fine amount in AED (subject to 5% wage cap)"));
            list.Add(new("Input.ApprovedDamageRecovery", "Approved Damage Recovery (AED)", "Inputs", "Number",
                "Verified and authorized company-property damage recovery in AED"));
            list.Add(new("Input.DamageOutstandingBalance", "Damage Recovery Outstanding Balance (AED)", "Inputs", "Number",
                "Remaining approved damage recovery balance across installments in AED"));
            list.Add(new("Input.DamageRecoveryApproved", "Damage Recovery Approved Flag (1/0)", "Inputs", "Number",
                "1 when the damage recovery transaction is formally approved, else 0"));
            list.Add(new("Input.DeductionApprovedFlag", "Deduction Approved Flag (1/0)", "Inputs", "Number",
                "1 when employee deduction is formally approved for payroll recovery, else 0"));
            list.Add(new("Input.DeductionDuplicateFlag", "Deduction Duplicate Guard (1/0)", "Inputs", "Number",
                "1 when duplicate deduction is detected in the same payroll period, else 0"));
            list.Add(new("Input.IncidentCount", "Approved Incident / Occurrence Count", "Inputs", "Number",
                "Number of approved occurrences/incidents for fine or other deduction"));
            list.Add(new("Input.OtherDeductionAmount", "Approved Other Deduction Amount (AED)", "Inputs", "Number",
                "Approved fixed or instalment amount for Other Deduction"));
            list.Add(new("Input.OtherDeductionOutstandingBalance", "Other Deduction Outstanding Balance (AED)", "Inputs", "Number",
                "Remaining unpaid balance for installment-based Other Deduction"));
            list.Add(new("Input.OutstandingCopayBalance", "Outstanding Health Co-pay Balance (AED)", "Inputs", "Number",
                "Remaining unpaid employee health co-payment balance"));
            list.Add(new("Input.NoticePeriodRequired", "Notice Period Required (Days)", "Inputs", "Number",
                "Contractual notice period days required"));
            list.Add(new("Input.NoticePeriodServed", "Notice Period Served (Days)", "Inputs", "Number",
                "Notice period days actually served by employee"));
            list.Add(new("Input.OriginalObligationAmount", "Original Advance/Loan/Damage Amount (AED)", "Inputs", "Number",
                "Original approved obligation amount for visibility breakdown"));
            list.Add(new("Input.AlreadyRecoveredAmount", "Already Recovered Amount (AED)", "Inputs", "Number",
                "Total amount recovered prior to this payroll period"));
            list.Add(new("Input.ExistingPeriodDeductions", "Other Period Deductions (AED)", "Inputs", "Number",
                "Sum of other deductions already applied in the same payroll period for aggregate safety validation"));
            list.Add(new("Config.DeductionPercentage", "Deduction Percentage (%)", "Config", "Number",
                "Configurable deduction percentage of eligible salary base"));
            list.Add(new("Config.AmountPerOccurrence", "Amount Per Occurrence / Incident (AED)", "Config", "Number",
                "Configurable fixed amount per approved occurrence or incident"));
            list.Add(new("Config.MaxMonthlyDeduction", "Maximum Monthly Deduction Cap (AED)", "Config", "Number",
                "Optional configurable maximum monthly recovery cap (0 = disabled)"));
            list.Add(new("Config.DeductionFixedAmount", "Fixed Approved Recovery Amount (AED)", "Config", "Number",
                "Configurable fixed recovery amount for notice or fixed deductions"));
            list.Add(new("Config.PayrollDivisor", "Payroll Divisor (Days)", "Config", "Number",
                "Configurable payroll day divisor for daily wage calculation (default 30)"));
            list.Add(new("Config.MaximumRecoveryDays", "Maximum Damage Recovery Days", "Config", "Number",
                "Configurable maximum days of daily wage recoverable per period (default 5)"));
            list.Add(new("Config.ApplyMaxWageLimit", "Apply Maximum Wage Limit (1/0)", "Config", "Number",
                "1 to enforce daily wage x maximum recovery days cap, else 0"));
            list.Add(new("Config.ApplyMonthlyDamageCap", "Apply Optional Monthly Damage Cap (1/0)", "Config", "Number",
                "1 to enforce optional fixed monthly recovery cap, else 0"));
            list.Add(new("Salary.SelectedComponents", "Selected Wage Components (AED)", "Salary", "Number",
                "Sum of configured salary components selected as the wage base in AED"));
            list.Add(new("Config.MinMonthlyDeduction", "Minimum Recovery Per Period (AED)", "Config", "Number",
                "Optional minimum advance or loan recovery per payroll period (0 = disabled)"));
            list.Add(new("Config.MaxRecoverySalaryPct", "Maximum Recovery % of Salary", "Config", "Number",
                "Optional cap limiting recovery to a percentage of selected salary base (0 = disabled)"));
            list.Add(new("Config.FullBalancePolicyAllowed", "Full Balance Recovery Policy Flag (1/0)", "Config", "Number",
                "1 when approved repayment policy permits full outstanding balance recovery, else 0"));
            list.Add(new("Input.LoanRecordActiveFlag", "Advance/Loan Active Status Flag (1/0)", "Inputs", "Number",
                "1 when advance or loan record is active and approved (0 = cancelled/rejected/inactive)"));
            list.Add(new("Input.RecoveryStartDateReachedFlag", "Recovery Start Date Reached Flag (1/0)", "Inputs", "Number",
                "1 when payroll period is on or after approved repayment start date, else 0"));
            list.Add(new("Input.EmployeeActiveFlag", "Employee Active & Salary Available Flag (1/0)", "Inputs", "Number",
                "1 when employee is active and eligible for payroll deduction, else 0"));
            list.Add(new("Config.MaxLopDays", "Maximum LOP Days per Payroll", "Config", "Number",
                "Optional maximum LOP days cap per payroll period (0 = disabled)"));
            list.Add(new("Config.AggregateDeductionLimitPct", "Aggregate Statutory Deduction Cap (%)", "Config", "Number",
                "Configurable aggregate deduction reference limit percentage (default 50%)"));
            list.Add(new("Input.EosbEligibleFlag", "EOSB Eligibility Flag (1/0)", "Inputs", "Number",
                "1 when employee is eligible for UAE EOSB gratuity, 0 otherwise"));
            list.Add(new("Input.EosbDuplicateFlag", "EOSB Duplicate Guard (1/0)", "Inputs", "Number",
                "1 when duplicate EOSB gratuity is detected for the same settlement, 0 otherwise"));
            list.Add(new("Input.GpssaEligibleNationality", "GPSSA Eligible Nationality Flag (1/0)", "Inputs", "Number",
                "1 when employee holds eligible UAE nationality for GPSSA, 0 otherwise"));
            list.Add(new("Input.GpssaRegistered", "GPSSA Registered Flag (1/0)", "Inputs", "Number",
                "1 when employee is registered with GPSSA, 0 otherwise"));
            list.Add(new("Input.GpssaDuplicateFlag", "GPSSA Duplicate Guard (1/0)", "Inputs", "Number",
                "1 when duplicate GPSSA contribution is detected for the payroll period, 0 otherwise"));
            list.Add(new("Config.GPSSA.ApplyFloor", "GPSSA Apply Wage Floor (1/0)", "Config", "Number",
                "1 applies configured minimum pensionable wage floor, 0 disables floor"));
            list.Add(new("Config.GPSSA.ApplyCeiling", "GPSSA Apply Wage Ceiling (1/0)", "Config", "Number",
                "1 applies configured maximum pensionable wage ceiling, 0 disables ceiling"));
            list.Add(new("Input.DamageDuplicateRecoveryFlag", "Duplicate Recovery Guard Flag (1/0)", "Inputs", "Number",
                "1 when this damage recovery transaction was already recovered in the period, else 0"));
            list.Add(new("Input.ApprovedRecovery", "Approved Damage Recovery Alias (AED)", "Inputs", "Number",
                "Legacy alias for Input.ApprovedDamageRecovery"));
            list.Add(new("Input.ApprovedWithheldAmount", "Approved Withheld Amount (AED)", "Inputs", "Number",
                "Temporarily withheld salary tracked separately for future release"));
            list.Add(new("Input.UnservedNoticeDays", "Unserved Notice Days", "Inputs", "Number",
                "HR-approved unserved notice period shortfall days during separation"));
            list.Add(new("Input.ApprovedUnpaidDays", "Approved Unpaid Days (LOP)", "Inputs", "Number",
                "Approved unpaid leave / absence days from Time Masters snapshot"));
            list.Add(new("Input.EligibleMedicalBill", "Eligible Medical Bill (AED)", "Inputs", "Number",
                "Approved medical claim bill eligible for employee co-payment in AED"));
            list.Add(new("Input.CopayPercentage", "Health Co-Pay Percentage (%)", "Inputs", "Number",
                "Configured employee health insurance co-payment percentage (%)"));
            list.Add(new("Input.ApprovedCopay", "Approved Health Co-Pay Alias (AED)", "Inputs", "Number",
                "Authorized employee health insurance co-pay / upgrade in AED"));

            // Configuration Parameters (Effective-dated per Tenant / Legal Entity)
            list.Add(new("Config.PayrollDivisor", "Payroll Day Divisor", "Config", "Number",
                "Configured monthly payroll day divisor (e.g. 30) for LOP and Notice Recovery"));
            list.Add(new("Config.CommissionRate", "Sales Commission Rate (%)", "Config", "Number",
                "Effective-dated sales commission percentage (e.g. 5 for 5%)"));
            list.Add(new("Config.SalesMinimumThreshold", "Sales Minimum Threshold (AED)", "Config", "Number",
                "Optional minimum approved sales threshold required before commission applies"));
            list.Add(new("Config.SalesMaxIncentive", "Sales Maximum Incentive Cap (AED)", "Config", "Number",
                "Optional maximum sales incentive payout cap per payroll period in AED"));
            list.Add(new("Config.VariablePayMaxCap", "Variable Pay Maximum Cap (AED)", "Config", "Number",
                "Optional maximum variable pay cap per payroll period in AED"));
            list.Add(new("Config.ClaimLimit", "Travel Claim Limit (AED)", "Config", "Number",
                "Effective-dated policy cap for travel reimbursements in AED"));
            list.Add(new("Config.NormalHoursPerDay", "Normal Hours Per Day", "Config", "Number",
                "Configured normal daily working hours (UAE standard: 8)"));
            list.Add(new("Config.MonthlyFineLimit", "Monthly Disciplinary Fine Limit (AED)", "Config", "Number",
                "Maximum monthly disciplinary fine limit (UAE Labour Law 5% wage ceiling)"));
            list.Add(new("Config.FineLimit", "Disciplinary Fine Limit Alias (AED)", "Config", "Number",
                "Legacy alias for Config.MonthlyFineLimit"));
            list.Add(new("Config.MonthlyDamageLimit", "Monthly Damage Recovery Limit (AED)", "Config", "Number",
                "Maximum monthly damage recovery limit (UAE Labour Law 5 days' wage ceiling unless court-ordered)"));
            list.Add(new("Config.EmployeeCopayLimit", "Employee Health Co-Pay Limit (AED)", "Config", "Number",
                "Configured monthly cap for employee health insurance co-pay in AED"));
            list.Add(new("Config.EmployeePlanLimit", "Employee Health Plan Limit Alias (AED)", "Config", "Number",
                "Legacy alias for Config.EmployeeCopayLimit"));
            list.Add(new("Config.GratuityRate", "Gratuity Rate", "Config", "Number",
                "Configured employer EOSB accrual factor"));

            // UAE Statutory Rule Parameters (sourced from versioned Statutory Rules — never hardcoded)
            list.Add(new("Salary.ContributionAccountSalary", "Contribution Account Salary (AED)", "Salary", "Number",
                "Pensionable contribution account salary in AED for GPSSA / GCC pension calculations"));
            list.Add(new("Employee.ServiceDays", "Employee Service Days (EOSB)", "Employee", "Number",
                "Actual continuous service days from joining date to termination / payroll period date"));
            list.Add(new("Employee.UnpaidAbsenceDays", "Employee Unpaid Absence Days (EOSB)", "Employee", "Number",
                "Unpaid absence days excluded from eligible EOSB gratuity service where legally applicable"));
            list.Add(new("Employee.EligibleServiceYears", "Employee Eligible Service Years (EOSB)", "Employee", "Number",
                "Unrounded eligible continuous service years ((ServiceDays - UnpaidAbsenceDays) / 365) supporting partial years"));
            list.Add(new("Employee.ServiceYears", "Employee Service Years (EOSB Input)", "Employee", "Number",
                "Whole years portion of service period for EOSB Test & Preview"));
            list.Add(new("Employee.ServiceMonths", "Employee Service Months (EOSB Input)", "Employee", "Number",
                "Additional months (0–11) portion of service period for EOSB Test & Preview"));
            list.Add(new("Config.EOSB.MinEligibleServiceYears", "EOSB Minimum Eligible Service (Years)", "Statutory", "Number",
                "Configured minimum eligible service years required for EOSB gratuity (default 1)"));
            list.Add(new("Config.EOSB.ServiceThresholdYears", "EOSB Service Tier Threshold (Years)", "Statutory", "Number",
                "Configured years threshold separating first and subsequent gratuity rates (default 5)"));
            list.Add(new("Config.EOSB.FirstPeriodDaysPerYear", "EOSB First Period Rate (Days/Year)", "Statutory", "Number",
                "Configured gratuity days per eligible service year up to threshold (default 21)"));
            list.Add(new("Config.EOSB.SubsequentPeriodDaysPerYear", "EOSB Subsequent Period Rate (Days/Year)", "Statutory", "Number",
                "Configured gratuity days per eligible service year beyond threshold (default 30)"));
            list.Add(new("Config.EOSB.DayDivisor", "EOSB Monthly Day Divisor", "Statutory", "Number",
                "Configured daily wage divisor for EOSB basic wage calculation (default 30)"));
            list.Add(new("Config.EOSB.MaxCapMonths", "EOSB Maximum Cap (Months of Base)", "Statutory", "Number",
                "Configured maximum EOSB gratuity cap in months of eligible salary base (default 24)"));
            list.Add(new("Config.EOSB.MaxCapAmount", "EOSB Maximum Cap (Fixed AED)", "Statutory", "Number",
                "Optional fixed maximum EOSB gratuity cap in AED (0 when uncapped by fixed amount)"));
            list.Add(new("Config.EOSB.ProratePartialYear", "EOSB Pro-rata Partial Year (1/0)", "Statutory", "Number",
                "1 when partial service years are prorated proportionally, 0 for completed years only"));
            list.Add(new("Payroll.TerminationDate", "Payroll Termination Date (YYYYMMDD)", "Payroll", "Number",
                "Employee termination / final settlement date used for EOSB boundary calculations"));
            list.Add(new("Input.IloePayrollDeductionAuthorized", "ILOE Payroll Deduction Authorized (1/0)", "Input", "Number",
                "1 when employee's ILOE policy & payment arrangement authorize payroll deduction, else 0"));
            list.Add(new("Input.EligibleServiceYears", "Eligible Service Years (EOSB Legacy Alias)", "Input", "Number",
                "Completed service years excluding unpaid absence (proportional partial years supported)"));
            list.Add(new("Config.GPSSA.EmployeeRate", "GPSSA Employee Rate (%)", "Statutory", "Number",
                "Effective-dated GPSSA employee contribution rate % from UAE-GPSSA"));
            list.Add(new("Config.GPSSA.EmployerRate", "GPSSA Employer Rate (%)", "Statutory", "Number",
                "Effective-dated GPSSA employer contribution rate % from UAE-GPSSA"));
            list.Add(new("Config.GPSSA.WageCeiling", "GPSSA Wage Ceiling (AED)", "Statutory", "Number",
                "GPSSA maximum contribution salary (e.g. AED 70,000 under Law 57/2023 private sector)"));
            list.Add(new("Config.GPSSA.WageFloor", "GPSSA Wage Floor (AED)", "Statutory", "Number",
                "GPSSA minimum contribution salary (e.g. AED 3,000 under Law 57/2023 private sector)"));
            list.Add(new("Config.GPSSA.GovernmentSupportRate", "GPSSA Government Support Rate (%)", "Statutory", "Number",
                "Qualifying private-sector government support rate % (e.g. 2.5% under Old/New GPSSA scheme)"));
            list.Add(new("Config.GPSSA.GovernmentSupportMaxSalary", "GPSSA Government Support Threshold (AED)", "Statutory", "Number",
                "Maximum contribution salary for government support eligibility (e.g. AED 20,000 under Law 57/2023; 0 if uncapped)"));
            list.Add(new("Config.GPSSA.GovernmentSupportEligible", "GPSSA Government Support Eligible (1/0)", "Statutory", "Number",
                "1 when employee and private-sector employer satisfy GPSSA government support eligibility, else 0"));
            list.Add(new("Config.GPSSA.ContributionSalary", "GPSSA Capped Contribution Salary (AED)", "Statutory", "Number",
                "Contribution salary after applying configured GPSSA minimum and maximum limits"));
            list.Add(new("Config.GCC.EmployeeRate", "GCC Employee Rate (%)", "Statutory", "Number",
                "Home-country GCC social insurance employee rate % from UAE-GCC-SOCIAL"));
            list.Add(new("Config.GCC.EmployerRate", "GCC Employer Rate (%)", "Statutory", "Number",
                "Home-country GCC social insurance employer rate % from UAE-GCC-SOCIAL"));
            list.Add(new("Config.GCC.WageCeiling", "GCC Wage Ceiling (AED)", "Statutory", "Number",
                "Home-country GCC social insurance wage ceiling (0 if uncapped)"));
            list.Add(new("Config.ILOE.SubscriptionPremium", "ILOE Subscription Premium (AED)", "Statutory", "Number",
                "Configured ILOE monthly subscription amount (AED 5 or AED 10 before VAT)"));
            list.Add(new("Config.ILOE.CategoryAThreshold", "ILOE Category A Basic Threshold (AED)", "Statutory", "Number",
                "Published ILOE Category A Basic salary threshold (AED 16,000)"));
            list.Add(new("Config.ILOE.CategoryAPremium", "ILOE Category A Premium (AED/mo)", "Statutory", "Number",
                "Published ILOE Category A monthly premium before VAT (AED 5)"));
            list.Add(new("Config.ILOE.CategoryBPremium", "ILOE Category B Premium (AED/mo)", "Statutory", "Number",
                "Published ILOE Category B monthly premium before VAT (AED 10)"));
            list.Add(new("Config.ILOE.VatRate", "ILOE VAT Rate (%)", "Statutory", "Number",
                "UAE VAT percentage applied to ILOE subscription premium (5%)"));
            list.Add(new("Config.Pension.EmployerRate", "Employer Pension Rate (%)", "Statutory", "Number",
                "Resolved GPSSA/GCC employer pension contribution rate % from UAE-EMPLOYER-PENSION"));
            list.Add(new("Config.Pension.WageFloor", "Employer Pension Wage Floor (AED)", "Statutory", "Number",
                "Resolved GPSSA/GCC minimum contribution salary (AED)"));
            list.Add(new("Config.Pension.WageCeiling", "Employer Pension Wage Ceiling (AED)", "Statutory", "Number",
                "Resolved GPSSA/GCC maximum contribution salary (AED, 0 if uncapped)"));
            list.Add(new("Config.Pension.FixedContribution", "Employer Pension Fixed Contribution (AED)", "Statutory", "Number",
                "Configured fixed monthly employer pension contribution in AED when Fixed method is selected"));
            list.Add(new("Config.Pension.ExcludeGpssaCovered", "Exclude GPSSA-Covered Employees (1/0)", "Statutory", "Number",
                "1 when employees covered under GPSSA are excluded to prevent duplicate employer pension contributions"));
            list.Add(new("Employee.IsGpssaCovered", "Employee Covered Under GPSSA (1/0)", "Employee", "Number",
                "1 when the employee has an active GPSSA statutory pension assignment, else 0"));
        }
        else if (country == "US")
        {
            list.Add(new("Config.SocialSecurityWageBase", "SS Wage Base", "Config", "Number"));
            list.Add(new("Config.FicaEmployeeRate", "FICA Employee Rate", "Config", "Number"));
        }
        else if (country is "GB" or "UK")
        {
            list.Add(new("Config.NiPrimaryThreshold", "NI Primary Threshold", "Config", "Number"));
            list.Add(new("Config.EmployeePensionRate", "Employee Pension Rate", "Config", "Number"));
            list.Add(new("Config.EmployerPensionRate", "Employer Pension Rate", "Config", "Number"));
            AddStatutoryAliases(list, "GB",
            [
                ("PAYE-GB", "PAYE"),
                ("NI-EE-GB", "Employee NI"),
                ("NI-ER-GB", "Employer NI"),
                ("PENSION-GB", "Pension"),
                ("STUDENT-LOAN-GB", "Student Loan"),
            ]);
        }
        else if (country == "LK")
        {
            list.Add(new("Config.ApitPersonalRelief", "APIT Personal Relief", "Config", "Number"));
            AddStatutoryAliases(list, "LK",
            [
                ("EPF-LK", "EPF"),
                ("ETF-LK", "ETF"),
                ("APIT-LK", "APIT"),
            ]);
        }

        if (country == "US")
        {
            AddStatutoryAliases(list, "US",
            [
                ("FED-US", "Federal Withholding"),
                ("STATE-US", "State Withholding"),
                ("SS-US", "Social Security"),
                ("MED-US", "Medicare"),
            ]);
        }
        else if (country == "AE")
        {
            AddStatutoryAliases(list, "AE",
            [
                ("UAE-GPSSA", "GPSSA Pension"),
                ("UAE-GCC-SOCIAL", "GCC Social Insurance"),
                ("UAE-ILOE", "ILOE Unemployment Insurance"),
                ("UAE-EMPLOYER-PENSION", "Employer Pension"),
                ("UAE-EOSB", "End of Service Gratuity (EOSB)"),
                ("GPSSA-AE", "GPSSA (Legacy Alias)"),
                ("GRATUITY-AE", "Gratuity (Legacy Alias)"),
                ("WPS-AE", "WPS"),
            ]);
        }
        else if (country == "IN")
        {
            AddStatutoryAliases(list, "IN",
            [
                ("PF-IN", "PF"),
                ("ESI-IN", "ESI"),
                ("PT-TN", "Professional Tax"),
                ("TDS-IN", "TDS"),
            ]);
        }

        return list;
    }

    public static IReadOnlySet<string> GetVariableCodes(string? countryCode) =>
        GetVariables(countryCode).Select(v => v.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

    static void AddStatutoryAliases(
        List<VariableDef> list,
        string country,
        IReadOnlyList<(string RuleCode, string Label)> rules)
    {
        foreach (var (ruleCode, label) in rules)
        {
            list.Add(new($"Statutory.{ruleCode}", label, "Statutory", "Number",
                $"{country} statutory — rule {ruleCode}"));

            var friendly = ruleCode switch
            {
                "FED-US" => new[] { "FederalWithholding", "Federal" },
                "SS-US" => new[] { "SocialSecurity" },
                "MED-US" => new[] { "Medicare" },
                "STATE-US" => new[] { "StateWithholding" },
                "PAYE-GB" => new[] { "Paye", "PAYE" },
                "NI-EE-GB" => new[] { "NiEmployee", "NI", "EmployeeNi" },
                "NI-ER-GB" => new[] { "NiEmployer", "EmployerNi" },
                "STUDENT-LOAN-GB" => new[] { "StudentLoan" },
                "PF-IN" => new[] { "PF" },
                "ESI-IN" => new[] { "ESI" },
                "PT-TN" => new[] { "PT" },
                "GPSSA-AE" => new[] { "GPSSA" },
                "GRATUITY-AE" => new[] { "Gratuity", "EOS" },
                "EPF-LK" => new[] { "EPF" },
                "ETF-LK" => new[] { "ETF" },
                "APIT-LK" => new[] { "APIT" },
                _ => Array.Empty<string>(),
            };

            foreach (var alias in friendly)
            {
                list.Add(new($"Statutory.{alias}", $"{label} ({alias})", "Statutory", "Number",
                    $"Alias for Statutory.{ruleCode}"));
            }
        }
    }
}
