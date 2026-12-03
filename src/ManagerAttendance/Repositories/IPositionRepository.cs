using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IPositionRepository : IGenericRepository<Position>
{
    Task<Position?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> HasActiveEmployeesAsync(int positionId, CancellationToken cancellationToken = default);
}
