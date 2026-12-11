using ManagerAttendance.Common;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IAttendanceService
{
    Task<IEnumerable<AttendanceRecordDto>> GetAllAttendanceAsync();
    Task<PagedResult<AttendanceRecordDto>> GetPagedAttendanceAsync(AttendanceQueryParameters queryParams, CancellationToken cancellationToken = default);
    Task<AttendanceRecordDto?> GetAttendanceByIdAsync(int id);
    Task<IEnumerable<AttendanceRecordDto>> GetAttendanceByEmployeeIdAsync(int employeeId);
    Task<AttendanceRecordDto> CheckInAsync(CheckInDto dto);
    Task<AttendanceRecordDto?> CheckOutAsync(CheckOutDto dto);
    Task<AttendanceRecordDto?> UpdateAttendanceAsync(int id, UpdateAttendanceDto dto, CancellationToken cancellationToken = default);
    Task<AbsenceEvaluationResultDto> ProcessDailyAbsencesAsync(DateOnly targetDate, CancellationToken cancellationToken = default);
    Task<bool> DeleteAttendanceAsync(int id);
}
