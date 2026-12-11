using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class OfficeLocationService : IOfficeLocationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ICacheService? _cacheService;

    public OfficeLocationService(IUnitOfWork unitOfWork, IMapper mapper, ICacheService? cacheService = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<OfficeLocationDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if (_cacheService == null)
        {
            var list = await _unitOfWork.OfficeLocations.FindAsync(
                l => includeInactive || l.IsActive,
                cancellationToken: cancellationToken);
            return _mapper.Map<List<OfficeLocationDto>>(list.OrderBy(l => l.Name).ToList());
        }

        return await _cacheService.GetOrCreateAsync(
            CacheKeys.OfficeLocationsAll(includeInactive),
            async ct =>
            {
                var list = await _unitOfWork.OfficeLocations.FindAsync(
                    l => includeInactive || l.IsActive,
                    cancellationToken: ct);
                return _mapper.Map<List<OfficeLocationDto>>(list.OrderBy(l => l.Name).ToList());
            },
            TimeSpan.FromMinutes(10),
            cancellationToken);
    }

    public async Task<OfficeLocationDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var location = await _unitOfWork.OfficeLocations.GetByIdAsync(id, cancellationToken);
        return location == null ? null : _mapper.Map<OfficeLocationDto>(location);
    }

    public async Task<OfficeLocationDto> CreateAsync(CreateOfficeLocationDto dto, CancellationToken cancellationToken = default)
    {
        var trimmedName = dto.Name.Trim();
        var existing = await _unitOfWork.OfficeLocations.GetByNameAsync(trimmedName, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"Office location '{trimmedName}' already exists.");
        }

        var entity = new OfficeLocation
        {
            Name = trimmedName,
            Address = dto.Address?.Trim(),
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            AllowedRadiusMeters = dto.AllowedRadiusMeters,
            AllowedIpCidrs = dto.AllowedIpCidrs?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.OfficeLocations.AddAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);

        return _mapper.Map<OfficeLocationDto>(entity);
    }

    public async Task<bool> UpdateAsync(int id, UpdateOfficeLocationDto dto, CancellationToken cancellationToken = default)
    {
        var location = await _unitOfWork.OfficeLocations.GetByIdAsync(id, cancellationToken);
        if (location == null)
        {
            return false;
        }

        var trimmedName = dto.Name.Trim();
        var existingByName = await _unitOfWork.OfficeLocations.GetByNameAsync(trimmedName, cancellationToken);
        if (existingByName != null && existingByName.Id != id)
        {
            throw new ConflictException($"Office location '{trimmedName}' already exists.");
        }

        location.Name = trimmedName;
        location.Address = dto.Address?.Trim();
        location.Latitude = dto.Latitude;
        location.Longitude = dto.Longitude;
        location.AllowedRadiusMeters = dto.AllowedRadiusMeters;
        location.AllowedIpCidrs = dto.AllowedIpCidrs?.Trim();
        location.IsActive = dto.IsActive;
        location.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.OfficeLocations.Update(location);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var location = await _unitOfWork.OfficeLocations.GetByIdAsync(id, cancellationToken);
        if (location == null)
        {
            return false;
        }

        _unitOfWork.OfficeLocations.Remove(location);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(cancellationToken);
        return true;
    }

    private Task InvalidateCacheAsync(CancellationToken cancellationToken)
    {
        if (_cacheService == null)
        {
            return Task.CompletedTask;
        }

        return _cacheService.RemoveManyAsync(
            [CacheKeys.OfficeLocationsAll(false), CacheKeys.OfficeLocationsAll(true)],
            cancellationToken);
    }
}
