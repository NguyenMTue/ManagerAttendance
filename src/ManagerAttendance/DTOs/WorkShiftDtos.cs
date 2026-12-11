namespace ManagerAttendance.DTOs;

public class WorkShiftDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public TimeOnly? BreakStart { get; set; }
    public TimeOnly? BreakEnd { get; set; }
    public int GracePeriodMinutes { get; set; }
    public bool IsOvernight { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateWorkShiftDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public TimeOnly? BreakStart { get; set; }
    public TimeOnly? BreakEnd { get; set; }
    public int GracePeriodMinutes { get; set; } = 15;
    public bool IsOvernight { get; set; }
    public bool IsDefault { get; set; }
}

public class UpdateWorkShiftDto
{
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public TimeOnly? BreakStart { get; set; }
    public TimeOnly? BreakEnd { get; set; }
    public int GracePeriodMinutes { get; set; } = 15;
    public bool IsOvernight { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class EmployeeScheduleDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public int WorkShiftId { get; set; }
    public string WorkShiftName { get; set; } = string.Empty;
    public TimeOnly ShiftStartTime { get; set; }
    public TimeOnly ShiftEndTime { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public bool IsWorkingDay { get; set; }
    public string? Notes { get; set; }
}

public class CreateEmployeeScheduleDto
{
    public int EmployeeId { get; set; }
    public int WorkShiftId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public bool IsWorkingDay { get; set; } = true;
    public string? Notes { get; set; }
}
