using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IHolidayService
{
    Task<IReadOnlyList<HolidayDto>> GetByYearAsync(int year, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<HolidayDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<HolidayDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<HolidayDto> CreateAsync(CreateHolidayDto dto, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(int id, UpdateHolidayDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
