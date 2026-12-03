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

    public OvertimeService(IUnitOfWork unitOfWork, IMapper mapper)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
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

        var created = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(request.Id, cancellationToken: cancellationToken);
        return _mapper.Map<OvertimeRequestDto>(created ?? request);
    }

    public async Task<OvertimeRequestDto> ApproveRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default)
    {
        return await ReviewRequestAsync(requestId, approverEmployeeId, isDirectorOrAdmin, RequestStatus.Approved, dto, cancellationToken);
    }

    public async Task<OvertimeRequestDto> RejectRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default)
    {
        return await ReviewRequestAsync(requestId, approverEmployeeId, isDirectorOrAdmin, RequestStatus.Rejected, dto, cancellationToken);
    }

    private async Task<OvertimeRequestDto> ReviewRequestAsync(
        int requestId,
        int? approverEmployeeId,
        bool isDirectorOrAdmin,
        RequestStatus targetStatus,
        ReviewRequestDto? dto,
        CancellationToken cancellationToken)
    {
        if (!isDirectorOrAdmin && !approverEmployeeId.HasValue)
        {
            throw new ForbiddenAccessException("Approver employee profile is required.");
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

        var now = DateTime.UtcNow;
        request.Status = targetStatus;
        request.ApproverId = approverEmployeeId;
        request.ApprovedAt = now;
        request.ApproverNotes = dto?.Notes?.Trim();
        request.UpdatedAt = now;

        _unitOfWork.Overtime.Update(request);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var updated = await _unitOfWork.Overtime.GetByIdWithDetailsAsync(requestId, cancellationToken: cancellationToken);
        return _mapper.Map<OvertimeRequestDto>(updated ?? request);
    }

    public async Task<OvertimeRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default)
    {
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
        return _mapper.Map<OvertimeRequestDto>(updated ?? request);
    }
}
