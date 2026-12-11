using ManagerAttendance.DTOs;
using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IAttendanceCorrectionRepository : IGenericRepository<AttendanceCorrectionRequest>
{
    Task<AttendanceCorrectionRequest?> GetByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AttendanceCorrectionRequest> Items, int TotalCount)> GetPagedAsync(AttendanceCorrectionQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<bool> HasPendingForDateAsync(int employeeId, DateOnly targetDate, CancellationToken cancellationToken = default);
}
