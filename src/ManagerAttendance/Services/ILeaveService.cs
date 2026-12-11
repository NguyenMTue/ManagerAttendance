using ManagerAttendance.Common;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface ILeaveService
{
    Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<LeaveTypeDto> CreateLeaveTypeAsync(CreateLeaveTypeDto dto, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LeaveBalanceDto>> GetEmployeeBalancesAsync(int employeeId, int year, CancellationToken cancellationToken = default);
    Task<LeaveBalanceDto> UpsertBalanceAsync(UpsertLeaveBalanceDto dto, CancellationToken cancellationToken = default);

    Task<LeaveRequestDto?> GetRequestByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LeaveRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<PagedResult<LeaveRequestDto>> GetPagedRequestsAsync(LeaveRequestQueryParameters queryParams, CancellationToken cancellationToken = default);

    Task<LeaveRequestDto> CreateRequestAsync(int employeeId, CreateLeaveRequestDto dto, CancellationToken cancellationToken = default);
    Task<LeaveRequestDto> ApproveRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<LeaveRequestDto> RejectRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<LeaveRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default);
    Task<LeaveRolloverResultDto> RolloverAnnualLeaveAsync(int? targetYear = null, decimal maxCarryOverDays = 5m, CancellationToken cancellationToken = default);
}
