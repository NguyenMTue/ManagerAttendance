using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class AttendanceCorrectionService : IAttendanceCorrectionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IDistributedLockService? _lockService;
    private readonly INotificationService? _notificationService;
    private readonly ICacheService? _cacheService;
    private readonly ILogger<AttendanceCorrectionService>? _logger;

    public AttendanceCorrectionService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IDistributedLockService? lockService = null,
        INotificationService? notificationService = null,
        ICacheService? cacheService = null,
        ILogger<AttendanceCorrectionService>? logger = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _lockService = lockService;
        _notificationService = notificationService;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<AttendanceCorrectionRequestDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(id, cancellationToken: cancellationToken);
        return request == null ? null : _mapper.Map<AttendanceCorrectionRequestDto>(request);
    }

    public async Task<IReadOnlyList<AttendanceCorrectionRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var items = await _unitOfWork.AttendanceCorrections.GetByEmployeeIdAsync(employeeId, cancellationToken);
        return _mapper.Map<List<AttendanceCorrectionRequestDto>>(items);
    }

    public async Task<PagedResult<AttendanceCorrectionRequestDto>> GetPagedRequestsAsync(AttendanceCorrectionQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.AttendanceCorrections.GetPagedAsync(queryParams, cancellationToken);

        return new PagedResult<AttendanceCorrectionRequestDto>
        {
            Items = _mapper.Map<List<AttendanceCorrectionRequestDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AttendanceCorrectionRequestDto> CreateRequestAsync(int employeeId, CreateAttendanceCorrectionDto dto, CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee == null || !employee.IsActive)
        {
            throw new ArgumentException($"Active employee with Id {employeeId} does not exist.");
        }

        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        if (dto.TargetDate > vnToday)
        {
            throw new ArgumentException("TargetDate cannot be in the future.");
        }

        var hasPending = await _unitOfWork.AttendanceCorrections.HasPendingForDateAsync(employeeId, dto.TargetDate, cancellationToken);
        if (hasPending)
        {
            throw new ConflictException($"You already have a pending correction request for {dto.TargetDate:dd/MM/yyyy}.");
        }

        DateTime? requestedArrivalUtc = dto.RequestedArrivalTime.HasValue
            ? TimeZoneHelper.EnsureUtc(dto.RequestedArrivalTime.Value)
            : null;
        DateTime? requestedDepartureUtc = dto.RequestedDepartureTime.HasValue
            ? TimeZoneHelper.EnsureUtc(dto.RequestedDepartureTime.Value)
            : null;

        if (requestedArrivalUtc.HasValue && requestedDepartureUtc.HasValue && requestedDepartureUtc.Value < requestedArrivalUtc.Value)
        {
            throw new ArgumentException("RequestedDepartureTime must be on or after RequestedArrivalTime.");
        }

        var existingRecords = await _unitOfWork.AttendanceRecords.GetRecordsForPeriodAsync(
            dto.TargetDate,
            dto.TargetDate,
            employeeId: employeeId,
            cancellationToken: cancellationToken);
        var existingRecord = existingRecords.FirstOrDefault();

        if (dto.CorrectionType == CorrectionType.ForgotCheckOut && existingRecord == null && !requestedArrivalUtc.HasValue)
        {
            throw new ArgumentException("No check-in record found on that date; please provide RequestedArrivalTime or use MissingRecord.");
        }

        var request = new AttendanceCorrectionRequest
        {
            EmployeeId = employeeId,
            AttendanceRecordId = existingRecord?.Id,
            TargetDate = dto.TargetDate,
            RequestedArrivalTime = requestedArrivalUtc,
            RequestedDepartureTime = requestedDepartureUtc,
            CorrectionType = dto.CorrectionType,
            Reason = dto.Reason.Trim(),
            Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.AttendanceCorrections.AddAsync(request, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var created = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(request.Id, cancellationToken: cancellationToken);
        return _mapper.Map<AttendanceCorrectionRequestDto>(created ?? request);
    }

    public async Task<AttendanceCorrectionRequestDto> ApproveRequestAsync(
        int requestId,
        int? approverEmployeeId,
        bool isDirectorOrAdmin,
        ReviewRequestDto? dto = null,
        CancellationToken cancellationToken = default,
        AccessScope? approverScope = null)
    {
        if (!isDirectorOrAdmin && !approverEmployeeId.HasValue)
        {
            throw new ForbiddenAccessException("Approver employee profile is required.");
        }

        await using var approveLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CorrectionApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && approveLock == null)
        {
            throw new ConflictException("This correction request is currently being processed by another reviewer.");
        }

        var updatedId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var request = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(requestId, trackChanges: true, ct)
                ?? throw new KeyNotFoundException($"AttendanceCorrectionRequest with Id {requestId} not found.");

            if (request.Status != RequestStatus.Pending)
            {
                throw new InvalidOperationException($"AttendanceCorrectionRequest with Id {requestId} cannot be approved from status '{request.Status}'.");
            }

            if (approverEmployeeId.HasValue && request.EmployeeId == approverEmployeeId.Value && !isDirectorOrAdmin)
            {
                throw new ForbiddenAccessException("You cannot approve your own correction request.");
            }

            if (approverScope is { IsManagerScoped: true } &&
                !approverScope.CanAccessEmployee(request.EmployeeId, request.Employee?.DepartmentId, request.Employee?.DirectManagerId))
            {
                throw new ForbiddenAccessException("You can only review correction requests for employees in your department or direct team.");
            }

            AttendanceRecord? record = null;
            if (request.AttendanceRecordId.HasValue)
            {
                record = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(request.AttendanceRecordId.Value, trackChanges: true, ct);
            }
            if (record == null)
            {
                var dateRecords = await _unitOfWork.AttendanceRecords.GetRecordsForPeriodAsync(
                    request.TargetDate,
                    request.TargetDate,
                    employeeId: request.EmployeeId,
                    cancellationToken: ct);
                var existing = dateRecords.FirstOrDefault();
                if (existing != null)
                {
                    record = await _unitOfWork.AttendanceRecords.GetByIdWithDetailsAsync(existing.Id, trackChanges: true, ct);
                }
            }

            var shift = record?.WorkShift ?? await AttendanceService.ResolveEffectiveShiftAsync(_unitOfWork, request.EmployeeId, request.TargetDate, ct);
            var now = DateTime.UtcNow;

            if (record == null)
            {
                var arrivalUtc = request.RequestedArrivalTime
                    ?? TimeZoneHelper.GetDayRangeUtcInVietnam(request.TargetDate.ToDateTime(TimeOnly.MinValue)).StartUtc.Add(shift.StartTime.ToTimeSpan());

                record = new AttendanceRecord
                {
                    EmployeeId = request.EmployeeId,
                    WorkShiftId = shift.Id > 0 ? shift.Id : null,
                    ArrivalTime = arrivalUtc,
                    DepartureTime = request.RequestedDepartureTime,
                    LocationValidationStatus = LocationValidationStatus.NotRequired,
                    CreatedAt = now
                };

                if (record.DepartureTime.HasValue && record.DepartureTime.Value < record.ArrivalTime)
                {
                    throw new InvalidOperationException("Corrected DepartureTime cannot be earlier than ArrivalTime.");
                }

                await AttendanceService.ApplyMetricsAsync(_unitOfWork, record, shift, explicitStatus: null, ct);
                record.Notes = $"[Correction #{request.Id} approved]";
                await _unitOfWork.AttendanceRecords.AddAsync(record, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else
            {
                if (request.RequestedArrivalTime.HasValue)
                {
                    record.ArrivalTime = TimeZoneHelper.EnsureUtc(request.RequestedArrivalTime.Value);
                }
                if (request.RequestedDepartureTime.HasValue)
                {
                    record.DepartureTime = TimeZoneHelper.EnsureUtc(request.RequestedDepartureTime.Value);
                }
                if (record.WorkShiftId == null && shift.Id > 0)
                {
                    record.WorkShiftId = shift.Id;
                }
                if (record.DepartureTime.HasValue && record.DepartureTime.Value < record.ArrivalTime)
                {
                    throw new InvalidOperationException("Corrected DepartureTime cannot be earlier than ArrivalTime.");
                }

                record.UpdatedAt = now;
                await AttendanceService.ApplyMetricsAsync(_unitOfWork, record, shift, explicitStatus: null, ct);
                var noteTag = $"[Correction #{request.Id} approved]";
                record.Notes = string.IsNullOrWhiteSpace(record.Notes) ? noteTag : $"{record.Notes} {noteTag}";
                _unitOfWork.AttendanceRecords.Update(record);
            }

            request.AttendanceRecordId = record.Id;
            request.Status = RequestStatus.Approved;
            request.ApproverId = approverEmployeeId;
            request.ApprovedAt = now;
            request.ApproverNotes = dto?.Notes?.Trim();
            request.UpdatedAt = now;

            _unitOfWork.AttendanceCorrections.Update(request);
            await _unitOfWork.SaveChangesAsync(ct);
            return request.Id;
        }, cancellationToken);

        var updated = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(updatedId, cancellationToken: cancellationToken);
        var resultEntity = updated!;
        await CacheInvalidationHelper.InvalidateDashboardKpiAsync(
            _cacheService,
            _unitOfWork,
            resultEntity.EmployeeId,
            resultEntity.Employee?.DepartmentId,
            resultEntity.Employee?.DirectManagerId,
            resultEntity.TargetDate,
            cancellationToken);

        await NotifyCorrectionStatusAsync(resultEntity, approved: true, cancellationToken);
        return _mapper.Map<AttendanceCorrectionRequestDto>(resultEntity);
    }

    public async Task<AttendanceCorrectionRequestDto> RejectRequestAsync(
        int requestId,
        int? approverEmployeeId,
        bool isDirectorOrAdmin,
        ReviewRequestDto? dto = null,
        CancellationToken cancellationToken = default,
        AccessScope? approverScope = null)
    {
        if (!isDirectorOrAdmin && !approverEmployeeId.HasValue)
        {
            throw new ForbiddenAccessException("Approver employee profile is required.");
        }

        await using var rejectLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CorrectionApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && rejectLock == null)
        {
            throw new ConflictException("This correction request is currently being processed by another reviewer.");
        }

        var request = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(requestId, trackChanges: true, cancellationToken)
            ?? throw new KeyNotFoundException($"AttendanceCorrectionRequest with Id {requestId} not found.");

        if (request.Status != RequestStatus.Pending)
        {
            throw new InvalidOperationException($"AttendanceCorrectionRequest with Id {requestId} cannot be rejected from status '{request.Status}'.");
        }

        if (approverEmployeeId.HasValue && request.EmployeeId == approverEmployeeId.Value && !isDirectorOrAdmin)
        {
            throw new ForbiddenAccessException("You cannot reject your own correction request.");
        }

        if (approverScope is { IsManagerScoped: true } &&
            !approverScope.CanAccessEmployee(request.EmployeeId, request.Employee?.DepartmentId, request.Employee?.DirectManagerId))
        {
            throw new ForbiddenAccessException("You can only review correction requests for employees in your department or direct team.");
        }

        var now = DateTime.UtcNow;
        request.Status = RequestStatus.Rejected;
        request.ApproverId = approverEmployeeId;
        request.ApprovedAt = now;
        request.ApproverNotes = dto?.Notes?.Trim();
        request.UpdatedAt = now;

        _unitOfWork.AttendanceCorrections.Update(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        var resultEntity = updated ?? request;
        await NotifyCorrectionStatusAsync(resultEntity, approved: false, cancellationToken);
        return _mapper.Map<AttendanceCorrectionRequestDto>(resultEntity);
    }

    public async Task<AttendanceCorrectionRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default)
    {
        await using var cancelLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.CorrectionApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && cancelLock == null)
        {
            throw new ConflictException("This correction request is currently being processed by another reviewer.");
        }

        var request = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(requestId, trackChanges: true, cancellationToken)
            ?? throw new KeyNotFoundException($"AttendanceCorrectionRequest with Id {requestId} not found.");

        if (!isPrivilegedAdmin && request.EmployeeId != callerEmployeeId)
        {
            throw new ForbiddenAccessException("You can only cancel your own correction requests.");
        }

        if (request.Status != RequestStatus.Pending)
        {
            throw new InvalidOperationException($"AttendanceCorrectionRequest with Id {requestId} cannot be cancelled from status '{request.Status}'.");
        }

        request.Status = RequestStatus.Cancelled;
        request.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.AttendanceCorrections.Update(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.AttendanceCorrections.GetByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        return _mapper.Map<AttendanceCorrectionRequestDto>(updated ?? request);
    }

    private async Task NotifyCorrectionStatusAsync(AttendanceCorrectionRequest entity, bool approved, CancellationToken cancellationToken)
    {
        if (_notificationService == null || entity.Employee == null || string.IsNullOrWhiteSpace(entity.Employee.UserId))
        {
            return;
        }

        try
        {
            var title = approved ? "Đơn giải trình chấm công đã được duyệt" : "Đơn giải trình chấm công bị từ chối";
            var notesSuffix = !approved && !string.IsNullOrWhiteSpace(entity.ApproverNotes)
                ? $" Lý do: {entity.ApproverNotes}"
                : string.Empty;
            var message = approved
                ? $"Đơn giải trình ngày {entity.TargetDate:dd/MM/yyyy} ({entity.CorrectionType}) đã được duyệt và cập nhật bảng công."
                : $"Đơn giải trình ngày {entity.TargetDate:dd/MM/yyyy} ({entity.CorrectionType}) đã bị từ chối.{notesSuffix}";
            var type = approved ? "CorrectionApproved" : "CorrectionRejected";

            await _notificationService.NotifyUserAsync(
                entity.Employee.UserId,
                title,
                message,
                type,
                "AttendanceCorrectionRequest",
                entity.Id,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to dispatch correction notification for request {RequestId}.", entity.Id);
        }
    }
}
