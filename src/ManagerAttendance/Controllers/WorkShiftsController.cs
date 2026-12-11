using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class WorkShiftsController : ControllerBase
{
    private readonly IWorkShiftService _workShiftService;
    private readonly IUnitOfWork _unitOfWork;

    public WorkShiftsController(IWorkShiftService workShiftService, IUnitOfWork unitOfWork)
    {
        _workShiftService = workShiftService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet]
    [Authorize]
    [SwaggerOperation(Summary = "Get All Work Shifts")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<WorkShiftDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var shifts = await _workShiftService.GetAllShiftsAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<WorkShiftDto>>.Ok(shifts, "Work shifts retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Work Shift by ID")]
    [ProducesResponseType(typeof(ApiResponse<WorkShiftDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var shift = await _workShiftService.GetShiftByIdAsync(id, cancellationToken);
        if (shift == null)
        {
            return NotFound(ApiResponse<object>.Fail($"WorkShift with Id {id} not found."));
        }

        return Ok(ApiResponse<WorkShiftDto>.Ok(shift, "Work shift retrieved successfully."));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Work Shift")]
    [ProducesResponseType(typeof(ApiResponse<WorkShiftDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateWorkShiftDto dto, CancellationToken cancellationToken)
    {
        var created = await _workShiftService.CreateShiftAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<WorkShiftDto>.Ok(created, "Work shift created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Work Shift")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateWorkShiftDto dto, CancellationToken cancellationToken)
    {
        var updated = await _workShiftService.UpdateShiftAsync(id, dto, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"WorkShift with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Work shift updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Delete Work Shift")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _workShiftService.DeleteShiftAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"WorkShift with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Work shift deleted successfully."));
    }

    [HttpGet("schedules/employee/{employeeId}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Employee Schedules")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<EmployeeScheduleDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEmployeeSchedules(int employeeId, CancellationToken cancellationToken)
    {
        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, employeeId, cancellationToken))
        {
            return Forbid();
        }

        var schedules = await _workShiftService.GetEmployeeSchedulesAsync(employeeId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<EmployeeScheduleDto>>.Ok(schedules, "Employee schedules retrieved successfully."));
    }

    [HttpPost("schedules")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Assign Work Shift Schedule to Employee")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeScheduleDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> AssignSchedule([FromBody] CreateEmployeeScheduleDto dto, CancellationToken cancellationToken)
    {
        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, dto.EmployeeId, cancellationToken))
        {
            return Forbid();
        }

        var created = await _workShiftService.AssignScheduleAsync(dto, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeScheduleDto>.Ok(created, "Schedule assigned successfully."));
    }

    [HttpDelete("schedules/{scheduleId}")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Delete Employee Schedule")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSchedule(int scheduleId, CancellationToken cancellationToken)
    {
        if (User.IsScopedManager())
        {
            var schedule = await _unitOfWork.EmployeeSchedules.GetByIdAsync(scheduleId, cancellationToken);
            if (schedule == null)
            {
                return NotFound(ApiResponse<object>.Fail($"EmployeeSchedule with Id {scheduleId} not found."));
            }

            if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, schedule.EmployeeId, cancellationToken))
            {
                return Forbid();
            }
        }

        var deleted = await _workShiftService.DeleteScheduleAsync(scheduleId, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"EmployeeSchedule with Id {scheduleId} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { scheduleId }, "Schedule deleted successfully."));
    }
}
