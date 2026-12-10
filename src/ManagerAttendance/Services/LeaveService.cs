using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class LeaveService : ILeaveService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IDistributedLockService? _lockService;
    private readonly INotificationService? _notificationService;
    private readonly ICacheService? _cacheService;
    private readonly ILogger<LeaveService>? _logger;

    public LeaveService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IDistributedLockService? lockService = null,
        INotificationService? notificationService = null,
        ICacheService? cacheService = null,
        ILogger<LeaveService>? logger = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _lockService = lockService;
        _notificationService = notificationService;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var types = await _unitOfWork.Leave.GetAllLeaveTypesAsync(includeInactive, cancellationToken);
        return _mapper.Map<List<LeaveTypeDto>>(types);
    }

    public async Task<LeaveTypeDto> CreateLeaveTypeAsync(CreateLeaveTypeDto dto, CancellationToken cancellationToken = default)
    {
        var normalizedCode = dto.Code.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.Leave.GetLeaveTypeByCodeAsync(normalizedCode, cancellationToken);
        if (existing != null)
        {
            throw new ConflictException($"LeaveType with code '{normalizedCode}' already exists.");
        }

        var leaveType = new LeaveType
        {
            Code = normalizedCode,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            DefaultDaysPerYear = dto.DefaultDaysPerYear,
            IsPaid = dto.IsPaid,
            RequiresBalance = dto.RequiresBalance,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Leave.AddLeaveTypeAsync(leaveType, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return _mapper.Map<LeaveTypeDto>(leaveType);
    }

    public async Task<IReadOnlyList<LeaveBalanceDto>> GetEmployeeBalancesAsync(int employeeId, int year, CancellationToken cancellationToken = default)
    {
        var balances = await _unitOfWork.Leave.GetBalancesByEmployeeAsync(employeeId, year, cancellationToken);
        return _mapper.Map<List<LeaveBalanceDto>>(balances);
    }

    public async Task<LeaveBalanceDto> UpsertBalanceAsync(UpsertLeaveBalanceDto dto, CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(dto.EmployeeId, cancellationToken);
        if (employee == null)
        {
            throw new ArgumentException($"Employee with Id {dto.EmployeeId} does not exist.");
        }

        var leaveType = await _unitOfWork.Leave.GetLeaveTypeByIdAsync(dto.LeaveTypeId, cancellationToken);
        if (leaveType == null)
        {
            throw new ArgumentException($"LeaveType with Id {dto.LeaveTypeId} does not exist.");
        }

        var existing = await _unitOfWork.Leave.GetBalanceAsync(dto.EmployeeId, dto.LeaveTypeId, dto.Year, trackChanges: true, cancellationToken);
        if (existing == null)
        {
            var balance = new LeaveBalance
            {
                EmployeeId = dto.EmployeeId,
                LeaveTypeId = dto.LeaveTypeId,
                Year = dto.Year,
                EntitledDays = dto.EntitledDays,
                UsedDays = 0m,
                UpdatedAt = DateTime.UtcNow
            };
            await _unitOfWork.Leave.AddBalanceAsync(balance, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var created = await _unitOfWork.Leave.GetBalanceAsync(dto.EmployeeId, dto.LeaveTypeId, dto.Year, cancellationToken: cancellationToken);
            return _mapper.Map<LeaveBalanceDto>(created ?? balance);
        }

        if (dto.EntitledDays < existing.UsedDays)
        {
            throw new ArgumentException($"EntitledDays ({dto.EntitledDays}) cannot be less than already UsedDays ({existing.UsedDays}).");
        }

        existing.EntitledDays = dto.EntitledDays;
        existing.UpdatedAt = DateTime.UtcNow;
        _unitOfWork.Leave.UpdateBalance(existing);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.Leave.GetBalanceAsync(dto.EmployeeId, dto.LeaveTypeId, dto.Year, cancellationToken: cancellationToken);
        return _mapper.Map<LeaveBalanceDto>(updated ?? existing);
    }

    public async Task<LeaveRequestDto?> GetRequestByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var request = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(id, cancellationToken: cancellationToken);
        return request == null ? null : _mapper.Map<LeaveRequestDto>(request);
    }

    public async Task<IReadOnlyList<LeaveRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var requests = await _unitOfWork.Leave.GetRequestsByEmployeeAsync(employeeId, cancellationToken);
        return _mapper.Map<List<LeaveRequestDto>>(requests);
    }

    public async Task<PagedResult<LeaveRequestDto>> GetPagedRequestsAsync(LeaveRequestQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.Leave.GetPagedRequestsAsync(queryParams, cancellationToken);

        return new PagedResult<LeaveRequestDto>
        {
            Items = _mapper.Map<List<LeaveRequestDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<LeaveRequestDto> CreateRequestAsync(int employeeId, CreateLeaveRequestDto dto, CancellationToken cancellationToken = default)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(employeeId, cancellationToken);
        if (employee == null || !employee.IsActive)
        {
            throw new ArgumentException($"Active employee with Id {employeeId} does not exist.");
        }

        var leaveType = await _unitOfWork.Leave.GetLeaveTypeByIdAsync(dto.LeaveTypeId, cancellationToken);
        if (leaveType == null || !leaveType.IsActive)
        {
            throw new ArgumentException($"Active LeaveType with Id {dto.LeaveTypeId} does not exist.");
        }

        if (dto.EndDate < dto.StartDate)
        {
            throw new ArgumentException("EndDate must be on or after StartDate.");
        }

        if (dto.Session != LeaveSession.FullDay && dto.EndDate != dto.StartDate)
        {
            throw new ArgumentException("Half-day leave requests must start and end on the same day.");
        }

        var holidayDates = await _unitOfWork.Holidays.GetHolidayDatesInRangeAsync(dto.StartDate, dto.EndDate, cancellationToken);
        var daysByYear = CalculateWorkingDaysByYear(dto.StartDate, dto.EndDate, holidayDates);
        if (dto.Session != LeaveSession.FullDay && daysByYear.ContainsKey(dto.StartDate.Year))
        {
            daysByYear[dto.StartDate.Year] = 0.5m;
        }
        decimal totalWorkingDays = daysByYear.Values.Sum();

        if (totalWorkingDays <= 0m)
        {
            throw new ArgumentException("Selected date range contains no working days (only weekends or public holidays).");
        }

        var hasOverlap = dto.Session == LeaveSession.FullDay
            ? await _unitOfWork.Leave.HasOverlappingRequestAsync(employeeId, dto.StartDate, dto.EndDate, cancellationToken: cancellationToken)
            : await _unitOfWork.Leave.HasOverlappingSessionRequestAsync(employeeId, dto.StartDate, dto.EndDate, dto.Session, cancellationToken: cancellationToken);
        if (hasOverlap)
        {
            throw new ConflictException("You already have an active or approved leave request overlapping these dates.");
        }

        if (leaveType.RequiresBalance)
        {
            foreach (var (year, days) in daysByYear.OrderBy(kvp => kvp.Key))
            {
                var balance = await _unitOfWork.Leave.GetBalanceAsync(employeeId, dto.LeaveTypeId, year, cancellationToken: cancellationToken);
                var available = balance?.RemainingDays ?? leaveType.DefaultDaysPerYear;
                if (available < days)
                {
                    throw new InvalidOperationException($"Insufficient leave balance for {year}. Available: {available} days, Requested: {days} days.");
                }
            }
        }

        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeId = dto.LeaveTypeId,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Session = dto.Session,
            TotalDays = totalWorkingDays,
            Reason = dto.Reason.Trim(),
            Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Leave.AddRequestAsync(request, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await InvalidateDashboardKpiCacheAsync(employeeId, employee.DepartmentId, employee.DirectManagerId, cancellationToken);

        var created = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(request.Id, cancellationToken: cancellationToken);
        return _mapper.Map<LeaveRequestDto>(created ?? request);
    }

    public async Task<LeaveRequestDto> ApproveRequestAsync(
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
            ? await _lockService.AcquireLockAsync(CacheKeys.LeaveApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && approveLock == null)
        {
            throw new ConflictException("This leave request is currently being processed by another reviewer.");
        }

        var updatedId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var request = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(requestId, trackChanges: true, ct)
                ?? throw new KeyNotFoundException($"LeaveRequest with Id {requestId} not found.");

            if (request.Status != RequestStatus.Pending && request.Status != RequestStatus.PendingExecutive)
            {
                throw new InvalidOperationException($"LeaveRequest with Id {requestId} cannot be approved from status '{request.Status}'.");
            }

            if (approverEmployeeId.HasValue && request.EmployeeId == approverEmployeeId.Value && !isDirectorOrAdmin)
            {
                throw new ForbiddenAccessException("You cannot approve your own leave request.");
            }

            if (approverScope is { IsManagerScoped: true } &&
                !approverScope.CanAccessEmployee(request.EmployeeId, request.Employee?.DepartmentId, request.Employee?.DirectManagerId))
            {
                throw new ForbiddenAccessException("You can only review leave requests for employees in your department or direct team.");
            }

            var now = DateTime.UtcNow;

            if (request.TotalDays > 3m)
            {
                if (request.Status == RequestStatus.Pending && !isDirectorOrAdmin)
                {
                    request.ManagerApproverId = approverEmployeeId;
                    request.ManagerApprovedAt = now;
                    request.Status = RequestStatus.PendingExecutive;
                    request.ApproverNotes = dto?.Notes?.Trim();
                    request.UpdatedAt = now;

                    _unitOfWork.Leave.UpdateRequest(request);
                    await _unitOfWork.SaveChangesAsync(ct);
                    return request.Id;
                }

                if (request.Status == RequestStatus.PendingExecutive && !isDirectorOrAdmin)
                {
                    throw new ForbiddenAccessException("Leave requests exceeding 3 days require final Director approval.");
                }

                // Director or Admin completes executive approval
                request.DirectorApproverId = approverEmployeeId;
                request.DirectorApprovedAt = now;
            }
            else
            {
                if (isDirectorOrAdmin)
                {
                    request.DirectorApproverId = approverEmployeeId;
                    request.DirectorApprovedAt = now;
                }
                else
                {
                    request.ManagerApproverId = approverEmployeeId;
                    request.ManagerApprovedAt = now;
                }
            }

            var leaveType = request.LeaveType ?? await _unitOfWork.Leave.GetLeaveTypeByIdAsync(request.LeaveTypeId, ct)
                ?? throw new InvalidOperationException($"LeaveType with Id {request.LeaveTypeId} not found.");

            if (leaveType.RequiresBalance)
            {
                var holidayDates = await _unitOfWork.Holidays.GetHolidayDatesInRangeAsync(request.StartDate, request.EndDate, ct);
                var daysByYear = CalculateWorkingDaysByYear(request.StartDate, request.EndDate, holidayDates);
                if (request.Session != LeaveSession.FullDay && daysByYear.ContainsKey(request.StartDate.Year))
                {
                    daysByYear[request.StartDate.Year] = 0.5m;
                }
                if (daysByYear.Count == 0 || daysByYear.Values.Sum() != request.TotalDays)
                {
                    daysByYear = new Dictionary<int, decimal> { [request.StartDate.Year] = request.TotalDays };
                }

                foreach (var (year, daysToDeduct) in daysByYear.OrderBy(kvp => kvp.Key))
                {
                    var balance = await _unitOfWork.Leave.GetBalanceForUpdateAsync(request.EmployeeId, request.LeaveTypeId, year, ct);
                    if (balance == null)
                    {
                        balance = new LeaveBalance
                        {
                            EmployeeId = request.EmployeeId,
                            LeaveTypeId = request.LeaveTypeId,
                            Year = year,
                            EntitledDays = leaveType.DefaultDaysPerYear,
                            UsedDays = 0m,
                            UpdatedAt = now
                        };
                        await _unitOfWork.Leave.AddBalanceAsync(balance, ct);
                    }

                    if (balance.RemainingDays < daysToDeduct)
                    {
                        throw new InvalidOperationException(
                            $"Insufficient leave balance for {year}. Remaining: {balance.RemainingDays} days, Requested: {daysToDeduct} days.");
                    }

                    balance.UsedDays += daysToDeduct;
                    balance.UpdatedAt = now;
                }
            }

            request.Status = RequestStatus.Approved;
            if (!string.IsNullOrWhiteSpace(dto?.Notes))
            {
                request.ApproverNotes = dto.Notes.Trim();
            }
            request.UpdatedAt = now;

            _unitOfWork.Leave.UpdateRequest(request);
            await _unitOfWork.SaveChangesAsync(ct);
            return request.Id;
        }, cancellationToken);

        var updated = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(updatedId, cancellationToken: cancellationToken);
        await InvalidateDashboardKpiCacheAsync(updated?.EmployeeId, updated?.Employee?.DepartmentId, updated?.Employee?.DirectManagerId, cancellationToken);

        if (_notificationService != null && updated?.Employee != null && !string.IsNullOrWhiteSpace(updated.Employee.UserId))
        {
            try
            {
                var (title, message, type) = updated.Status == RequestStatus.PendingExecutive
                    ? (
                        "Đơn nghỉ phép chờ Giám đốc duyệt",
                        $"Đơn nghỉ phép #{updated.Id} ({updated.StartDate:dd/MM/yyyy} - {updated.EndDate:dd/MM/yyyy}) đã được Quản lý thông qua và chuyển lên Giám đốc.",
                        "LeavePendingExecutive"
                    )
                    : (
                        "Đơn nghỉ phép đã được duyệt",
                        $"Đơn nghỉ phép từ {updated.StartDate:dd/MM/yyyy} đến {updated.EndDate:dd/MM/yyyy} ({updated.TotalDays} ngày) đã được phê duyệt.",
                        "LeaveApproved"
                    );

                await _notificationService.NotifyUserAsync(
                    updated.Employee.UserId,
                    title,
                    message,
                    type,
                    "LeaveRequest",
                    updated.Id,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to dispatch leave approval notification for request {RequestId}.", updated.Id);
            }
        }

        return _mapper.Map<LeaveRequestDto>(updated!);
    }

    public async Task<LeaveRequestDto> RejectRequestAsync(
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
            ? await _lockService.AcquireLockAsync(CacheKeys.LeaveApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && rejectLock == null)
        {
            throw new ConflictException("This leave request is currently being processed by another reviewer.");
        }

        var request = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(requestId, trackChanges: true, cancellationToken)
            ?? throw new KeyNotFoundException($"LeaveRequest with Id {requestId} not found.");

        if (request.Status != RequestStatus.Pending && request.Status != RequestStatus.PendingExecutive)
        {
            throw new InvalidOperationException($"LeaveRequest with Id {requestId} cannot be rejected from status '{request.Status}'.");
        }

        if (request.Status == RequestStatus.PendingExecutive && !isDirectorOrAdmin)
        {
            throw new ForbiddenAccessException("Requests awaiting executive decision can only be rejected by Director or Admin.");
        }

        if (approverEmployeeId.HasValue && request.EmployeeId == approverEmployeeId.Value && !isDirectorOrAdmin)
        {
            throw new ForbiddenAccessException("You cannot reject your own leave request.");
        }

        if (approverScope is { IsManagerScoped: true } &&
            !approverScope.CanAccessEmployee(request.EmployeeId, request.Employee?.DepartmentId, request.Employee?.DirectManagerId))
        {
            throw new ForbiddenAccessException("You can only review leave requests for employees in your department or direct team.");
        }

        var now = DateTime.UtcNow;
        if (isDirectorOrAdmin)
        {
            request.DirectorApproverId = approverEmployeeId;
            request.DirectorApprovedAt = now;
        }
        else
        {
            request.ManagerApproverId = approverEmployeeId;
            request.ManagerApprovedAt = now;
        }

        request.Status = RequestStatus.Rejected;
        request.ApproverNotes = dto?.Notes?.Trim();
        request.UpdatedAt = now;

        _unitOfWork.Leave.UpdateRequest(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        var resultEntity = updated ?? request;
        await InvalidateDashboardKpiCacheAsync(resultEntity.EmployeeId, resultEntity.Employee?.DepartmentId, resultEntity.Employee?.DirectManagerId, cancellationToken);

        if (_notificationService != null && resultEntity.Employee != null && !string.IsNullOrWhiteSpace(resultEntity.Employee.UserId))
        {
            try
            {
                var notesSuffix = string.IsNullOrWhiteSpace(resultEntity.ApproverNotes)
                    ? string.Empty
                    : $" Lý do: {resultEntity.ApproverNotes}";

                await _notificationService.NotifyUserAsync(
                    resultEntity.Employee.UserId,
                    "Đơn nghỉ phép bị từ chối",
                    $"Đơn nghỉ phép từ {resultEntity.StartDate:dd/MM/yyyy} đến {resultEntity.EndDate:dd/MM/yyyy} đã bị từ chối.{notesSuffix}",
                    "LeaveRejected",
                    "LeaveRequest",
                    resultEntity.Id,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to dispatch leave rejection notification for request {RequestId}.", resultEntity.Id);
            }
        }

        return _mapper.Map<LeaveRequestDto>(resultEntity);
    }

    public async Task<LeaveRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default)
    {
        await using var cancelLock = _lockService != null
            ? await _lockService.AcquireLockAsync(CacheKeys.LeaveApproveLock(requestId), TimeSpan.FromSeconds(15), cancellationToken)
            : null;

        if (_lockService != null && cancelLock == null)
        {
            throw new ConflictException("This leave request is currently being processed by another reviewer.");
        }

        var wasApproved = false;
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        LeaveRequest? cancelledRequest = null;

        var updatedId = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var request = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(requestId, trackChanges: true, ct)
                ?? throw new KeyNotFoundException($"LeaveRequest with Id {requestId} not found.");
            cancelledRequest = request;

            if (!isPrivilegedAdmin && request.EmployeeId != callerEmployeeId)
            {
                throw new ForbiddenAccessException("You can only cancel your own leave requests.");
            }

            if (request.Status == RequestStatus.Approved)
            {
                if (!isPrivilegedAdmin && request.StartDate <= vnToday)
                {
                    throw new InvalidOperationException("Approved leave requests starting today or earlier can only be cancelled by HR or Admin.");
                }

                wasApproved = true;
                var leaveType = request.LeaveType ?? await _unitOfWork.Leave.GetLeaveTypeByIdAsync(request.LeaveTypeId, ct);
                if (leaveType == null || leaveType.RequiresBalance)
                {
                    var holidayDates = await _unitOfWork.Holidays.GetHolidayDatesInRangeAsync(request.StartDate, request.EndDate, ct);
                    var daysByYear = CalculateWorkingDaysByYear(request.StartDate, request.EndDate, holidayDates);
                    if (request.Session != LeaveSession.FullDay && daysByYear.ContainsKey(request.StartDate.Year))
                    {
                        daysByYear[request.StartDate.Year] = 0.5m;
                    }
                    if (daysByYear.Count == 0 || daysByYear.Values.Sum() != request.TotalDays)
                    {
                        daysByYear = new Dictionary<int, decimal> { [request.StartDate.Year] = request.TotalDays };
                    }

                    var now = DateTime.UtcNow;
                    foreach (var (year, daysToRefund) in daysByYear.OrderBy(kvp => kvp.Key))
                    {
                        var balance = await _unitOfWork.Leave.GetBalanceForUpdateAsync(request.EmployeeId, request.LeaveTypeId, year, ct);
                        if (balance != null)
                        {
                            balance.UsedDays = Math.Max(0m, balance.UsedDays - daysToRefund);
                            balance.UpdatedAt = now;
                            _unitOfWork.Leave.UpdateBalance(balance);
                        }
                    }
                }
            }
            else if (request.Status != RequestStatus.Pending && request.Status != RequestStatus.PendingExecutive)
            {
                throw new InvalidOperationException($"LeaveRequest with Id {requestId} cannot be cancelled from status '{request.Status}'.");
            }

            request.Status = RequestStatus.Cancelled;
            request.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.Leave.UpdateRequest(request);
            await _unitOfWork.SaveChangesAsync(ct);
            return request.Id;
        }, cancellationToken);

        var updated = await _unitOfWork.Leave.GetRequestByIdWithDetailsAsync(updatedId, cancellationToken: cancellationToken);
        var resultEntity = updated ?? cancelledRequest!;
        await InvalidateDashboardKpiCacheAsync(resultEntity.EmployeeId, resultEntity.Employee?.DepartmentId, resultEntity.Employee?.DirectManagerId, cancellationToken);

        if (wasApproved &&
            isPrivilegedAdmin &&
            resultEntity.EmployeeId != callerEmployeeId &&
            _notificationService != null &&
            resultEntity.Employee != null &&
            !string.IsNullOrWhiteSpace(resultEntity.Employee.UserId))
        {
            try
            {
                await _notificationService.NotifyUserAsync(
                    resultEntity.Employee.UserId,
                    "Đơn nghỉ phép đã bị hủy",
                    $"Đơn nghỉ phép #{resultEntity.Id} ({resultEntity.StartDate:dd/MM/yyyy} - {resultEntity.EndDate:dd/MM/yyyy}) đã được HR/Admin hủy và hoàn lại {resultEntity.TotalDays:0.##} ngày phép.",
                    "LeaveCancelled",
                    "LeaveRequest",
                    resultEntity.Id,
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to dispatch leave cancellation notification for request {RequestId}.", resultEntity.Id);
            }
        }

        return _mapper.Map<LeaveRequestDto>(resultEntity);
    }

    public async Task<LeaveRolloverResultDto> RolloverAnnualLeaveAsync(
        int? targetYear = null,
        decimal maxCarryOverDays = 5m,
        CancellationToken cancellationToken = default)
    {
        var effectiveTargetYear = targetYear ?? DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime).Year;
        var sourceYear = effectiveTargetYear - 1;
        var cappedMaxCarryOver = Math.Max(0m, maxCarryOverDays);

        await using var rolloverLock = _lockService != null
            ? await _lockService.AcquireLockAsync($"lock:leave:rollover:{effectiveTargetYear}", TimeSpan.FromMinutes(2), cancellationToken)
            : null;

        if (_lockService != null && rolloverLock == null)
        {
            throw new ConflictException($"Leave rollover for year {effectiveTargetYear} is already in progress.");
        }

        LeaveRolloverResultDto? result = null;
        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var leaveTypes = (await _unitOfWork.Leave.GetAllLeaveTypesAsync(includeInactive: false, ct))
                .Where(lt => lt.RequiresBalance)
                .ToList();
            var activeEmployees = (await _unitOfWork.Employees.FindAsync(e => e.IsActive, trackChanges: false, ct))
                .ToList();
            var sourceBalances = (await _unitOfWork.Leave.GetBalancesByYearAsync(sourceYear, trackChanges: false, ct))
                .ToDictionary(b => (b.EmployeeId, b.LeaveTypeId));
            var existingTargets = (await _unitOfWork.Leave.GetBalancesByYearAsync(effectiveTargetYear, trackChanges: true, ct))
                .ToDictionary(b => (b.EmployeeId, b.LeaveTypeId));

            var now = DateTime.UtcNow;
            var createdCount = 0;
            var updatedCount = 0;
            var totalCarriedOver = 0m;

            foreach (var employee in activeEmployees)
            {
                foreach (var leaveType in leaveTypes)
                {
                    var key = (employee.Id, leaveType.Id);
                    var isAnnual = string.Equals(leaveType.Code, "ANNUAL", StringComparison.OrdinalIgnoreCase);
                    sourceBalances.TryGetValue(key, out var previousBalance);
                    var carryOver = isAnnual && previousBalance != null
                        ? Math.Min(cappedMaxCarryOver, Math.Max(0m, previousBalance.RemainingDays))
                        : 0m;

                    if (!existingTargets.TryGetValue(key, out var targetBalance))
                    {
                        var newBalance = new LeaveBalance
                        {
                            EmployeeId = employee.Id,
                            LeaveTypeId = leaveType.Id,
                            Year = effectiveTargetYear,
                            EntitledDays = leaveType.DefaultDaysPerYear,
                            CarriedOverDays = carryOver,
                            UsedDays = 0m,
                            UpdatedAt = now
                        };
                        await _unitOfWork.Leave.AddBalanceAsync(newBalance, ct);
                        createdCount++;
                        totalCarriedOver += carryOver;
                    }
                    else if (isAnnual && carryOver > 0m && targetBalance.CarriedOverDays == 0m)
                    {
                        targetBalance.CarriedOverDays = carryOver;
                        targetBalance.UpdatedAt = now;
                        _unitOfWork.Leave.UpdateBalance(targetBalance);
                        updatedCount++;
                        totalCarriedOver += carryOver;
                    }
                }
            }

            if (createdCount > 0 || updatedCount > 0)
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            result = new LeaveRolloverResultDto
            {
                SourceYear = sourceYear,
                TargetYear = effectiveTargetYear,
                EmployeesProcessed = activeEmployees.Count,
                BalancesCreated = createdCount,
                BalancesUpdated = updatedCount,
                TotalCarriedOverDays = totalCarriedOver
            };

            return 1;
        }, cancellationToken);

        return result!;
    }

    private static Dictionary<int, decimal> CalculateWorkingDaysByYear(DateOnly startDate, DateOnly endDate, HashSet<DateOnly> holidayDates)
    {
        var result = new Dictionary<int, decimal>();
        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            if (date.DayOfWeek != DayOfWeek.Saturday &&
                date.DayOfWeek != DayOfWeek.Sunday &&
                !holidayDates.Contains(date))
            {
                result[date.Year] = result.GetValueOrDefault(date.Year) + 1m;
            }
        }
        return result;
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
