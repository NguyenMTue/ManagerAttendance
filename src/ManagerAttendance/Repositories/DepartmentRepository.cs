using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class DepartmentRepository : GenericRepository<Department>, IDepartmentRepository
{
    public DepartmentRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<Department?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var lower = code.Trim().ToLower();
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(d => d.Code.ToLower() == lower, cancellationToken);
    }

    public async Task<IReadOnlyList<Department>> GetAllWithManagerAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.AsNoTracking().Include(d => d.Manager).AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(d => d.IsActive);
        }

        return await query.OrderBy(d => d.Name).ToListAsync(cancellationToken);
    }

    public async Task<Department?> GetByIdWithManagerAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Include(d => d.Manager)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<bool> HasActiveEmployeesAsync(int departmentId, CancellationToken cancellationToken = default)
    {
        return await _context.Employees.AsNoTracking()
            .AnyAsync(e => e.DepartmentId == departmentId && e.IsActive, cancellationToken);
    }
}
