using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ManagerAttendance.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;
    private IDbContextTransaction? _currentTransaction;

    public IEmployeeRepository Employees { get; }
    public IAttendanceRepository AttendanceRecords { get; }
    public IRefreshTokenRepository RefreshTokens { get; }
    public IDepartmentRepository Departments { get; }
    public IPositionRepository Positions { get; }
    public IWorkShiftRepository WorkShifts { get; }
    public IEmployeeScheduleRepository EmployeeSchedules { get; }
    public ILeaveRepository Leave { get; }
    public IOvertimeRepository Overtime { get; }
    public IHolidayRepository Holidays { get; }
    public INotificationRepository Notifications { get; }
    public IAuditLogRepository AuditLogs { get; }
    public IOfficeLocationRepository OfficeLocations { get; }
    public IAttendanceCorrectionRepository AttendanceCorrections { get; }

    public UnitOfWork(
        ApplicationDbContext context,
        IEmployeeRepository employees,
        IAttendanceRepository attendanceRecords,
        IRefreshTokenRepository refreshTokens,
        IDepartmentRepository departments,
        IPositionRepository positions,
        IWorkShiftRepository workShifts,
        IEmployeeScheduleRepository employeeSchedules,
        ILeaveRepository leave,
        IOvertimeRepository overtime,
        IHolidayRepository holidays,
        INotificationRepository notifications,
        IAuditLogRepository auditLogs,
        IOfficeLocationRepository officeLocations,
        IAttendanceCorrectionRepository attendanceCorrections)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Employees = employees ?? throw new ArgumentNullException(nameof(employees));
        AttendanceRecords = attendanceRecords ?? throw new ArgumentNullException(nameof(attendanceRecords));
        RefreshTokens = refreshTokens ?? throw new ArgumentNullException(nameof(refreshTokens));
        Departments = departments ?? throw new ArgumentNullException(nameof(departments));
        Positions = positions ?? throw new ArgumentNullException(nameof(positions));
        WorkShifts = workShifts ?? throw new ArgumentNullException(nameof(workShifts));
        EmployeeSchedules = employeeSchedules ?? throw new ArgumentNullException(nameof(employeeSchedules));
        Leave = leave ?? throw new ArgumentNullException(nameof(leave));
        Overtime = overtime ?? throw new ArgumentNullException(nameof(overtime));
        Holidays = holidays ?? throw new ArgumentNullException(nameof(holidays));
        Notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        AuditLogs = auditLogs ?? throw new ArgumentNullException(nameof(auditLogs));
        OfficeLocations = officeLocations ?? throw new ArgumentNullException(nameof(officeLocations));
        AttendanceCorrections = attendanceCorrections ?? throw new ArgumentNullException(nameof(attendanceCorrections));
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_currentTransaction != null || !_context.Database.IsRelational()) return;
        _currentTransaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            if (_currentTransaction != null)
            {
                await _currentTransaction.CommitAsync(cancellationToken);
            }
        }
        catch
        {
            await RollbackTransactionAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (_currentTransaction != null)
            {
                _currentTransaction.Dispose();
                _currentTransaction = null;
            }
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_currentTransaction != null)
            {
                await _currentTransaction.RollbackAsync(cancellationToken);
            }
        }
        finally
        {
            if (_currentTransaction != null)
            {
                _currentTransaction.Dispose();
                _currentTransaction = null;
            }
        }
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default)
    {
        await ExecuteInTransactionAsync(async ct =>
        {
            await operation(ct);
            return true;
        }, cancellationToken);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        if (!_context.Database.IsRelational() || _currentTransaction != null)
        {
            return await operation(cancellationToken);
        }

        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            _currentTransaction = transaction;
            try
            {
                var result = await operation(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
            finally
            {
                _currentTransaction = null;
            }
        });
    }

    public void Dispose()
    {
        _currentTransaction?.Dispose();
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
