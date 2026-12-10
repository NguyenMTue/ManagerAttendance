using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class OfficeLocationRepository : GenericRepository<OfficeLocation>, IOfficeLocationRepository
{
    public OfficeLocationRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<OfficeLocation?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim().ToLower();
        return await _dbSet.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Name.ToLower() == normalized, cancellationToken);
    }

    public async Task<IReadOnlyList<OfficeLocation>> GetActiveLocationsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .ToListAsync(cancellationToken);
    }
}
