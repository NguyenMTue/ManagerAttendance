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

    public HolidayService(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<HolidayDto>> GetByYearAsync(int year, CancellationToken cancellationToken = default)
    {
        var holidays = await _unitOfWork.Holidays.GetByYearAsync(year, cancellationToken);
        return _mapper.Map<List<HolidayDto>>(holidays);
    }

    public async Task<IReadOnlyList<HolidayDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var holidays = await _unitOfWork.Holidays.GetAllAsync(cancellationToken: cancellationToken);
        return _mapper.Map<List<HolidayDto>>(holidays.OrderBy(h => h.Date).ToList());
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

        holiday.Name = dto.Name.Trim();
        holiday.Date = dto.Date;
        holiday.IsRecurringAnnually = dto.IsRecurringAnnually;
        holiday.Description = dto.Description?.Trim();

        _unitOfWork.Holidays.Update(holiday);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var holiday = await _unitOfWork.Holidays.GetByIdAsync(id, cancellationToken);
        if (holiday == null) return false;

        _unitOfWork.Holidays.Remove(holiday);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
