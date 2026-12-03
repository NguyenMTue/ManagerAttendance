using ManagerAttendance.Enums;

namespace ManagerAttendance.Models;

public abstract class Employee
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? AvatarUrl { get; set; }
    public DateOnly? HireDate { get; set; }
    public GenderType Gender { get; set; }
    public DepartmentType Department { get; set; }
    public BandType Band { get; set; }
    public int? DepartmentId { get; set; }
    public Department? DepartmentEntity { get; set; }
    public int? PositionId { get; set; }
    public Position? Position { get; set; }
    public int? DirectManagerId { get; set; }
    public Employee? DirectManager { get; set; }
    public EmploymentStatus EmploymentStatus { get; set; } = EmploymentStatus.Active;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Employee> Subordinates { get; set; } = new List<Employee>();
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    public ICollection<EmployeeSchedule> EmployeeSchedules { get; set; } = new List<EmployeeSchedule>();
    public ICollection<LeaveBalance> LeaveBalances { get; set; } = new List<LeaveBalance>();
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
    public ICollection<OvertimeRequest> OvertimeRequests { get; set; } = new List<OvertimeRequest>();
}
