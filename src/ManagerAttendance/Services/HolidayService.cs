using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class HolidayService : IHolidayService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ICacheService? _cacheService;

    public HolidayService(IUnitOfWork unitOfWork, IMapper mapper, ICacheService? cacheService = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<HolidayDto>> GetByYearAsync(int year, CancellationToken cancellationToken = default)
    {
        if (_cacheService == null)
        {
            var holidays = await _unitOfWork.Holidays.GetByYearAsync(year, cancellationToken);
            return _mapper.Map<List<HolidayDto>>(holidays);
        }

        return await _cacheService.GetOrCreateAsync(
            CacheKeys.HolidaysByYear(year),
            async ct =>
            {
                var holidays = await _unitOfWork.Holidays.GetByYearAsync(year, ct);
                return _mapper.Map<List<HolidayDto>>(holidays);
            },
            TimeSpan.FromMinutes(30),
            cancellationToken);
    }

    public async Task<IReadOnlyList<HolidayDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        if (_cacheService == null)
        {
            var holidays = await _unitOfWork.Holidays.GetAllAsync(cancellationToken: cancellationToken);
            return _mapper.Map<List<HolidayDto>>(holidays.OrderBy(h => h.Date).ToList());
        }

        return await _cacheService.GetOrCreateAsync(
            CacheKeys.HolidaysAll,
            async ct =>
            {
                var holidays = await _unitOfWork.Holidays.GetAllAsync(cancellationToken: ct);
                return _mapper.Map<List<HolidayDto>>(holidays.OrderBy(h => h.Date).ToList());
            },
            TimeSpan.FromMinutes(30),
            cancellationToken);
    }

    public async Task<HolidayDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var holiday = await _unitOfWork.Holidays.GetByIdAsync(id, cancellationToken);
        return holiday == null ? null : _mapper.Map<HolidayDto>(holiday);
    }

    public async Task<HolidayDto> CreateAsync(CreateHolidayDto dto, CancellationToken cancellationToken = default)
    {
        var existing = await _unitOfWork.Holidays.GetByDateAsync(dto.Date, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"A holiday already exists on {dto.Date:yyyy-MM-dd}.");
        }

        var holiday = new Holiday
        {
            Name = dto.Name.Trim(),
            Date = dto.Date,
            IsRecurringAnnually = dto.IsRecurringAnnually,
            Description = dto.Description?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Holidays.AddAsync(holiday, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateHolidaysCacheAsync(cancellationToken, holiday.Date.Year);
        return _mapper.Map<HolidayDto>(holiday);
    }

    public async Task<bool> UpdateAsync(int id, UpdateHolidayDto dto, CancellationToken cancellationToken = default)
    {
        var holiday = await _unitOfWork.Holidays.GetByIdAsync(id, cancellationToken);
        if (holiday == null) return false;

        if (holiday.Date != dto.Date)
        {
            var conflict = await _unitOfWork.Holidays.GetByDateAsync(dto.Date, cancellationToken);
            if (conflict != null)
            {
                throw new ConflictException($"Another holiday already exists on {dto.Date:yyyy-MM-dd}.");
            }
        }

        var previousYear = holiday.Date.Year;
        holiday.Name = dto.Name.Trim();
        holiday.Date = dto.Date;
        holiday.IsRecurringAnnually = dto.IsRecurringAnnually;
        holiday.Description = dto.Description?.Trim();

        _unitOfWork.Holidays.Update(holiday);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateHolidaysCacheAsync(cancellationToken, previousYear, holiday.Date.Year);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var holiday = await _unitOfWork.Holidays.GetByIdAsync(id, cancellationToken);
        if (holiday == null) return false;

        var year = holiday.Date.Year;
        _unitOfWork.Holidays.Remove(holiday);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateHolidaysCacheAsync(cancellationToken, year);
        return true;
    }

    private Task InvalidateHolidaysCacheAsync(CancellationToken cancellationToken, params int[] years)
    {
        if (_cacheService == null)
        {
            return Task.CompletedTask;
        }

        var keys = new List<string> { CacheKeys.HolidaysAll };
        keys.AddRange(years.Distinct().Select(CacheKeys.HolidaysByYear));
        return _cacheService.RemoveManyAsync(keys, cancellationToken);
    }
}
