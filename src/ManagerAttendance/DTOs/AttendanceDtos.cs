using ManagerAttendance.Enums;

namespace ManagerAttendance.DTOs;

public class AttendanceRecordDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;
    public int? WorkShiftId { get; set; }
    public string? WorkShiftName { get; set; }
    public DateTime ArrivalTime { get; set; }
    public DateTime? DepartureTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public decimal WorkingHours { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CheckInDto
{
    public int? EmployeeId { get; set; }
    public string? Notes { get; set; }
}

public class CheckOutDto
{
    public int? EmployeeId { get; set; }
    public string? Notes { get; set; }
}

public class CreateAttendanceDto
{
    public int EmployeeId { get; set; }
    public DateTime ArrivalTime { get; set; } = DateTime.UtcNow;
    public DateTime? DepartureTime { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string? Notes { get; set; }
}

public class UpdateAttendanceDto
{
    public DateTime ArrivalTime { get; set; }
    public DateTime? DepartureTime { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Notes { get; set; }
}

public class AttendanceQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public int? EmployeeId { get; set; }
    public AttendanceStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
}

public class AbsenceEvaluationResultDto
{
    public DateOnly Date { get; set; }
    public bool IsHoliday { get; set; }
    public int MarkedAbsentCount { get; set; }
    public int ExemptOnLeaveCount { get; set; }
    public int AlreadyRecordedCount { get; set; }
}
