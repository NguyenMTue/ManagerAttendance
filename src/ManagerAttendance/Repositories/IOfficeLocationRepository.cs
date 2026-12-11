using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IOfficeLocationRepository : IGenericRepository<OfficeLocation>
{
    Task<OfficeLocation?> GetByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OfficeLocation>> GetActiveLocationsAsync(CancellationToken cancellationToken = default);
}
