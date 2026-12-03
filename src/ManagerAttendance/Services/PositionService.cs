using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class PositionService : IPositionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public PositionService(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<PositionDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var positions = await _unitOfWork.Positions.FindAsync(
            p => includeInactive || p.IsActive,
            cancellationToken: cancellationToken);

        return _mapper.Map<List<PositionDto>>(positions.OrderBy(p => p.Level).ThenBy(p => p.Name).ToList());
    }

    public async Task<PositionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var position = await _unitOfWork.Positions.GetByIdAsync(id, cancellationToken);
        return position == null ? null : _mapper.Map<PositionDto>(position);
    }

    public async Task<PositionDto> CreateAsync(CreatePositionDto dto, CancellationToken cancellationToken = default)
    {
        var normalizedCode = dto.Code.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.Positions.GetByCodeAsync(normalizedCode, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"Position with code '{normalizedCode}' already exists.");
        }

        var position = new Position
        {
            Code = normalizedCode,
            Name = dto.Name.Trim(),
            Level = dto.Level,
            Description = dto.Description?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Positions.AddAsync(position, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return _mapper.Map<PositionDto>(position);
    }

    public async Task<bool> UpdateAsync(int id, UpdatePositionDto dto, CancellationToken cancellationToken = default)
    {
        var position = await _unitOfWork.Positions.GetByIdAsync(id, cancellationToken);
        if (position == null) return false;

        position.Name = dto.Name.Trim();
        position.Level = dto.Level;
        position.Description = dto.Description?.Trim();
        position.IsActive = dto.IsActive;
        position.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Positions.Update(position);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var position = await _unitOfWork.Positions.GetByIdAsync(id, cancellationToken);
        if (position == null) return false;

        if (await _unitOfWork.Positions.HasActiveEmployeesAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete a position that still has active employees.");
        }

        _unitOfWork.Positions.Remove(position);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
