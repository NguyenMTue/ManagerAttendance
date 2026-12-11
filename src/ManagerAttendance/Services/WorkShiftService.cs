using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class WorkShiftService : IWorkShiftService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ICacheService? _cacheService;

    public WorkShiftService(IUnitOfWork unitOfWork, IMapper mapper, ICacheService? cacheService = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<WorkShiftDto>> GetAllShiftsAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if (_cacheService == null)
        {
            var shifts = await _unitOfWork.WorkShifts.FindAsync(
                w => includeInactive || w.IsActive,
                cancellationToken: cancellationToken);

            return _mapper.Map<List<WorkShiftDto>>(shifts.OrderBy(w => w.StartTime).ThenBy(w => w.Id).ToList());
        }

        return await _cacheService.GetOrCreateAsync(
            CacheKeys.WorkShiftsAll(includeInactive),
            async ct =>
            {
                var shifts = await _unitOfWork.WorkShifts.FindAsync(
                    w => includeInactive || w.IsActive,
                    cancellationToken: ct);

                return _mapper.Map<List<WorkShiftDto>>(shifts.OrderBy(w => w.StartTime).ThenBy(w => w.Id).ToList());
            },
            TimeSpan.FromMinutes(10),
            cancellationToken);
    }

    public async Task<WorkShiftDto?> GetShiftByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var shift = await _unitOfWork.WorkShifts.GetByIdAsync(id, cancellationToken);
        return shift == null ? null : _mapper.Map<WorkShiftDto>(shift);
    }

    public async Task<WorkShiftDto> CreateShiftAsync(CreateWorkShiftDto dto, CancellationToken cancellationToken = default)
    {
        ValidateShiftTimes(dto.StartTime, dto.EndTime, dto.BreakStart, dto.BreakEnd, dto.IsOvernight);

        var normalizedCode = dto.Code.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.WorkShifts.GetByCodeAsync(normalizedCode, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"WorkShift with code '{normalizedCode}' already exists.");
        }

        var createdShift = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (dto.IsDefault)
            {
                await _unitOfWork.WorkShifts.ClearDefaultShiftFlagsAsync(cancellationToken: ct);
            }

            var shift = new WorkShift
            {
                Code = normalizedCode,
                Name = dto.Name.Trim(),
                StartTime = dto.StartTime,
                EndTime = dto.EndTime,
                BreakStart = dto.BreakStart,
                BreakEnd = dto.BreakEnd,
                GracePeriodMinutes = dto.GracePeriodMinutes,
                IsOvernight = dto.IsOvernight,
                IsDefault = dto.IsDefault,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            await _unitOfWork.WorkShifts.AddAsync(shift, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return _mapper.Map<WorkShiftDto>(shift);
        }, cancellationToken);

        await InvalidateWorkShiftsCacheAsync(cancellationToken);
        return createdShift;
    }

    public async Task<bool> UpdateShiftAsync(int id, UpdateWorkShiftDto dto, CancellationToken cancellationToken = default)
    {
        ValidateShiftTimes(dto.StartTime, dto.EndTime, dto.BreakStart, dto.BreakEnd, dto.IsOvernight);

        var shift = await _unitOfWork.WorkShifts.GetByIdAsync(id, cancellationToken);
        if (shift == null) return false;

        var updated = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (dto.IsDefault)
            {
                await _unitOfWork.WorkShifts.ClearDefaultShiftFlagsAsync(id, ct);
            }

            shift.Name = dto.Name.Trim();
            shift.StartTime = dto.StartTime;
            shift.EndTime = dto.EndTime;
            shift.BreakStart = dto.BreakStart;
            shift.BreakEnd = dto.BreakEnd;
            shift.GracePeriodMinutes = dto.GracePeriodMinutes;
            shift.IsOvernight = dto.IsOvernight;
            shift.IsDefault = dto.IsDefault;
            shift.IsActive = dto.IsActive;
            shift.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.WorkShifts.Update(shift);
            await _unitOfWork.SaveChangesAsync(ct);
            return true;
        }, cancellationToken);

        if (updated)
        {
            await InvalidateWorkShiftsCacheAsync(cancellationToken);
        }

        return updated;
    }

    public async Task<bool> DeleteShiftAsync(int id, CancellationToken cancellationToken = default)
    {
        var shift = await _unitOfWork.WorkShifts.GetByIdAsync(id, cancellationToken);
        if (shift == null) return false;

        if (await _unitOfWork.WorkShifts.HasSchedulesAsync(id, cancellationToken))
        {
            throw new ConflictException("Cannot delete a work shift assigned to employee schedules.");
        }

        _unitOfWork.WorkShifts.Remove(shift);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateWorkShiftsCacheAsync(cancellationToken);
        return true;
    }

    private Task InvalidateWorkShiftsCacheAsync(CancellationToken cancellationToken)
    {
        if (_cacheService == null)
        {
            return Task.CompletedTask;
        }

        return _cacheService.RemoveManyAsync(
            [CacheKeys.WorkShiftsAll(false), CacheKeys.WorkShiftsAll(true)],
            cancellationToken);
    }

    public async Task<IReadOnlyList<EmployeeScheduleDto>> GetEmployeeSchedulesAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var schedules = await _unitOfWork.EmployeeSchedules.GetByEmployeeIdAsync(employeeId, cancellationToken);
        return _mapper.Map<List<EmployeeScheduleDto>>(schedules);
    }

    public async Task<EmployeeScheduleDto> AssignScheduleAsync(CreateEmployeeScheduleDto dto, CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(dto.EmployeeId, cancellationToken);
        if (employee == null)
        {
            throw new ArgumentException($"Employee with Id {dto.EmployeeId} does not exist.");
        }

        var shift = await _unitOfWork.WorkShifts.GetByIdAsync(dto.WorkShiftId, cancellationToken);
        if (shift == null || !shift.IsActive)
        {
            throw new ArgumentException($"Active WorkShift with Id {dto.WorkShiftId} does not exist.");
        }

        if (dto.EffectiveTo.HasValue && dto.EffectiveTo.Value < dto.EffectiveFrom)
        {
            throw new ArgumentException("EffectiveTo must be on or after EffectiveFrom.");
        }

        var schedule = new EmployeeSchedule
        {
            EmployeeId = dto.EmployeeId,
            WorkShiftId = dto.WorkShiftId,
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            DayOfWeek = dto.DayOfWeek,
            IsWorkingDay = dto.IsWorkingDay,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.EmployeeSchedules.AddAsync(schedule, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var created = await _unitOfWork.EmployeeSchedules.GetByIdWithDetailsAsync(schedule.Id, cancellationToken);
        return _mapper.Map<EmployeeScheduleDto>(created ?? schedule);
    }

    public async Task<bool> DeleteScheduleAsync(int scheduleId, CancellationToken cancellationToken = default)
    {
        var schedule = await _unitOfWork.EmployeeSchedules.GetByIdAsync(scheduleId, cancellationToken);
        if (schedule == null) return false;

        _unitOfWork.EmployeeSchedules.Remove(schedule);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static void ValidateShiftTimes(TimeOnly startTime, TimeOnly endTime, TimeOnly? breakStart, TimeOnly? breakEnd, bool isOvernight = false)
    {
        if (!isOvernight && endTime <= startTime)
        {
            throw new ArgumentException("Shift EndTime must be after StartTime.");
        }

        if (isOvernight && endTime >= startTime)
        {
            throw new ArgumentException("Overnight shift EndTime must be earlier than StartTime (crosses midnight).");
        }

        if (breakStart.HasValue != breakEnd.HasValue)
        {
            throw new ArgumentException("Both BreakStart and BreakEnd must be specified together.");
        }

        if (breakStart.HasValue && breakEnd.HasValue)
        {
            if (!isOvernight)
            {
                if (breakEnd.Value <= breakStart.Value)
                {
                    throw new ArgumentException("BreakEnd must be after BreakStart.");
                }

                if (breakStart.Value < startTime || breakEnd.Value > endTime)
                {
                    throw new ArgumentException("Break window must fall within the shift StartTime and EndTime.");
                }
            }
            else
            {
                var startMinutes = startTime.Hour * 60 + startTime.Minute;
                var endMinutes = endTime.Hour * 60 + endTime.Minute;
                var shiftDurationMinutes = (1440 - startMinutes) + endMinutes;

                int ToOvernightOffset(TimeOnly t)
                {
                    var min = t.Hour * 60 + t.Minute;
                    return t >= startTime ? min - startMinutes : (1440 - startMinutes) + min;
                }

                var breakStartOffset = ToOvernightOffset(breakStart.Value);
                var breakEndOffset = ToOvernightOffset(breakEnd.Value);

                if (breakEndOffset <= breakStartOffset)
                {
                    throw new ArgumentException("BreakEnd must be after BreakStart within the overnight shift.");
                }

                if (breakStartOffset < 0 || breakEndOffset > shiftDurationMinutes)
                {
                    throw new ArgumentException("Break window must fall within the overnight shift StartTime and EndTime.");
                }
            }
        }
    }
}
