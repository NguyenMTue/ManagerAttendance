using ManagerAttendance.Common;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IOvertimeService
{
    Task<OvertimeRequestDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OvertimeRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<PagedResult<OvertimeRequestDto>> GetPagedRequestsAsync(OvertimeQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<OvertimeRequestDto> CreateRequestAsync(int employeeId, CreateOvertimeRequestDto dto, CancellationToken cancellationToken = default);
    Task<OvertimeRequestDto> ApproveRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<OvertimeRequestDto> RejectRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<OvertimeRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default);
}
