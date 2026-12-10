using ManagerAttendance.Enums;

namespace ManagerAttendance.Models;

public class AttendanceCorrectionRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int? AttendanceRecordId { get; set; }
    public AttendanceRecord? AttendanceRecord { get; set; }
    public DateOnly TargetDate { get; set; }
    public DateTime? RequestedArrivalTime { get; set; }
    public DateTime? RequestedDepartureTime { get; set; }
    public CorrectionType CorrectionType { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public int? ApproverId { get; set; }
    public Employee? Approver { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApproverNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
