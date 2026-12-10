namespace ManagerAttendance.DTOs;

public class DashboardKpiDto
{
    public DateOnly Date { get; set; }
    public string Scope { get; set; } = "Organization"; // Personal | Department | Organization
    public int TotalActiveEmployees { get; set; }
    public int PresentToday { get; set; }
    public int LateToday { get; set; }
    public int LeftEarlyToday { get; set; }
    public int AbsentToday { get; set; }
    public int OnLeaveToday { get; set; }
    public int NotCheckedInToday { get; set; }
    public int PendingLeaveRequests { get; set; }
    public int PendingOvertimeRequests { get; set; }
    public decimal AttendanceRatePercent { get; set; }
    public decimal AverageWorkingHoursToday { get; set; }

    // Personal-mode details (populated when Scope == "Personal" or caller has Employee profile)
    public string? MyTodayStatus { get; set; }
    public DateTime? MyCheckInTime { get; set; }
    public DateTime? MyCheckOutTime { get; set; }
    public int MyPresentDaysThisMonth { get; set; }
    public int MyLateDaysThisMonth { get; set; }
    public decimal MyTotalWorkingHoursThisMonth { get; set; }
    public decimal MyRemainingLeaveDays { get; set; }
}

public class MonthlyTimesheetRowDto
{
    public int EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? PositionName { get; set; }
    public int PresentDays { get; set; }
    public int LateDays { get; set; }
    public int LeftEarlyDays { get; set; }
    public int AbsentDays { get; set; }
    public decimal LeaveDays { get; set; }
    public int TotalLateMinutes { get; set; }
    public int TotalEarlyLeaveMinutes { get; set; }
    public decimal TotalWorkingHours { get; set; }
    public decimal TotalOvertimeHours { get; set; }
}

public class MonthlyTimesheetReportDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int? DepartmentId { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public IReadOnlyList<MonthlyTimesheetRowDto> Rows { get; set; } = Array.Empty<MonthlyTimesheetRowDto>();
}

public class ReportExportResult
{
    public MemoryStream Content { get; set; } = new();
    public string ContentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
}

public class DailyEndOfDaySummaryDto
{
    public DateOnly Date { get; set; }
    public AbsenceEvaluationResultDto AbsenceResult { get; set; } = new();
    public int ForgotCheckOutAlertCount { get; set; }
}
