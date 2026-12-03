using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IWorkShiftRepository : IGenericRepository<WorkShift>
{
    Task<WorkShift?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<WorkShift?> GetDefaultShiftAsync(CancellationToken cancellationToken = default);
    Task ClearDefaultShiftFlagsAsync(int? exceptShiftId = null, CancellationToken cancellationToken = default);
    Task<bool> HasSchedulesAsync(int workShiftId, CancellationToken cancellationToken = default);
}
