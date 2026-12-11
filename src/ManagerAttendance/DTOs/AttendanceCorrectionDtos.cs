using ManagerAttendance.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ManagerAttendance.DTOs;

public class AttendanceCorrectionRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;
    public int? AttendanceRecordId { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateTime? RequestedArrivalTime { get; set; }
    public DateTime? RequestedDepartureTime { get; set; }
    public string CorrectionType { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? ApproverId { get; set; }
    public string? ApproverName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApproverNotes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateAttendanceCorrectionDto
{
    public DateOnly TargetDate { get; set; }
    public CorrectionType CorrectionType { get; set; }
    public DateTime? RequestedArrivalTime { get; set; }
    public DateTime? RequestedDepartureTime { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class AttendanceCorrectionQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int? EmployeeId { get; set; }
    public RequestStatus? Status { get; set; }
    public CorrectionType? CorrectionType { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    [BindNever]
    public int? ScopedManagerId { get; set; }
    [BindNever]
    public int? ScopedDepartmentId { get; set; }
}
