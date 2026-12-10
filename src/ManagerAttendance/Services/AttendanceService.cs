using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using Microsoft.Extensions.Options;

namespace ManagerAttendance.Services;

public class AttendanceService : IAttendanceService
{
    public static readonly WorkShift FallbackShift = new()
    {
        Id = 0,
        Code = "DEFAULT-FALLBACK",
        Name = "Standard Office Shift",
        StartTime = new TimeOnly(8, 30),
        EndTime = new TimeOnly(17, 30),
        BreakStart = new TimeOnly(12, 0),
        BreakEnd = new TimeOnly(13, 0),
        GracePeriodMinutes = 30,
        IsOvernight = false,
        IsDefault = true,
        IsActive = true
    };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<AttendanceService> _logger;
    private readonly IDistributedLockService? _lockService;
    private readonly INotificationService? _notificationService;
    private readonly ICacheService? _cacheService;
    private readonly AttendanceSecuritySettings _securitySettings;

    public AttendanceService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<AttendanceService> logger,
        IDistributedLockService? lockService = null,
        INotificationService? notificationService = null,
        ICacheService? cacheService = null,
        IOptions<AttendanceSecuritySettings>? securitySettings = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
        _lockService = lockService;
        _notificationService = notificationService;
        _cacheService = cacheService;
        _securitySettings = securitySettings?.Value ?? new AttendanceSecuritySettings();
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
        var record = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(id)
            ?? await _unitOfWork.AttendanceRecords.GetByIdAsync(id);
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

        var locationStatus = LocationValidationStatus.NotRequired;
        if (_unitOfWork.OfficeLocations != null)
        {
            var activeLocations = await _unitOfWork.OfficeLocations.GetActiveLocationsAsync();
            locationStatus = LocationValidationHelper.EvaluateLocation(
                dto.ClientIp,
                dto.Latitude,
                dto.Longitude,
                activeLocations,
                _securitySettings.EnforcementMode);

            if (string.Equals(_securitySettings.EnforcementMode, AttendanceSecuritySettings.ModeStrictBlock, StringComparison.OrdinalIgnoreCase) &&
                locationStatus is LocationValidationStatus.OutsideGeofence or LocationValidationStatus.UntrustedIp or LocationValidationStatus.NotProvided)
            {
                throw new ForbiddenAccessException("Check-in bị từ chối: Bạn không nằm trong vùng GPS văn phòng hoặc mạng IP cho phép.");
            }
        }

        var shift = await ResolveEffectiveShiftAsync(_unitOfWork, employeeId, vnDate);
        var (status, lateMinutes) = EvaluateArrival(TimeOnly.FromDateTime(vnTime), shift);

        var combinedNotes = dto.Notes?.Trim();
        if (!string.IsNullOrWhiteSpace(dto.DeviceInfo))
        {
            var deviceTag = $"[Device: {dto.DeviceInfo.Trim()}]";
            combinedNotes = string.IsNullOrEmpty(combinedNotes) ? deviceTag : $"{combinedNotes} {deviceTag}";
        }

        var record = new AttendanceRecord
        {
            EmployeeId = employeeId,
            WorkShiftId = shift.Id > 0 ? shift.Id : null,
            ArrivalTime = now,
            Status = status,
            LateMinutes = lateMinutes,
            Notes = combinedNotes,
            CheckInIp = dto.ClientIp,
            CheckInLatitude = dto.Latitude,
            CheckInLongitude = dto.Longitude,
            LocationValidationStatus = locationStatus,
            CreatedAt = now
        };

