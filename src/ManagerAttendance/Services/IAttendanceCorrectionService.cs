using ManagerAttendance.Common;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IAttendanceCorrectionService
{
    Task<AttendanceCorrectionRequestDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionRequestDto>> GetMyRequestsAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<PagedResult<AttendanceCorrectionRequestDto>> GetPagedRequestsAsync(AttendanceCorrectionQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<AttendanceCorrectionRequestDto> CreateRequestAsync(int employeeId, CreateAttendanceCorrectionDto dto, CancellationToken cancellationToken = default);
    Task<AttendanceCorrectionRequestDto> ApproveRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<AttendanceCorrectionRequestDto> RejectRequestAsync(int requestId, int? approverEmployeeId, bool isDirectorOrAdmin, ReviewRequestDto? dto = null, CancellationToken cancellationToken = default, AccessScope? approverScope = null);
    Task<AttendanceCorrectionRequestDto> CancelRequestAsync(int requestId, int callerEmployeeId, bool isPrivilegedAdmin, CancellationToken cancellationToken = default);
}
