using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class EmployeeScheduleRepository : GenericRepository<EmployeeSchedule>, IEmployeeScheduleRepository
{
    public EmployeeScheduleRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<EmployeeSchedule>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Include(s => s.Employee)
            .Include(s => s.WorkShift)
            .Where(s => s.EmployeeId == employeeId)
            .OrderByDescending(s => s.EffectiveFrom)
            .ThenBy(s => s.DayOfWeek)
            .ToListAsync(cancellationToken);
    }

    public async Task<EmployeeSchedule?> GetByIdWithDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Include(s => s.Employee)
            .Include(s => s.WorkShift)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<EmployeeSchedule?> GetEffectiveScheduleAsync(int employeeId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var candidates = await _dbSet.AsNoTracking()
            .Include(s => s.WorkShift)
            .Where(s => s.EmployeeId == employeeId
                     && s.EffectiveFrom <= date
                     && (s.EffectiveTo == null || s.EffectiveTo >= date)
                     && (s.DayOfWeek == null || s.DayOfWeek == date.DayOfWeek)
                     && s.WorkShift != null && s.WorkShift.IsActive)
            .ToListAsync(cancellationToken);

        return candidates
            .OrderByDescending(s => s.DayOfWeek.HasValue)
            .ThenByDescending(s => s.EffectiveFrom)
            .ThenByDescending(s => s.Id)
            .FirstOrDefault();
    }

    public async Task<Dictionary<int, EmployeeSchedule>> GetEffectiveSchedulesForDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var candidates = await _dbSet.AsNoTracking()
            .Include(s => s.WorkShift)
            .Where(s => s.EffectiveFrom <= date
                     && (s.EffectiveTo == null || s.EffectiveTo >= date)
                     && (s.DayOfWeek == null || s.DayOfWeek == date.DayOfWeek)
                     && s.WorkShift != null && s.WorkShift.IsActive)
            .ToListAsync(cancellationToken);

        return candidates
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(s => s.DayOfWeek.HasValue)
                      .ThenByDescending(s => s.EffectiveFrom)
                      .ThenByDescending(s => s.Id)
                      .First());
    }
}
