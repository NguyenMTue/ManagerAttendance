using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IHolidayRepository : IGenericRepository<Holiday>
{
    Task<IReadOnlyList<Holiday>> GetByYearAsync(int year, CancellationToken cancellationToken = default);
    Task<Holiday?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<bool> IsHolidayAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<HashSet<DateOnly>> GetHolidayDatesInRangeAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken = default);
}
