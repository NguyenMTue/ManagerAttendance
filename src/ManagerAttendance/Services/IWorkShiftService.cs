using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IWorkShiftService
{
    Task<IReadOnlyList<WorkShiftDto>> GetAllShiftsAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<WorkShiftDto?> GetShiftByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<WorkShiftDto> CreateShiftAsync(CreateWorkShiftDto dto, CancellationToken cancellationToken = default);
    Task<bool> UpdateShiftAsync(int id, UpdateWorkShiftDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteShiftAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmployeeScheduleDto>> GetEmployeeSchedulesAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeScheduleDto> AssignScheduleAsync(CreateEmployeeScheduleDto dto, CancellationToken cancellationToken = default);
    Task<bool> DeleteScheduleAsync(int scheduleId, CancellationToken cancellationToken = default);
}