        await _unitOfWork.AttendanceRecords.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Employee Id {EmployeeId} checked in at {ArrivalTime} with status {Status} (LateMinutes: {LateMinutes}, Location: {LocationStatus}).",
            employeeId, now, status, lateMinutes, locationStatus);

        var savedRecord = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(record.Id)
            ?? await _unitOfWork.AttendanceRecords.GetByIdAsync(record.Id);
        var resultDto = _mapper.Map<AttendanceRecordDto>(savedRecord ?? record);

        await InvalidateDashboardKpiCacheAsync(employeeId, employee.DepartmentId, vnDate, employee.DirectManagerId);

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

                await _notificationService.BroadcastEmployeeCheckInAsync(
                    resultDto,
                    directManagerUserId,
                    departmentId: employee.DepartmentId);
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
        var outUtc = DateTime.UtcNow;
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.GetVietnamTime(outUtc));

        await using var checkOutLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CheckOutLock(employeeId, vnToday), TimeSpan.FromSeconds(15))
            : null;

        if (_lockService != null && checkOutLock == null)
        {
            throw new ConflictException("A check-out operation is already in progress for this employee. Please try again.");
        }

        var todayRecord = await _unitOfWork.AttendanceRecords.GetTodayAttendanceByEmployeeIdAsync(employeeId, trackChanges: true)
            ?? await _unitOfWork.AttendanceRecords.GetOpenOvernightAttendanceForEmployeeAsync(employeeId, outUtc, trackChanges: true);

        if (todayRecord == null)
        {
            _logger.LogWarning("CheckOut failed: No today's or open overnight check-in record found for Employee Id {EmployeeId}.", employeeId);
            return null;
        }

        if (todayRecord.Status == AttendanceStatus.Absent)
        {
            throw new InvalidOperationException("Cannot check out an Absent attendance record.");
        }

        todayRecord.DepartureTime = outUtc;
        todayRecord.CheckOutIp = dto.ClientIp;
        todayRecord.CheckOutLatitude = dto.Latitude;
        todayRecord.CheckOutLongitude = dto.Longitude;
        todayRecord.UpdatedAt = outUtc;

        var vnArrival = TimeZoneHelper.GetVietnamTime(todayRecord.ArrivalTime);
        var vnDate = DateOnly.FromDateTime(vnArrival);
        var shift = todayRecord.WorkShift ?? await ResolveEffectiveShiftAsync(_unitOfWork, employeeId, vnDate);

        await ApplyMetricsAsync(_unitOfWork, todayRecord, shift, explicitStatus: null, cancellationToken: default, recalculateArrival: false);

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
        await InvalidateDashboardKpiCacheAsync(employeeId, emp?.DepartmentId, vnDate, emp?.DirectManagerId);

        return _mapper.Map<AttendanceRecordDto>(todayRecord);
    }

    public async Task<AttendanceRecordDto?> UpdateAttendanceAsync(int id, UpdateAttendanceDto dto, CancellationToken cancellationToken = default)
    {
        var record = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(id, trackChanges: true, cancellationToken);
        if (record == null)
        {
            return null;
        }

        var oldVnDate = DateOnly.FromDateTime(TimeZoneHelper.GetVietnamTime(record.ArrivalTime));
        var newArrivalUtc = TimeZoneHelper.EnsureUtc(dto.ArrivalTime);
        DateTime? newDepartureUtc = dto.DepartureTime.HasValue ? TimeZoneHelper.EnsureUtc(dto.DepartureTime.Value) : null;

        if (newDepartureUtc.HasValue && newDepartureUtc.Value < newArrivalUtc)
        {
            throw new ArgumentException("DepartureTime must be on or after ArrivalTime.");
        }

        WorkShift? explicitShift = null;
        if (dto.WorkShiftId.HasValue)
        {
            explicitShift = await _unitOfWork.WorkShifts.GetByIdAsync(dto.WorkShiftId.Value, cancellationToken)
                ?? throw new ArgumentException($"WorkShift with Id {dto.WorkShiftId.Value} does not exist.");
            record.WorkShiftId = explicitShift.Id;
            record.WorkShift = explicitShift;
        }

        record.ArrivalTime = newArrivalUtc;
        record.DepartureTime = newDepartureUtc;
        record.UpdatedAt = DateTime.UtcNow;

        var newVnDate = DateOnly.FromDateTime(TimeZoneHelper.GetVietnamTime(newArrivalUtc));
        var effectiveShift = explicitShift ?? record.WorkShift ?? await ResolveEffectiveShiftAsync(_unitOfWork, record.EmployeeId, newVnDate, cancellationToken);

        if (dto.RecalculateMetrics)
        {
            await ApplyMetricsAsync(_unitOfWork, record, effectiveShift, dto.Status, cancellationToken);
        }
        else if (dto.Status.HasValue)
        {
            record.Status = dto.Status.Value;
        }

        if (!string.IsNullOrWhiteSpace(dto.Notes))
        {
            record.Notes = dto.Notes.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dto.AuditReason))
        {
            var reasonTag = $"[Adjusted: {dto.AuditReason.Trim()}]";
            record.Notes = string.IsNullOrWhiteSpace(record.Notes) ? reasonTag : $"{record.Notes} {reasonTag}";
        }

        _unitOfWork.AttendanceRecords.Update(record);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var emp = record.Employee ?? await _unitOfWork.Employees.GetByIdAsync(record.EmployeeId, cancellationToken);
        await InvalidateDashboardKpiCacheAsync(record.EmployeeId, emp?.DepartmentId, oldVnDate, emp?.DirectManagerId);
        if (newVnDate != oldVnDate)
        {
            await InvalidateDashboardKpiCacheAsync(record.EmployeeId, emp?.DepartmentId, newVnDate, emp?.DirectManagerId);
        }

        var refreshed = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(record.Id, cancellationToken: cancellationToken);
        return _mapper.Map<AttendanceRecordDto>(refreshed ?? record);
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
        var markedEmployees = new List<(int EmployeeId, int? DepartmentId, int? DirectManagerId)>();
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
            markedEmployees.Add((employee.Id, employee.DepartmentId, employee.DirectManagerId));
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

                var departmentManagerIds = activeEmployees
                    .OfType<Manager>()
                    .Where(m => m.DepartmentId.HasValue)
                    .GroupBy(m => m.DepartmentId!.Value)
                    .ToDictionary(g => g.Key, g => g.Select(m => m.Id).ToList());

                foreach (var (empId, deptId, directMgrId) in markedEmployees)
                {
                    keys.Add(CacheKeys.DashboardKpi($"emp:{empId}", targetDate));
                    if (deptId.HasValue)
                    {
                        keys.Add(CacheKeys.DashboardKpi($"dept:{deptId.Value}", targetDate));
                        if (departmentManagerIds.TryGetValue(deptId.Value, out var mgrIds))
                        {
                            foreach (var mgrId in mgrIds)
                            {
                                keys.Add(CacheKeys.DashboardKpi($"mgr:{mgrId}:dept:{deptId.Value}", targetDate));
                            }
                        }
                    }
                    if (directMgrId.HasValue)
                    {
                        keys.Add(CacheKeys.DashboardKpi($"mgr:{directMgrId.Value}:dept:{deptId ?? 0}", targetDate));
                        keys.Add(CacheKeys.DashboardKpi($"mgr:{directMgrId.Value}:dept:0", targetDate));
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
        int? directManagerId = record.Employee?.DirectManagerId;
        if ((!departmentId.HasValue || !directManagerId.HasValue) && _cacheService != null && _unitOfWork.Employees != null)
        {
            var emp = await _unitOfWork.Employees.GetByIdAsync(record.EmployeeId);
            departmentId ??= emp?.DepartmentId;
            directManagerId ??= emp?.DirectManagerId;
        }

        _unitOfWork.AttendanceRecords.Remove(record);
        await _unitOfWork.SaveChangesAsync();
        await InvalidateDashboardKpiCacheAsync(record.EmployeeId, departmentId, vnDate, directManagerId);
        _logger.LogInformation("Deleted attendance record with Id: {Id}", id);
        return true;
    }

    public static async Task ApplyMetricsAsync(
        IUnitOfWork unitOfWork,
        AttendanceRecord record,
        WorkShift shift,
        AttendanceStatus? explicitStatus = null,
        CancellationToken cancellationToken = default,
        bool recalculateArrival = true)
    {
        if (explicitStatus == AttendanceStatus.Absent)
        {
            record.Status = AttendanceStatus.Absent;
            record.LateMinutes = 0;
            record.EarlyLeaveMinutes = 0;
            record.WorkingHours = 0m;
            record.OvertimeHours = 0m;
            record.DepartureTime = null;
            return;
        }

        var vnArrival = TimeZoneHelper.GetVietnamTime(record.ArrivalTime);
        var vnDate = DateOnly.FromDateTime(vnArrival);
        AttendanceStatus arrivalStatus;
        if (recalculateArrival)
        {
            int lateMinutes;
            (arrivalStatus, lateMinutes) = EvaluateArrival(TimeOnly.FromDateTime(vnArrival), shift);
            record.LateMinutes = lateMinutes;
        }
        else
        {
            arrivalStatus = record.Status == AttendanceStatus.Late ? AttendanceStatus.Late : AttendanceStatus.Present;
        }

        if (record.DepartureTime.HasValue)
        {
            var vnDeparture = TimeZoneHelper.GetVietnamTime(record.DepartureTime.Value);
            var earlyMinutes = EvaluateEarlyLeave(vnArrival, vnDeparture, shift);
            record.EarlyLeaveMinutes = earlyMinutes;
            record.WorkingHours = CalculateNetWorkingHours(vnArrival, vnDeparture, shift);

            if (unitOfWork.Overtime != null)
            {
                var approvedOt = await unitOfWork.Overtime.GetApprovedOvertimeForDateAsync(record.EmployeeId, vnDate, trackChanges: true, cancellationToken);
                if (approvedOt != null)
                {
                    var otStartDt = vnDate.ToDateTime(approvedOt.StartTime);
                    var otEndDt = vnDate.ToDateTime(approvedOt.EndTime);
                    var effectiveStart = vnArrival > otStartDt ? vnArrival : otStartDt;
                    var effectiveEnd = vnDeparture < otEndDt ? vnDeparture : otEndDt;

                    var actualOtHours = effectiveEnd > effectiveStart
                        ? Math.Round((decimal)(effectiveEnd - effectiveStart).TotalHours, 2, MidpointRounding.AwayFromZero)
                        : 0m;

                    record.OvertimeHours = actualOtHours;
                    approvedOt.ActualHours = actualOtHours;
                    approvedOt.UpdatedAt = DateTime.UtcNow;
                    unitOfWork.Overtime.Update(approvedOt);
                }
            }

            if (explicitStatus.HasValue)
            {
                record.Status = explicitStatus.Value;
            }
            else if (recalculateArrival)
            {
                record.Status = arrivalStatus == AttendanceStatus.Late
                    ? AttendanceStatus.Late
                    : earlyMinutes > 0
                        ? AttendanceStatus.LeftEarly
                        : AttendanceStatus.Present;
            }
            else
            {
                record.Status = earlyMinutes > 0 && record.Status == AttendanceStatus.Present
                    ? AttendanceStatus.LeftEarly
                    : record.Status;
            }
        }
        else
        {
            record.EarlyLeaveMinutes = 0;
            record.WorkingHours = 0m;
            record.OvertimeHours = 0m;
            record.Status = explicitStatus ?? (recalculateArrival ? arrivalStatus : record.Status);
        }
    }

    public static (AttendanceStatus Status, int LateMinutes) EvaluateArrival(TimeOnly arrivalTime, WorkShift shift)
    {
        if (!shift.IsOvernight)
        {
            var allowedTime = shift.StartTime.AddMinutes(shift.GracePeriodMinutes);
            if (arrivalTime > allowedTime)
            {
                var lateMinutes = Math.Max(1, (int)Math.Floor((arrivalTime - shift.StartTime).TotalMinutes));
                return (AttendanceStatus.Late, lateMinutes);
            }

            return (AttendanceStatus.Present, 0);
        }

        var startMin = shift.StartTime.Hour * 60 + shift.StartTime.Minute;
        var arrMin = arrivalTime.Hour * 60 + arrivalTime.Minute;
        int offsetMinutes;
        if (arrivalTime <= shift.EndTime)
        {
            offsetMinutes = (1440 - startMin) + arrMin;
        }
        else if (arrivalTime >= shift.StartTime)
        {
            offsetMinutes = arrMin - startMin;
        }
        else
        {
            offsetMinutes = arrMin - startMin; // Early arrival before overnight shift starts
        }

        if (offsetMinutes > shift.GracePeriodMinutes)
        {
            return (AttendanceStatus.Late, Math.Max(1, offsetMinutes));
        }

        return (AttendanceStatus.Present, 0);
    }

    public static int EvaluateEarlyLeave(DateTime vnArrival, DateTime vnDeparture, WorkShift shift)
    {
        if (vnDeparture <= vnArrival)
        {
            return 0;
        }

        if (!shift.IsOvernight)
        {
            if (vnDeparture.Date != vnArrival.Date)
            {
                return 0;
            }

            var departureTimeOnly = TimeOnly.FromDateTime(vnDeparture);
            if (departureTimeOnly < shift.EndTime)
            {
                return Math.Max(0, (int)Math.Ceiling((shift.EndTime - departureTimeOnly).TotalMinutes));
            }

            return 0;
        }

        var arrivalTime = TimeOnly.FromDateTime(vnArrival);
        var shiftEndDt = arrivalTime <= shift.EndTime
            ? vnArrival.Date.Add(shift.EndTime.ToTimeSpan())
            : vnArrival.Date.AddDays(1).Add(shift.EndTime.ToTimeSpan());

        if (vnDeparture < shiftEndDt)
        {
            return Math.Max(0, (int)Math.Ceiling((shiftEndDt - vnDeparture).TotalMinutes));
        }

        return 0;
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
            DateTime breakStartDt;
            DateTime breakEndDt;

            if (!shift.IsOvernight)
            {
                breakStartDt = vnArrival.Date.Add(shift.BreakStart.Value.ToTimeSpan());
                breakEndDt = vnArrival.Date.Add(shift.BreakEnd.Value.ToTimeSpan());
            }
            else
            {
                var arrivalTime = TimeOnly.FromDateTime(vnArrival);
                var shiftAnchorDate = arrivalTime <= shift.EndTime
                    ? vnArrival.Date.AddDays(-1)
                    : vnArrival.Date;

                breakStartDt = shift.BreakStart.Value >= shift.StartTime
                    ? shiftAnchorDate.Add(shift.BreakStart.Value.ToTimeSpan())
                    : shiftAnchorDate.AddDays(1).Add(shift.BreakStart.Value.ToTimeSpan());

                breakEndDt = shift.BreakEnd.Value >= shift.BreakStart.Value
                    ? breakStartDt.Date.Add(shift.BreakEnd.Value.ToTimeSpan())
                    : breakStartDt.Date.AddDays(1).Add(shift.BreakEnd.Value.ToTimeSpan());
            }

            var overlapStart = vnArrival > breakStartDt ? vnArrival : breakStartDt;
            var overlapEnd = vnDeparture < breakEndDt ? vnDeparture : breakEndDt;

            if (overlapEnd > overlapStart)
            {
                totalHours -= (overlapEnd - overlapStart).TotalHours;
            }
        }

        return Math.Round(Math.Max(0m, (decimal)totalHours), 2, MidpointRounding.AwayFromZero);
    }

    public static async Task<WorkShift> ResolveEffectiveShiftAsync(
        IUnitOfWork unitOfWork,
        int employeeId,
        DateOnly vnDate,
        CancellationToken cancellationToken = default)
    {
        if (unitOfWork.EmployeeSchedules != null)
        {
            var schedule = await unitOfWork.EmployeeSchedules.GetEffectiveScheduleAsync(employeeId, vnDate, cancellationToken);
            if (schedule?.WorkShift != null)
            {
                return schedule.WorkShift;
            }
        }

        if (unitOfWork.WorkShifts != null)
        {
            var defaultShift = await unitOfWork.WorkShifts.GetDefaultShiftAsync(cancellationToken);
            if (defaultShift != null)
            {
                return defaultShift;
            }
        }

        return FallbackShift;
    }

    private Task InvalidateDashboardKpiCacheAsync(int employeeId, int? departmentId, DateOnly date, int? directManagerId = null)
    {
        return CacheInvalidationHelper.InvalidateDashboardKpiAsync(
            _cacheService,
            _unitOfWork,
            employeeId,
            departmentId,
            directManagerId,
            date);
    }
}
