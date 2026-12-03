using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class WorkShiftRepository : GenericRepository<WorkShift>, IWorkShiftRepository
{
    public WorkShiftRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<WorkShift?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var lower = code.Trim().ToLower();
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(w => w.Code.ToLower() == lower, cancellationToken);
    }

    public async Task<WorkShift?> GetDefaultShiftAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Where(w => w.IsActive && w.IsDefault)
            .OrderBy(w => w.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task ClearDefaultShiftFlagsAsync(int? exceptShiftId = null, CancellationToken cancellationToken = default)
    {
        var defaults = await _dbSet
            .Where(w => w.IsDefault && (!exceptShiftId.HasValue || w.Id != exceptShiftId.Value))
            .ToListAsync(cancellationToken);

        foreach (var shift in defaults)
        {
            shift.IsDefault = false;
            shift.UpdatedAt = DateTime.UtcNow;
        }
    }

    public async Task<bool> HasSchedulesAsync(int workShiftId, CancellationToken cancellationToken = default)
    {
        return await _context.EmployeeSchedules.AsNoTracking()
            .AnyAsync(s => s.WorkShiftId == workShiftId, cancellationToken);
    }
}
