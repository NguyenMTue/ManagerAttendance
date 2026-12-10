using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface ILeaveRepository
{
    // LeaveTypes
    Task<IReadOnlyList<LeaveType>> GetAllLeaveTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<LeaveType?> GetLeaveTypeByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<LeaveType?> GetLeaveTypeByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task AddLeaveTypeAsync(LeaveType leaveType, CancellationToken cancellationToken = default);

    // LeaveBalances
    Task<LeaveBalance?> GetBalanceAsync(int employeeId, int leaveTypeId, int year, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task<LeaveBalance?> GetBalanceForUpdateAsync(int employeeId, int leaveTypeId, int year, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LeaveBalance>> GetBalancesByEmployeeAsync(int employeeId, int year, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LeaveBalance>> GetBalancesByYearAsync(int year, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task AddBalanceAsync(LeaveBalance balance, CancellationToken cancellationToken = default);
    void UpdateBalance(LeaveBalance balance);

    // LeaveRequests
    Task<LeaveRequest?> GetRequestByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LeaveRequest>> GetRequestsByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedRequestsAsync(LeaveRequestQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<bool> HasOverlappingRequestAsync(int employeeId, DateOnly startDate, DateOnly endDate, int? excludeRequestId = null, CancellationToken cancellationToken = default);
    Task<bool> HasOverlappingSessionRequestAsync(int employeeId, DateOnly startDate, DateOnly endDate, LeaveSession session, int? excludeRequestId = null, CancellationToken cancellationToken = default);
    Task<HashSet<int>> GetApprovedLeaveEmployeeIdsForDateAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task AddRequestAsync(LeaveRequest request, CancellationToken cancellationToken = default);
    void UpdateRequest(LeaveRequest request);
}
