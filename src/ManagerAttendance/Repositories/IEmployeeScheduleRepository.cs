using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IEmployeeScheduleRepository : IGenericRepository<EmployeeSchedule>
{
    Task<IReadOnlyList<EmployeeSchedule>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeSchedule?> GetByIdWithDetailsAsync(int id, CancellationToken cancellationToken = default);
    Task<EmployeeSchedule?> GetEffectiveScheduleAsync(int employeeId, DateOnly date, CancellationToken cancellationToken = default);
    Task<Dictionary<int, EmployeeSchedule>> GetEffectiveSchedulesForDateAsync(DateOnly date, CancellationToken cancellationToken = default);
}
