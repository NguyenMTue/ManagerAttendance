namespace ManagerAttendance.Models;

public class EmployeeSchedule
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int WorkShiftId { get; set; }
    public WorkShift? WorkShift { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public bool IsWorkingDay { get; set; } = true;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
