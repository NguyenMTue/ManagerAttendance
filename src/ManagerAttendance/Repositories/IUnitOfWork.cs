namespace ManagerAttendance.Repositories;

public interface IUnitOfWork : IDisposable
{
    IEmployeeRepository Employees { get; }
    IAttendanceRepository AttendanceRecords { get; }
    IRefreshTokenRepository RefreshTokens { get; }
    IDepartmentRepository Departments { get; }
    IPositionRepository Positions { get; }
    IWorkShiftRepository WorkShifts { get; }
    IEmployeeScheduleRepository EmployeeSchedules { get; }
    ILeaveRepository Leave { get; }
    IOvertimeRepository Overtime { get; }
    IHolidayRepository Holidays { get; }
    INotificationRepository Notifications { get; }
    IAuditLogRepository AuditLogs { get; }
    IOfficeLocationRepository OfficeLocations { get; }
    IAttendanceCorrectionRepository AttendanceCorrections { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitTransactionAsync(CancellationToken cancellationToken = default);
    Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default);
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default);
}
