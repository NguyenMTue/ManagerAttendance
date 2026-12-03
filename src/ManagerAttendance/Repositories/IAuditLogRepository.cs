using ManagerAttendance.DTOs;
using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IAuditLogRepository
{
    Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetPagedAsync(
        AuditLogQueryParameters queryParams,
        CancellationToken cancellationToken = default);
}
