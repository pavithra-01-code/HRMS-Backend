#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Employee", Schema = "emp")]
[Index("CompanyId", "DepartmentId", Name = "IX_emp_Employee_DepartmentId")]
[Index("CompanyId", "EmploymentStatus", Name = "IX_emp_Employee_EmploymentStatus")]
[Index("CompanyId", "LastName", "FirstName", Name = "IX_emp_Employee_LastName_FirstName")]
[Index("PublicId", Name = "UX_emp_Employee_PublicId", IsUnique = true)]
public partial class Employee
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string EmployeeCode { get; set; } = null!;

    [StringLength(100)]
    public string FirstName { get; set; } = null!;

    [StringLength(100)]
    public string? MiddleName { get; set; }

    [StringLength(100)]
    public string LastName { get; set; } = null!;

    [StringLength(256)]
    public string? WorkEmail { get; set; }

    [StringLength(256)]
    public string? PersonalEmail { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(30)]
    public string? WorkPhone { get; set; }

    [StringLength(10)]
    public string? WorkExtension { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    [StringLength(20)]
    public string? Gender { get; set; }

    [StringLength(20)]
    public string? MaritalStatus { get; set; }

    [StringLength(60)]
    public string? Nationality { get; set; }

    [StringLength(50)]
    public string? BloodGroup { get; set; }

    public DateOnly? WeddingAnniversary { get; set; }

    [StringLength(200)]
    public string? FatherOrSpouseName { get; set; }

    [StringLength(500)]
    public string? PhotoUrl { get; set; }

    public long? BranchId { get; set; }

    public long? DepartmentId { get; set; }

    public long? DesignationId { get; set; }

    public long? ReportingManagerId { get; set; }

    public long? SecondaryManagerId { get; set; }

    public long? ShiftId { get; set; }

    [StringLength(200)]
    public string? WorkLocation { get; set; }

    public DateOnly JoinDate { get; set; }

    public DateOnly? ProbationEndDate { get; set; }

    public DateOnly? ConfirmationDate { get; set; }

    public DateOnly? TerminationDate { get; set; }

    [StringLength(30)]
    public string EmploymentType { get; set; } = null!;

    [StringLength(30)]
    public string EmploymentStatus { get; set; } = null!;

    /// <summary>Payroll employee category code (e.g. JUNIOR, PERMANENT) — independent of designation/department.</summary>
    [StringLength(50)]
    public string? EmployeeCategoryCode { get; set; }

    public bool IsTeamLead { get; set; }

    /// <summary>Office web check-in flag from hrms. Work-from-home punch still uses approved WFH plus AllowWebPunch.</summary>
    public bool IsWebCheckIn { get; set; }

    /// <summary>Approved Professional Tax exemption (effective-dated).</summary>
    public bool IsPtExempt { get; set; }

    public DateOnly? PtExemptFrom { get; set; }

    public DateOnly? PtExemptTo { get; set; }

    [StringLength(500)]
    public string? PtExemptReason { get; set; }

    public long? PtExemptApprovedBy { get; set; }

    [Precision(3)]
    public DateTime? PtExemptApprovedAt { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [InverseProperty("Employee")]
    public virtual ICollection<Appraisal> Appraisals { get; set; } = new List<Appraisal>();

    [InverseProperty("Employee")]
    public virtual ICollection<AssetAllocation> AssetAllocations { get; set; } = new List<AssetAllocation>();

    [InverseProperty("NewEmployee")]
    public virtual ICollection<AssetHistory> AssetHistoryNewEmployees { get; set; } = new List<AssetHistory>();

    [InverseProperty("PreviousEmployee")]
    public virtual ICollection<AssetHistory> AssetHistoryPreviousEmployees { get; set; } = new List<AssetHistory>();

    [InverseProperty("ReportedByEmployee")]
    public virtual ICollection<AssetMaintenanceRequest> AssetMaintenanceRequests { get; set; } = new List<AssetMaintenanceRequest>();

    [InverseProperty("Employee")]
    public virtual ICollection<AssetRequest> AssetRequestEmployees { get; set; } = new List<AssetRequest>();

    [InverseProperty("ReportingManager")]
    public virtual ICollection<AssetRequest> AssetRequestReportingManagers { get; set; } = new List<AssetRequest>();

    [InverseProperty("FromEmployee")]
    public virtual ICollection<AssetTransfer> AssetTransferFromEmployees { get; set; } = new List<AssetTransfer>();

    [InverseProperty("ToEmployee")]
    public virtual ICollection<AssetTransfer> AssetTransferToEmployees { get; set; } = new List<AssetTransfer>();

    [InverseProperty("Employee")]
    public virtual ICollection<AttendanceRawPunch> AttendanceRawPunches { get; set; } = new List<AttendanceRawPunch>();

    [InverseProperty("Employee")]
    public virtual ICollection<AttendanceRegularization> AttendanceRegularizations { get; set; } = new List<AttendanceRegularization>();

    [InverseProperty("Employee")]
    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    [InverseProperty("Employee")]
    public virtual ICollection<BiometricUserMap> BiometricUserMaps { get; set; } = new List<BiometricUserMap>();

    [InverseProperty("Employee")]
    public virtual ICollection<Bonu> Bonus { get; set; } = new List<Bonu>();

    [ForeignKey("BranchId")]
    [InverseProperty("Employees")]
    public virtual Branch? Branch { get; set; }

    [InverseProperty("ConvertedEmployee")]
    public virtual ICollection<CandidateOnboardingInvitation> CandidateOnboardingInvitations { get; set; } = new List<CandidateOnboardingInvitation>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Employees")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("ReceiverEmployee")]
    public virtual ICollection<ContinuousFeedback> ContinuousFeedbackReceiverEmployees { get; set; } = new List<ContinuousFeedback>();

    [InverseProperty("SenderEmployee")]
    public virtual ICollection<ContinuousFeedback> ContinuousFeedbackSenderEmployees { get; set; } = new List<ContinuousFeedback>();

    [ForeignKey("DepartmentId")]
    [InverseProperty("Employees")]
    public virtual Department? Department { get; set; }

    [InverseProperty("HeadEmployee")]
    public virtual ICollection<Department> Departments { get; set; } = new List<Department>();

    [ForeignKey("DesignationId")]
    [InverseProperty("Employees")]
    public virtual Designation? Designation { get; set; }

    [InverseProperty("Employee")]
    public virtual ICollection<EmergencyContact> EmergencyContacts { get; set; } = new List<EmergencyContact>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeAddress> EmployeeAddresses { get; set; } = new List<EmployeeAddress>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeBackgroundVerification> EmployeeBackgroundVerifications { get; set; } = new List<EmployeeBackgroundVerification>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeBankAccount> EmployeeBankAccounts { get; set; } = new List<EmployeeBankAccount>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeCertification> EmployeeCertifications { get; set; } = new List<EmployeeCertification>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeDependent> EmployeeDependents { get; set; } = new List<EmployeeDependent>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeDocument> EmployeeDocuments { get; set; } = new List<EmployeeDocument>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeEducation> EmployeeEducations { get; set; } = new List<EmployeeEducation>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeExperience> EmployeeExperiences { get; set; } = new List<EmployeeExperience>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeHistory> EmployeeHistories { get; set; } = new List<EmployeeHistory>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeIdCard> EmployeeIdCards { get; set; } = new List<EmployeeIdCard>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeIdentity> EmployeeIdentities { get; set; } = new List<EmployeeIdentity>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeLanguage> EmployeeLanguages { get; set; } = new List<EmployeeLanguage>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeePayrollProfile> EmployeePayrollProfiles { get; set; } = new List<EmployeePayrollProfile>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeProfileReference> EmployeeProfileReferences { get; set; } = new List<EmployeeProfileReference>();

    [InverseProperty("ReferrerEmployee")]
    public virtual ICollection<EmployeeReferral> EmployeeReferrals { get; set; } = new List<EmployeeReferral>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeSalary> EmployeeSalaries { get; set; } = new List<EmployeeSalary>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeSkill> EmployeeSkills { get; set; } = new List<EmployeeSkill>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeSuggestion> EmployeeSuggestions { get; set; } = new List<EmployeeSuggestion>();

    [InverseProperty("Employee")]
    public virtual ICollection<EmployeeWorkCalendar> EmployeeWorkCalendars { get; set; } = new List<EmployeeWorkCalendar>();

    [InverseProperty("InterviewerEmployee")]
    public virtual ICollection<ExitInterview> ExitInterviewInterviewerEmployees { get; set; } = new List<ExitInterview>();

    [InverseProperty("PreviousInterviewerEmployee")]
    public virtual ICollection<ExitInterview> ExitInterviewPreviousInterviewerEmployees { get; set; } = new List<ExitInterview>();

    [InverseProperty("Employee")]
    public virtual ICollection<ExpenseClaim> ExpenseClaims { get; set; } = new List<ExpenseClaim>();

    [InverseProperty("Employee")]
    public virtual ICollection<Goal> Goals { get; set; } = new List<Goal>();

    [InverseProperty("AuthorEmployee")]
    public virtual ICollection<HelpDeskTicketComment> HelpDeskTicketComments { get; set; } = new List<HelpDeskTicketComment>();

    [InverseProperty("Employee")]
    public virtual ICollection<HelpDeskTicket> HelpDeskTickets { get; set; } = new List<HelpDeskTicket>();

    [InverseProperty("Employee")]
    public virtual ICollection<InductionChecklist> InductionChecklists { get; set; } = new List<InductionChecklist>();

    [InverseProperty("ReportingManager")]
    public virtual ICollection<Employee> InverseReportingManager { get; set; } = new List<Employee>();

    [InverseProperty("SecondaryManager")]
    public virtual ICollection<Employee> InverseSecondaryManager { get; set; } = new List<Employee>();

    [InverseProperty("Employee")]
    public virtual ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();

    [InverseProperty("Employee")]
    public virtual ICollection<LeaveEncashment> LeaveEncashments { get; set; } = new List<LeaveEncashment>();

    [InverseProperty("HandoverToEmployee")]
    public virtual ICollection<LeaveHandover> LeaveHandovers { get; set; } = new List<LeaveHandover>();

    [InverseProperty("Employee")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("Employee")]
    public virtual ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();

    [InverseProperty("Employee")]
    public virtual ICollection<Loan> Loans { get; set; } = new List<Loan>();

    [InverseProperty("Employee")]
    public virtual ICollection<Offboarding> Offboardings { get; set; } = new List<Offboarding>();

    [InverseProperty("ManagerEmployee")]
    public virtual ICollection<OnboardingPerformanceReview> OnboardingPerformanceReviews { get; set; } = new List<OnboardingPerformanceReview>();

    [InverseProperty("Employee")]
    public virtual ICollection<Onboarding> Onboardings { get; set; } = new List<Onboarding>();

    [InverseProperty("Employee")]
    public virtual ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();

    [InverseProperty("Employee")]
    public virtual ICollection<PayrollAdjustment> PayrollAdjustments { get; set; } = new List<PayrollAdjustment>();

    [InverseProperty("Employee")]
    public virtual ICollection<PayrollAuditLog> PayrollAuditLogs { get; set; } = new List<PayrollAuditLog>();

    [InverseProperty("Employee")]
    public virtual ICollection<PayrollLine> PayrollLines { get; set; } = new List<PayrollLine>();

    [InverseProperty("Employee")]
    public virtual ICollection<Promotion> Promotions { get; set; } = new List<Promotion>();

    [ForeignKey("ReportingManagerId")]
    [InverseProperty("InverseReportingManager")]
    public virtual Employee? ReportingManager { get; set; }

    [InverseProperty("Employee")]
    public virtual ICollection<Roster> Rosters { get; set; } = new List<Roster>();

    [ForeignKey("SecondaryManagerId")]
    [InverseProperty("InverseSecondaryManager")]
    public virtual Employee? SecondaryManager { get; set; }

    [ForeignKey("ShiftId")]
    [InverseProperty("Employees")]
    public virtual Shift? Shift { get; set; }

    [InverseProperty("Employee")]
    public virtual ICollection<SurveyResponse> SurveyResponses { get; set; } = new List<SurveyResponse>();

    [InverseProperty("Employee")]
    public virtual ICollection<TaxDeclaration> TaxDeclarations { get; set; } = new List<TaxDeclaration>();

    [InverseProperty("Employee")]
    public virtual ICollection<TrainingEnrollment> TrainingEnrollments { get; set; } = new List<TrainingEnrollment>();

    [InverseProperty("TrainerEmployee")]
    public virtual ICollection<TrainingProgram> TrainingPrograms { get; set; } = new List<TrainingProgram>();

    [InverseProperty("Employee")]
    public virtual ICollection<Transfer> Transfers { get; set; } = new List<Transfer>();

    [InverseProperty("Employee")]
    public virtual ICollection<TravelRequest> TravelRequests { get; set; } = new List<TravelRequest>();

    [InverseProperty("Employee")]
    public virtual ICollection<User> Users { get; set; } = new List<User>();

    [InverseProperty("Employee")]
    public virtual ICollection<VendorBiometricPunch> VendorBiometricPunches { get; set; } = new List<VendorBiometricPunch>();

    [InverseProperty("Employee")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();

    [InverseProperty("CurrentOwnerEmployee")]
    public virtual ICollection<WorkHandoverItem> WorkHandoverItemCurrentOwnerEmployees { get; set; } = new List<WorkHandoverItem>();

    [InverseProperty("ReceivingEmployee")]
    public virtual ICollection<WorkHandoverItem> WorkHandoverItemReceivingEmployees { get; set; } = new List<WorkHandoverItem>();

    [InverseProperty("RecipientEmployee")]
    public virtual ICollection<WorkHandover> WorkHandovers { get; set; } = new List<WorkHandover>();
}
