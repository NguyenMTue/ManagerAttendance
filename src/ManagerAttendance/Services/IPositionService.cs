using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IPositionService
{
    Task<IReadOnlyList<PositionDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<PositionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<PositionDto> CreateAsync(CreatePositionDto dto, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(int id, UpdatePositionDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
