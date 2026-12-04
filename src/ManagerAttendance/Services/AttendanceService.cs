using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class AttendanceService : IAttendanceService
{
    private static readonly WorkShift FallbackShift = new()
    {
        Id = 0,
        Code = "DEFAULT-FALLBACK",
        Name = "Standard Office Shift",
        StartTime = new TimeOnly(8, 30),
        EndTime = new TimeOnly(17, 30),
        BreakStart = new TimeOnly(12, 0),
        BreakEnd = new TimeOnly(13, 0),
        GracePeriodMinutes = 30,
        IsDefault = true,
        IsActive = true
    };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<AttendanceService> _logger;
    private readonly IDistributedLockService? _lockService;
    private readonly INotificationService? _notificationService;
    private readonly ICacheService? _cacheService;

    public AttendanceService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<AttendanceService> logger,
        IDistributedLockService? lockService = null,
        INotificationService? notificationService = null,
        ICacheService? cacheService = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
        _lockService = lockService;
        _notificationService = notificationService;
        _cacheService = cacheService;
    }

    public async Task<IEnumerable<AttendanceRecordDto>> GetAllAttendanceAsync()
    {
        var records = await _unitOfWork.AttendanceRecords.GetAttendanceWithEmployeeDetailsAsync();
        return _mapper.Map<IEnumerable<AttendanceRecordDto>>(records);
    }

    public async Task<PagedResult<AttendanceRecordDto>> GetPagedAttendanceAsync(AttendanceQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.AttendanceRecords.GetPagedAttendanceAsync(queryParams, cancellationToken);

        return new PagedResult<AttendanceRecordDto>
        {
            Items = _mapper.Map<List<AttendanceRecordDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AttendanceRecordDto?> GetAttendanceByIdAsync(int id)
    {
        var record = await _unitOfWork.AttendanceRecords.GetByIdAsync(id);
        if (record == null) return null;
        return _mapper.Map<AttendanceRecordDto>(record);
    }

    public async Task<IEnumerable<AttendanceRecordDto>> GetAttendanceByEmployeeIdAsync(int employeeId)
    {
        var records = await _unitOfWork.AttendanceRecords.GetAttendanceByEmployeeIdAsync(employeeId);
        return _mapper.Map<IEnumerable<AttendanceRecordDto>>(records);
    }

    public async Task<AttendanceRecordDto> CheckInAsync(CheckInDto dto)
    {
        if (!dto.EmployeeId.HasValue || dto.EmployeeId.Value <= 0)
        {
            throw new ArgumentException("Employee ID is required for check-in.");
        }

        var employeeId = dto.EmployeeId.Value;
        var employee = await _unitOfWork.Employees.GetByIdAsync(employeeId);
        if (employee == null)
        {
            throw new ArgumentException($"Employee with Id {employeeId} does not exist.");
        }

        var now = DateTime.UtcNow;
        var vnTime = TimeZoneHelper.GetVietnamTime(now);
        var vnDate = DateOnly.FromDateTime(vnTime);

        await using var checkInLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CheckInLock(employeeId, vnDate), TimeSpan.FromSeconds(15))
            : null;

        if (_lockService != null && checkInLock == null)
        {
            throw new ConflictException("A check-in operation is already in progress for this employee. Please try again.");
        }

        var todayRecord = await _unitOfWork.AttendanceRecords.GetTodayAttendanceByEmployeeIdAsync(employeeId);
        if (todayRecord != null)
        {
            _logger.LogWarning("Employee Id {EmployeeId} has already checked in today.", employeeId);
            var checkInTime = TimeZoneHelper.GetVietnamTime(todayRecord.ArrivalTime).ToString("HH:mm:ss dd/MM/yyyy");
            throw new InvalidOperationException($"Tài khoản của bạn đã thực hiện điểm danh (Check-In) cho ngày hôm nay rồi (Vào lúc {checkInTime}).");
        }

        var shift = await ResolveEffectiveShiftAsync(employeeId, vnDate);
        var (status, lateMinutes) = EvaluateArrival(TimeOnly.FromDateTime(vnTime), shift);

        var record = new AttendanceRecord
        {
            EmployeeId = employeeId,
            WorkShiftId = shift.Id > 0 ? shift.Id : null,
            ArrivalTime = now,
            Status = status,
            LateMinutes = lateMinutes,
            Notes = dto.Notes,
            CreatedAt = now
        };

        await _unitOfWork.AttendanceRecords.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Employee Id {EmployeeId} checked in at {ArrivalTime} with status {Status} (LateMinutes: {LateMinutes}).",
            employeeId, now, status, lateMinutes);

        var savedRecord = await _unitOfWork.AttendanceRecords.GetByIdAsync(record.Id);
        var resultDto = _mapper.Map<AttendanceRecordDto>(savedRecord ?? record);

        await InvalidateDashboardKpiCacheAsync(employeeId, employee.DepartmentId, vnDate);

        if (_notificationService != null)
        {
            try
            {
                string? directManagerUserId = null;
                if (employee.DirectManagerId.HasValue)
                {
                    var manager = await _unitOfWork.Employees.GetByIdAsync(employee.DirectManagerId.Value);
                    directManagerUserId = manager?.UserId;
                }

                await _notificationService.BroadcastEmployeeCheckInAsync(resultDto, directManagerUserId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to dispatch check-in SignalR notification for Employee {EmployeeId}.", employeeId);
            }
        }

        return resultDto;
    }

    public async Task<AttendanceRecordDto?> CheckOutAsync(CheckOutDto dto)
    {
        if (!dto.EmployeeId.HasValue || dto.EmployeeId.Value <= 0)
        {
            throw new ArgumentException("Employee ID is required for check-out.");
        }

        var employeeId = dto.EmployeeId.Value;
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);

        await using var checkOutLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CheckOutLock(employeeId, vnToday), TimeSpan.FromSeconds(15))
            : null;

        if (_lockService != null && checkOutLock == null)
        {
            throw new ConflictException("A check-out operation is already in progress for this employee. Please try again.");
        }

        var todayRecord = await _unitOfWork.AttendanceRecords.GetTodayAttendanceByEmployeeIdAsync(employeeId, trackChanges: true);
        if (todayRecord == null)
        {
            _logger.LogWarning("CheckOut failed: No today's check-in record found for Employee Id {EmployeeId}.", employeeId);
            return null;
        }

        if (todayRecord.Status == AttendanceStatus.Absent)
        {
            throw new InvalidOperationException("Cannot check out an Absent attendance record.");
        }

        var outUtc = DateTime.UtcNow;
        todayRecord.DepartureTime = outUtc;

        var vnArrival = TimeZoneHelper.GetVietnamTime(todayRecord.ArrivalTime);
        var vnDeparture = TimeZoneHelper.GetVietnamTime(outUtc);
        var vnDate = DateOnly.FromDateTime(vnArrival);

        var shift = todayRecord.WorkShift ?? await ResolveEffectiveShiftAsync(employeeId, vnDate);

        if (vnDeparture.Date == vnArrival.Date)
        {
            var departureTimeOnly = TimeOnly.FromDateTime(vnDeparture);
            if (departureTimeOnly < shift.EndTime)
            {
                todayRecord.EarlyLeaveMinutes = Math.Max(0, (int)Math.Ceiling((shift.EndTime - departureTimeOnly).TotalMinutes));
                if (todayRecord.Status == AttendanceStatus.Present)
                {
                    todayRecord.Status = AttendanceStatus.LeftEarly;
                }
            }
            else
            {
                todayRecord.EarlyLeaveMinutes = 0;
            }
        }

        todayRecord.WorkingHours = CalculateNetWorkingHours(vnArrival, vnDeparture, shift);

        if (_unitOfWork.Overtime != null)
        {
            var approvedOt = await _unitOfWork.Overtime.GetApprovedOvertimeForDateAsync(employeeId, vnDate, trackChanges: true);
            if (approvedOt != null)
            {
                var otStartDt = vnDate.ToDateTime(approvedOt.StartTime);
                var otEndDt = vnDate.ToDateTime(approvedOt.EndTime);
                var effectiveStart = vnArrival > otStartDt ? vnArrival : otStartDt;
                var effectiveEnd = vnDeparture < otEndDt ? vnDeparture : otEndDt;

                var actualOtHours = effectiveEnd > effectiveStart
                    ? Math.Round((decimal)(effectiveEnd - effectiveStart).TotalHours, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                todayRecord.OvertimeHours = actualOtHours;
                approvedOt.ActualHours = actualOtHours;
                approvedOt.UpdatedAt = outUtc;
                _unitOfWork.Overtime.Update(approvedOt);
            }
        }

        if (!string.IsNullOrEmpty(dto.Notes))
        {
            todayRecord.Notes = string.IsNullOrEmpty(todayRecord.Notes)
                ? dto.Notes
                : $"{todayRecord.Notes} | CheckOut Note: {dto.Notes}";
        }

        _unitOfWork.AttendanceRecords.Update(todayRecord);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Employee Id {EmployeeId} checked out at {DepartureTime}. WorkingHours: {WorkingHours}, OvertimeHours: {OvertimeHours}.",
            employeeId, todayRecord.DepartureTime, todayRecord.WorkingHours, todayRecord.OvertimeHours);

        var emp = todayRecord.Employee ?? await _unitOfWork.Employees.GetByIdAsync(employeeId);
        await InvalidateDashboardKpiCacheAsync(employeeId, emp?.DepartmentId, vnDate);

        return _mapper.Map<AttendanceRecordDto>(todayRecord);
    }

    public async Task<AbsenceEvaluationResultDto> ProcessDailyAbsencesAsync(DateOnly targetDate, CancellationToken cancellationToken = default)
    {
        var isHoliday = await _unitOfWork.Holidays.IsHolidayAsync(targetDate, cancellationToken);
        if (isHoliday)
        {
            _logger.LogInformation("Absence evaluation skipped on {Date}: designated public holiday.", targetDate);
            return new AbsenceEvaluationResultDto
            {
                Date = targetDate,
                IsHoliday = true
            };
        }

        var activeEmployees = (await _unitOfWork.Employees.FindAsync(
            e => e.IsActive && e.EmploymentStatus != EmploymentStatus.Terminated,
            cancellationToken: cancellationToken)).ToList();

        var alreadyRecordedIds = await _unitOfWork.AttendanceRecords.GetEmployeeIdsWithAttendanceOnDateAsync(targetDate, cancellationToken);
        var approvedLeaveIds = await _unitOfWork.Leave.GetApprovedLeaveEmployeeIdsForDateAsync(targetDate, cancellationToken);
        var defaultShift = await _unitOfWork.WorkShifts.GetDefaultShiftAsync(cancellationToken);
        var schedulesByEmployeeId = _unitOfWork.EmployeeSchedules != null
            ? await _unitOfWork.EmployeeSchedules.GetEffectiveSchedulesForDateAsync(targetDate, cancellationToken)
            : new Dictionary<int, EmployeeSchedule>();

        var (dayStartUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue));

        var absenceRecords = new List<AttendanceRecord>();
        var markedEmployees = new List<(int EmployeeId, int? DepartmentId)>();
        int exemptOnLeaveCount = 0;
        int alreadyRecordedCount = 0;

        foreach (var employee in activeEmployees)
        {
            if (alreadyRecordedIds.Contains(employee.Id))
            {
                alreadyRecordedCount++;
                continue;
            }

            if (approvedLeaveIds.Contains(employee.Id))
            {
                exemptOnLeaveCount++;
                continue;
            }

            schedulesByEmployeeId.TryGetValue(employee.Id, out var schedule);
            if (schedule != null && !schedule.IsWorkingDay)
            {
                continue;
            }

            if (schedule == null && (targetDate.DayOfWeek == DayOfWeek.Saturday || targetDate.DayOfWeek == DayOfWeek.Sunday))
            {
                continue;
            }

            var shiftId = schedule?.WorkShiftId ?? defaultShift?.Id;
            absenceRecords.Add(new AttendanceRecord
            {
                EmployeeId = employee.Id,
                WorkShiftId = shiftId > 0 ? shiftId : null,
                ArrivalTime = dayStartUtc,
                Status = AttendanceStatus.Absent,
                Notes = "Auto-evaluated: Absent without approved leave or holiday exemption.",
                CreatedAt = DateTime.UtcNow
            });
            markedEmployees.Add((employee.Id, employee.DepartmentId));
        }

        if (absenceRecords.Count > 0)
        {
            await _unitOfWork.AttendanceRecords.AddRangeAsync(absenceRecords, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            if (_cacheService != null)
            {
                var keys = new HashSet<string>(StringComparer.Ordinal)
                {
                    CacheKeys.DashboardKpi("org", targetDate)
                };

                foreach (var (empId, deptId) in markedEmployees)
                {
                    keys.Add(CacheKeys.DashboardKpi($"emp:{empId}", targetDate));
                    if (deptId.HasValue)
                    {
                        keys.Add(CacheKeys.DashboardKpi($"dept:{deptId.Value}", targetDate));
                    }
                }

                await _cacheService.RemoveManyAsync(keys, cancellationToken);
            }
        }

        _logger.LogInformation(
            "Daily absence evaluation completed for {Date}: MarkedAbsent={MarkedAbsent}, ExemptOnLeave={ExemptOnLeave}, AlreadyRecorded={AlreadyRecorded}.",
            targetDate, absenceRecords.Count, exemptOnLeaveCount, alreadyRecordedCount);

        return new AbsenceEvaluationResultDto
        {
            Date = targetDate,
            IsHoliday = false,
            MarkedAbsentCount = absenceRecords.Count,
            ExemptOnLeaveCount = exemptOnLeaveCount,
            AlreadyRecordedCount = alreadyRecordedCount
        };
    }

    public async Task<bool> DeleteAttendanceAsync(int id)
    {
        var record = await _unitOfWork.AttendanceRecords.GetByIdAsync(id);
        if (record == null)
        {
            _logger.LogWarning("Delete attendance failed: Record with Id {Id} not found.", id);
            return false;
        }

        var vnDate = DateOnly.FromDateTime(TimeZoneHelper.GetVietnamTime(record.ArrivalTime));
        int? departmentId = record.Employee?.DepartmentId;
        if (!departmentId.HasValue && _cacheService != null && _unitOfWork.Employees != null)
        {
            var emp = await _unitOfWork.Employees.GetByIdAsync(record.EmployeeId);
            departmentId = emp?.DepartmentId;
        }

        _unitOfWork.AttendanceRecords.Remove(record);
        await _unitOfWork.SaveChangesAsync();
        await InvalidateDashboardKpiCacheAsync(record.EmployeeId, departmentId, vnDate);
        _logger.LogInformation("Deleted attendance record with Id: {Id}", id);
        return true;
    }

    public static (AttendanceStatus Status, int LateMinutes) EvaluateArrival(TimeOnly arrivalTime, WorkShift shift)
    {
        var allowedTime = shift.StartTime.AddMinutes(shift.GracePeriodMinutes);
        if (arrivalTime > allowedTime)
        {
            var lateMinutes = Math.Max(1, (int)Math.Floor((arrivalTime - shift.StartTime).TotalMinutes));
            return (AttendanceStatus.Late, lateMinutes);
        }

        return (AttendanceStatus.Present, 0);
    }

    public static decimal CalculateNetWorkingHours(DateTime vnArrival, DateTime vnDeparture, WorkShift shift)
    {
        if (vnDeparture <= vnArrival)
        {
            return 0m;
        }

        var totalHours = (vnDeparture - vnArrival).TotalHours;
        if (shift.BreakStart.HasValue && shift.BreakEnd.HasValue)
        {
            var breakStartDt = vnArrival.Date.Add(shift.BreakStart.Value.ToTimeSpan());
            var breakEndDt = vnArrival.Date.Add(shift.BreakEnd.Value.ToTimeSpan());

            var overlapStart = vnArrival > breakStartDt ? vnArrival : breakStartDt;
            var overlapEnd = vnDeparture < breakEndDt ? vnDeparture : breakEndDt;

            if (overlapEnd > overlapStart)
            {
                totalHours -= (overlapEnd - overlapStart).TotalHours;
            }
        }

        return Math.Round(Math.Max(0m, (decimal)totalHours), 2, MidpointRounding.AwayFromZero);
    }

    private async Task<WorkShift> ResolveEffectiveShiftAsync(int employeeId, DateOnly vnDate, CancellationToken cancellationToken = default)
    {
        if (_unitOfWork.EmployeeSchedules != null)
        {
            var schedule = await _unitOfWork.EmployeeSchedules.GetEffectiveScheduleAsync(employeeId, vnDate, cancellationToken);
            if (schedule?.WorkShift != null)
            {
                return schedule.WorkShift;
            }
        }

        if (_unitOfWork.WorkShifts != null)
        {
            var defaultShift = await _unitOfWork.WorkShifts.GetDefaultShiftAsync(cancellationToken);
            if (defaultShift != null)
            {
                return defaultShift;
            }
        }

        return FallbackShift;
    }

    private async Task InvalidateDashboardKpiCacheAsync(int employeeId, int? departmentId, DateOnly date)
    {
        if (_cacheService == null)
        {
            return;
        }

        var keys = new List<string>
        {
            CacheKeys.DashboardKpi("org", date),
            CacheKeys.DashboardKpi($"emp:{employeeId}", date)
        };

        if (departmentId.HasValue)
        {
            keys.Add(CacheKeys.DashboardKpi($"dept:{departmentId.Value}", date));
        }

        await _cacheService.RemoveManyAsync(keys);
    }
}
