using Hrms.Services.Implementation.Payroll;
var slabs = "0:400000:0|400001:800000:5|800001:1200000:10|1200001:1600000:15|1600001:2000000:20|2000001:2400000:25|2400000::30";
var cond = """{"calculationMode":"Yearly","useAnnualSlabs":true,"considerDeclarations":true,"includePreviousEmployer":true,"applyRebate87A":true,"healthEducationCess":true,"healthEducationCessPercent":4,"considerSurcharge":false,"standardDeduction":75000,"projectionMethod":"YtdPlusProjectedRemaining","noMaxAnnualTaxable":true,"minAnnualTaxableIncome":400000}""";
var tds = new StatutorySpec("TDS","IN",null,null,null,null,true,null,null,slabs,"TDS-IN",Guid.NewGuid(),"Taxable",null,null,"Slab",cond,"New","2026-27");
var statutes = new StatutorySpec[] {
  new("PF","IN",0.12m,null,null,15000m,true,0.12m,null,null,"PF-IN"),
  new("ESI","IN",0.0075m,null,null,21000m,true,0.0325m,null,null,"ESI-IN"),
  new("PT","TN",null,1250m,null,null,true,null,"3,9",null,"PT-TN"),
  tds
};
var components = new System.Collections.Generic.List<PayComponentSpec> {
  new("BASIC","BASIC","Earning","PercentOf",50m,"MASTER",null,null,true,true,false,1,true),
  new("HRA","HRA","Earning","PercentOf",25m,"MASTER",null,null,true,false,false,2,true),
  new("LTA","LTA","Earning","FixedAmount",null,null,5340m,null,true,false,false,3,true),
  new("SPECIAL","SPECIAL","Earning","Balance",null,null,null,null,true,false,false,4,true),
  new("OTHER_EARN","OTHER_EARN","Earning","FixedAmount",null,null,0m,null,true,false,false,5,true),
  new("PF","PF","Deduction","Statutory",null,null,0m,null,false,false,false,6,false),
  new("ESI","ESI","Deduction","Statutory",null,null,0m,null,false,false,false,7,false),
  new("PT","PT","Deduction","Statutory",null,null,0m,null,false,false,false,8,false),
  new("VPF","VPF","Deduction","FixedAmount",null,null,0m,null,false,false,false,9,false),
  new("TDS","TDS","Deduction","Statutory",null,null,0m,null,false,false,false,10,false),
  new("OTHER_DED","OTHER_DED","Deduction","FixedAmount",null,null,0m,null,false,false,false,11,false),
};
var result = SalaryCalculationEngine.Calculate(200000m, components, statutes, new AttendanceInput(30,30,0,0,0,0), payrollMonth:11, approvedTaxDeductionAnnual:150000m, taxRegime:"New", tdsContext:new TdsRuntimeContext(0,0,4));
System.Console.WriteLine($"G={result.GrossEarnings} TDS={result.Lines.Single(l=>l.Code==\"TDS\").Amount}");
System.Console.WriteLine($"TDS snap monthly={result.Tds?.MonthlyTaxableIncome} annualTaxable={result.Tds?.EstimatedAnnualTaxableIncome} annualTax={result.Tds?.AnnualTaxLiability} remPay={result.Tds?.RemainingSalaryPayments} current={result.Tds?.CurrentTds}");
System.Console.WriteLine(result.CalculationTrace);
