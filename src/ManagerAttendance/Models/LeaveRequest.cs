using ManagerAttendance.Enums;

namespace ManagerAttendance.Models;

public class LeaveRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int LeaveTypeId { get; set; }
    public LeaveType? LeaveType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public LeaveSession Session { get; set; } = LeaveSession.FullDay;
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public int? ManagerApproverId { get; set; }
    public Employee? ManagerApprover { get; set; }
    public DateTime? ManagerApprovedAt { get; set; }
    public int? DirectorApproverId { get; set; }
    public Employee? DirectorApprover { get; set; }
    public DateTime? DirectorApprovedAt { get; set; }
    public string? ApproverNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
