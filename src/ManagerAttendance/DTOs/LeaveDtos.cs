using ManagerAttendance.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ManagerAttendance.DTOs;

public class LeaveTypeDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DefaultDaysPerYear { get; set; }
    public bool IsPaid { get; set; }
    public bool RequiresBalance { get; set; }
    public bool IsActive { get; set; }
}

public class CreateLeaveTypeDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DefaultDaysPerYear { get; set; } = 12;
    public bool IsPaid { get; set; } = true;
    public bool RequiresBalance { get; set; } = true;
}

public class LeaveBalanceDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public int LeaveTypeId { get; set; }
    public string LeaveTypeCode { get; set; } = string.Empty;
    public string LeaveTypeName { get; set; } = string.Empty;
    public int Year { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal CarriedOverDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal RemainingDays { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpsertLeaveBalanceDto
{
    public int EmployeeId { get; set; }
    public int LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal EntitledDays { get; set; }
}

public class LeaveRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;
    public int LeaveTypeId { get; set; }
    public string LeaveTypeCode { get; set; } = string.Empty;
    public string LeaveTypeName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Session { get; set; } = "FullDay";
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? ManagerApproverId { get; set; }
    public string? ManagerApproverName { get; set; }
    public DateTime? ManagerApprovedAt { get; set; }
    public int? DirectorApproverId { get; set; }
    public string? DirectorApproverName { get; set; }
    public DateTime? DirectorApprovedAt { get; set; }
    public string? ApproverNotes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateLeaveRequestDto
{
    public int LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public LeaveSession Session { get; set; } = LeaveSession.FullDay;
    public string Reason { get; set; } = string.Empty;
}

public class LeaveRolloverRequestDto
{
    public int? TargetYear { get; set; }
    public decimal MaxCarryOverDays { get; set; } = 5m;
}

public class LeaveRolloverResultDto
{
    public int SourceYear { get; set; }
    public int TargetYear { get; set; }
    public int EmployeesProcessed { get; set; }
    public int BalancesCreated { get; set; }
    public int BalancesUpdated { get; set; }
    public decimal TotalCarriedOverDays { get; set; }
}

public class ReviewRequestDto
{
    public string? Notes { get; set; }
}

public class LeaveRequestQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int? EmployeeId { get; set; }
    public RequestStatus? Status { get; set; }
    public int? LeaveTypeId { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    [BindNever]
    public int? ScopedManagerId { get; set; }
    [BindNever]
    public int? ScopedDepartmentId { get; set; }
}
