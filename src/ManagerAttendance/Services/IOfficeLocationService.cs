using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IOfficeLocationService
{
    Task<IReadOnlyList<OfficeLocationDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<OfficeLocationDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<OfficeLocationDto> CreateAsync(CreateOfficeLocationDto dto, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(int id, UpdateOfficeLocationDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
