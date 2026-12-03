using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class HolidayRepository : GenericRepository<Holiday>, IHolidayRepository
{
    public HolidayRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<Holiday>> GetByYearAsync(int year, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Where(h => h.Date.Year == year || h.IsRecurringAnnually)
            .OrderBy(h => h.Date.Month)
            .ThenBy(h => h.Date.Day)
            .ToListAsync(cancellationToken);
    }

    public async Task<Holiday?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(h => h.Date == date, cancellationToken);
    }

    public async Task<bool> IsHolidayAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .AnyAsync(h => h.Date == date || (h.IsRecurringAnnually && h.Date.Month == date.Month && h.Date.Day == date.Day), cancellationToken);
    }

    public async Task<HashSet<DateOnly>> GetHolidayDatesInRangeAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken = default)
    {
        var holidays = await _dbSet.AsNoTracking()
            .Where(h => (h.Date >= startDate && h.Date <= endDate) || h.IsRecurringAnnually)
            .ToListAsync(cancellationToken);

        var result = new HashSet<DateOnly>();
        for (var d = startDate; d <= endDate; d = d.AddDays(1))
        {
            if (holidays.Any(h => h.Date == d || (h.IsRecurringAnnually && h.Date.Month == d.Month && h.Date.Day == d.Day)))
            {
                result.Add(d);
            }
        }

        return result;
    }
}
