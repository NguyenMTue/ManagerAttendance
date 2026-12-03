using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class DepartmentService : IDepartmentService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ICacheService? _cacheService;

    public DepartmentService(IUnitOfWork unitOfWork, IMapper mapper, ICacheService? cacheService = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if (_cacheService == null)
        {
            var departments = await _unitOfWork.Departments.GetAllWithManagerAsync(includeInactive, cancellationToken);
            return _mapper.Map<List<DepartmentDto>>(departments);
        }

        return await _cacheService.GetOrCreateAsync(
            CacheKeys.DepartmentsAll(includeInactive),
            async ct =>
            {
                var departments = await _unitOfWork.Departments.GetAllWithManagerAsync(includeInactive, ct);
                return _mapper.Map<List<DepartmentDto>>(departments);
            },
            TimeSpan.FromMinutes(10),
            cancellationToken);
    }

    public async Task<DepartmentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var department = await _unitOfWork.Departments.GetByIdWithManagerAsync(id, cancellationToken);
        return department == null ? null : _mapper.Map<DepartmentDto>(department);
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentDto dto, CancellationToken cancellationToken = default)
    {
        var normalizedCode = dto.Code.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.Departments.GetByCodeAsync(normalizedCode, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"Department with code '{normalizedCode}' already exists.");
        }

        if (dto.ManagerId.HasValue)
        {
            var manager = await _unitOfWork.Employees.GetByIdAsync(dto.ManagerId.Value, cancellationToken);
            if (manager == null)
            {
                throw new ArgumentException($"Manager employee with Id {dto.ManagerId.Value} does not exist.");
            }
        }

        var department = new Department
        {
            Code = normalizedCode,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            ManagerId = dto.ManagerId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Departments.AddAsync(department, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateDepartmentsCacheAsync(cancellationToken);

        var created = await _unitOfWork.Departments.GetByIdWithManagerAsync(department.Id, cancellationToken);
        return _mapper.Map<DepartmentDto>(created ?? department);
    }

    public async Task<bool> UpdateAsync(int id, UpdateDepartmentDto dto, CancellationToken cancellationToken = default)
    {
        var department = await _unitOfWork.Departments.GetByIdAsync(id, cancellationToken);
        if (department == null) return false;

        if (dto.ManagerId.HasValue)
        {
            var manager = await _unitOfWork.Employees.GetByIdAsync(dto.ManagerId.Value, cancellationToken);
            if (manager == null)
            {
                throw new ArgumentException($"Manager employee with Id {dto.ManagerId.Value} does not exist.");
            }
        }

        department.Name = dto.Name.Trim();
        department.Description = dto.Description?.Trim();
        department.ManagerId = dto.ManagerId;
        department.IsActive = dto.IsActive;
        department.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Departments.Update(department);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateDepartmentsCacheAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var department = await _unitOfWork.Departments.GetByIdAsync(id, cancellationToken);
        if (department == null) return false;

        if (await _unitOfWork.Departments.HasActiveEmployeesAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete a department that still has active employees.");
        }

        _unitOfWork.Departments.Remove(department);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateDepartmentsCacheAsync(cancellationToken);
        return true;
    }

    private Task InvalidateDepartmentsCacheAsync(CancellationToken cancellationToken)
    {
        if (_cacheService == null)
        {
            return Task.CompletedTask;
        }

        return _cacheService.RemoveManyAsync(
            [CacheKeys.DepartmentsAll(false), CacheKeys.DepartmentsAll(true)],
            cancellationToken);
    }
}
