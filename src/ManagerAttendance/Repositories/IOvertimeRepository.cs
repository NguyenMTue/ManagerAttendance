using ManagerAttendance.DTOs;
using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IOvertimeRepository : IGenericRepository<OvertimeRequest>
{
    Task<OvertimeRequest?> GetByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OvertimeRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<OvertimeRequest> Items, int TotalCount)> GetPagedAsync(OvertimeQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<bool> HasOverlappingRequestAsync(int employeeId, DateOnly workDate, TimeOnly startTime, TimeOnly endTime, int? excludeId = null, CancellationToken cancellationToken = default);
    Task<OvertimeRequest?> GetApprovedOvertimeForDateAsync(int employeeId, DateOnly workDate, bool trackChanges = false, CancellationToken cancellationToken = default);
}
