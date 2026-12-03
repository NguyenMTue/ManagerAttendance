using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IDepartmentRepository : IGenericRepository<Department>
{
    Task<Department?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Department>> GetAllWithManagerAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<Department?> GetByIdWithManagerAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> HasActiveEmployeesAsync(int departmentId, CancellationToken cancellationToken = default);
}
