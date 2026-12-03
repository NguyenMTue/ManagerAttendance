using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class PositionRepository : GenericRepository<Position>, IPositionRepository
{
    public PositionRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<Position?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var lower = code.Trim().ToLower();
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(p => p.Code.ToLower() == lower, cancellationToken);
    }

    public async Task<bool> HasActiveEmployeesAsync(int positionId, CancellationToken cancellationToken = default)
    {
        return await _context.Employees.AsNoTracking()
            .AnyAsync(e => e.PositionId == positionId && e.IsActive, cancellationToken);
    }
}
