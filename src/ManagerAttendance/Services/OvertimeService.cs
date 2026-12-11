using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class OvertimeService : IOvertimeService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IDistributedLockService? _lockService;
    private readonly INotificationService? _notificationService;
    private readonly ICacheService? _cacheService;
    private readonly ILogger<OvertimeService>? _logger;

    public OvertimeService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IDistributedLockService? lockService = null,
        INotificationService? notificationService = null,
        ICacheService? cacheService = null,
        ILogger<OvertimeService>? logger = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _lockService = lockService;
        _notificationService = notificationService;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<OvertimeRequestDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(id, cancellationToken: cancellationToken);
        return request == null ? null : _mapper.Map<OvertimeRequestDto>(request);
    }

    public async Task<IReadOnlyList<OvertimeRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var requests = await _unitOfWork.Overtime.GetByEmployeeIdAsync(employeeId, cancellationToken);
        return _mapper.Map<List<OvertimeRequestDto>>(requests);
    }

    public async Task<PagedResult<OvertimeRequestDto>> GetPagedRequestsAsync(OvertimeQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.Overtime.GetPagedAsync(queryParams, cancellationToken);

        return new PagedResult<OvertimeRequestDto>
        {
            Items = _mapper.Map<List<OvertimeRequestDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<OvertimeRequestDto> CreateRequestAsync(int employeeId, CreateOvertimeRequestDto dto, CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee == null || !employee.IsActive)
        {
            throw new ArgumentException($"Active employee with Id {employeeId} does not exist.");
        }

        if (dto.EndTime <= dto.StartTime)
        {
            throw new ArgumentException("Overtime EndTime must be after StartTime.");
        }

        var hasOverlap = await _unitOfWork.Overtime.HasOverlappingRequestAsync(
            employeeId,
            dto.WorkDate,
            dto.StartTime,
            dto.EndTime,
            cancellationToken: cancellationToken);

        if (hasOverlap)
        {
            throw new ConflictException("You already have an overlapping overtime request for this date and time range.");
        }

        var plannedHours = Math.Round((decimal)(dto.EndTime - dto.StartTime).TotalHours, 2, MidpointRounding.AwayFromZero);

        var request = new OvertimeRequest
        {
            EmployeeId = employeeId,
            WorkDate = dto.WorkDate,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            PlannedHours = plannedHours,
            Reason = dto.Reason.Trim(),
            Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Overtime.AddAsync(request, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateDashboardKpiCacheAsync(employeeId, employee.DepartmentId, employee.DirectManagerId, cancellationToken);

        var created = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(request.Id, cancellationToken: cancellationToken);
        return _mapper.Map<OvertimeRequestDto>(created ?? request);
    }

    public async Task<OvertimeRequestDto> ApproveRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null)
    {
        return await ReviewRequestAsync(requestId, approverEmployeeId, isDirectorOrAdmin, RequestStatus.Approved, dto, cancellationToken, approverScope);
    }

    public async Task<OvertimeRequestDto> RejectRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null)
    {
        return await ReviewRequestAsync(requestId, approverEmployeeId, isDirectorOrAdmin, RequestStatus.Rejected, dto, cancellationToken, approverScope);
    }

    private async Task<OvertimeRequestDto> ReviewRequestAsync(
        int requestId,
        int? approverEmployeeId,
        bool isDirectorOrAdmin,
        RequestStatus targetStatus,
        ReviewRequestDto? dto,
        CancellationToken cancellationToken,
        AccessScope? approverScope)
    {
        if (!isDirectorOrAdmin && !approverEmployeeId.HasValue)
        {
            throw new ForbiddenAccessException("Approver employee profile is required.");
        }

        await using var reviewLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.OvertimeApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && reviewLock == null)
        {
            throw new ConflictException("This overtime request is currently being processed by another reviewer.");
        }

        var request = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(requestId, trackChanges: true, cancellationToken)
            ?? throw new KeyNotFoundException($"OvertimeRequest with Id {requestId} not found.");

        if (request.Status != RequestStatus.Pending)
        {
            throw new InvalidOperationException($"OvertimeRequest with Id {requestId} cannot be updated from status '{request.Status}'.");
        }

        if (approverEmployeeId.HasValue && request.EmployeeId == approverEmployeeId.Value && !isDirectorOrAdmin)
        {
            throw new ForbiddenAccessException("You cannot review your own overtime request.");
        }

        if (approverScope is { IsManagerScoped: true } &&
            !approverScope.CanAccessEmployee(request.EmployeeId, request.Employee?.DepartmentId, request.Employee?.DirectManagerId))
        {
            throw new ForbiddenAccessException("You can only review overtime requests for employees in your department or direct team.");
        }

        var now = DateTime.UtcNow;
        request.Status = targetStatus;
        request.ApproverId = approverEmployeeId;
        request.ApprovedAt = now;
        request.ApproverNotes = dto?.Notes?.Trim();
        request.UpdatedAt = now;

        _unitOfWork.Overtime.Update(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        var resultEntity = updated ?? request;
        await InvalidateDashboardKpiCacheAsync(resultEntity.EmployeeId, resultEntity.Employee?.DepartmentId, resultEntity.Employee?.DirectManagerId, cancellationToken);

        if (_notificationService != null && resultEntity.Employee != null && !string.IsNullOrWhiteSpace(resultEntity.Employee.UserId))
        {
            try
            {
                var isApproved = targetStatus == RequestStatus.Approved;
                var title = isApproved ? "Đơn tăng ca đã được duyệt" : "Đơn tăng ca bị từ chối";
                var notesSuffix = !isApproved && !string.IsNullOrWhiteSpace(resultEntity.ApproverNotes)
                    ? $" Lý do: {resultEntity.ApproverNotes}"
                    : string.Empty;
                var message = isApproved
                    ? $"Đơn tăng ca ngày {resultEntity.WorkDate:dd/MM/yyyy} ({resultEntity.PlannedHours}h) đã được phê duyệt."
                    : $"Đơn tăng ca ngày {resultEntity.WorkDate:dd/MM/yyyy} ({resultEntity.PlannedHours}h) đã bị từ chối.{notesSuffix}";
                var type = isApproved ? "OvertimeApproved" : "OvertimeRejected";

                await _notificationService.NotifyUserAsync(
                    resultEntity.Employee.UserId,
                    title,
                    message,
                    type,
                    "OvertimeRequest",
                    resultEntity.Id,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to dispatch overtime notification for request {RequestId}.", resultEntity.Id);
            }
        }

        return _mapper.Map<OvertimeRequestDto>(resultEntity);
    }

    public async Task<OvertimeRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default)
    {
        await using var cancelLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.OvertimeApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && cancelLock == null)
        {
            throw new ConflictException("This overtime request is currently being processed by another reviewer.");
        }

        var request = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(requestId, trackChanges: true, cancellationToken)
            ?? throw new KeyNotFoundException($"OvertimeRequest with Id {requestId} not found.");

        if (!isPrivilegedAdmin && request.EmployeeId != callerEmployeeId)
        {
            throw new ForbiddenAccessException("You can only cancel your own overtime requests.");
        }

        if (request.Status != RequestStatus.Pending)
        {
            throw new InvalidOperationException($"OvertimeRequest with Id {requestId} cannot be cancelled from status '{request.Status}'.");
        }

        request.Status = RequestStatus.Cancelled;
        request.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Overtime.Update(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        var resultEntity = updated ?? request;
        await InvalidateDashboardKpiCacheAsync(resultEntity.EmployeeId, resultEntity.Employee?.DepartmentId, resultEntity.Employee?.DirectManagerId, cancellationToken);
        return _mapper.Map<OvertimeRequestDto>(resultEntity);
    }

    private Task InvalidateDashboardKpiCacheAsync(int? employeeId, int? departmentId, int? directManagerId, CancellationToken cancellationToken)
    {
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        return CacheInvalidationHelper.InvalidateDashboardKpiAsync(
            _cacheService,
            _unitOfWork,
            employeeId,
            departmentId,
            directManagerId,
            vnToday,
            cancellationToken);
    }
}
