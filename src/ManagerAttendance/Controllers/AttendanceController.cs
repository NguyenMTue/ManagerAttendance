using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;
    private readonly IUnitOfWork _unitOfWork;

    public AttendanceController(IAttendanceService attendanceService, IUnitOfWork unitOfWork)
    {
        _attendanceService = attendanceService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.CanViewAllAttendance)]
    [SwaggerOperation(Summary = "Get All Attendance Records (Paged)", Description = "Retrieves attendance records with pagination, search, filtering, and sorting.")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AttendanceRecordDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAll([FromQuery] AttendanceQueryParameters queryParams, CancellationToken cancellationToken)
    {
        if (User.IsScopedManager())
        {
            var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!scope.IsManagerScoped)
            {
                return Forbid();
            }

            queryParams.ScopedManagerId = scope.CallerEmployeeId;
            queryParams.ScopedDepartmentId = scope.DepartmentId;
        }

        var result = await _attendanceService.GetPagedAttendanceAsync(queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<AttendanceRecordDto>>.Ok(result, "Attendance records retrieved successfully."));
    }

    [HttpGet("my-history")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current Employee Attendance History", Description = "Retrieves attendance history for the authenticated employee.")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<AttendanceRecordDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyHistory(CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên cho tài khoản đăng nhập hiện tại."));
        }

        var records = await _attendanceService.GetAttendanceByEmployeeIdAsync(empId.Value);
        return Ok(ApiResponse<IEnumerable<AttendanceRecordDto>>.Ok(records, "Attendance history retrieved successfully."));
    }

    [HttpGet("employee/{employeeId}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Employee Attendance History", Description = "Retrieves attendance history for a specific employee. Non-management users can only access their own records.")]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<AttendanceRecordDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetByEmployeeId(int employeeId, CancellationToken cancellationToken)
    {
        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, employeeId, cancellationToken))
        {
            return Forbid();
        }

        var records = await _attendanceService.GetAttendanceByEmployeeIdAsync(employeeId);
        return Ok(ApiResponse<IEnumerable<AttendanceRecordDto>>.Ok(records, "Employee attendance history retrieved successfully."));
    }

    [HttpPost("check-in")]
    [Authorize]
    [SwaggerOperation(Summary = "Employee Check-In", Description = "Records check-in timestamp for the authenticated employee.")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckIn([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CheckInDto? dto, CancellationToken cancellationToken)
    {
        dto ??= new CheckInDto();

        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        dto.EmployeeId = empId.Value;
        dto.ClientIp = HttpContext?.Connection.RemoteIpAddress?.ToString();

        try
        {
            var record = await _attendanceService.CheckInAsync(dto);
            return Ok(ApiResponse<AttendanceRecordDto>.Ok(record, "Check-in successful."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("check-out")]
    [Authorize]
    [SwaggerOperation(Summary = "Employee Check-Out", Description = "Records check-out timestamp for the authenticated employee's today record.")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckOut([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CheckOutDto? dto, CancellationToken cancellationToken)
    {
        dto ??= new CheckOutDto();

        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        dto.EmployeeId = empId.Value;
        dto.ClientIp = HttpContext?.Connection.RemoteIpAddress?.ToString();

        var record = await _attendanceService.CheckOutAsync(dto);
        if (record == null)
        {
            return BadRequest(ApiResponse<object>.Fail("Check-out thất bại: Không tìm thấy lượt Check-in hôm nay cho tài khoản này."));
        }

        return Ok(ApiResponse<AttendanceRecordDto>.Ok(record, "Check-out successful."));
    }

    [HttpPost("evaluate-absences")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Evaluate Daily Absences", Description = "Marks active scheduled employees without attendance, approved leave, or holiday exemption as Absent.")]
    [ProducesResponseType(typeof(ApiResponse<AbsenceEvaluationResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> EvaluateAbsences([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        var targetDate = date ?? DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        var result = await _attendanceService.ProcessDailyAbsencesAsync(targetDate, cancellationToken);
        return Ok(ApiResponse<AbsenceEvaluationResultDto>.Ok(result, "Daily absence evaluation completed."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Attendance Record (Admin/HR)", Description = "Manually adjusts attendance arrival/departure timestamps or status and recalculates metrics.")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateAttendanceDto dto, CancellationToken cancellationToken)
    {
        var updated = await _attendanceService.UpdateAttendanceAsync(id, dto, cancellationToken);
        if (updated == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Attendance record with Id {id} not found."));
        }

        return Ok(ApiResponse<AttendanceRecordDto>.Ok(updated, "Attendance record updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    [SwaggerOperation(Summary = "Delete Attendance Record", Description = "Deletes an attendance record by ID.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _attendanceService.DeleteAttendanceAsync(id);
        if (!success)
        {
            return NotFound(ApiResponse<object>.Fail($"Attendance record with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Attendance record deleted successfully."));
    }
}
