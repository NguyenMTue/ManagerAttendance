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
[Route("api/attendance-corrections")]
[Produces("application/json")]
public class AttendanceCorrectionsController : ControllerBase
{
    private readonly IAttendanceCorrectionService _correctionService;
    private readonly IUnitOfWork _unitOfWork;

    public AttendanceCorrectionsController(IAttendanceCorrectionService correctionService, IUnitOfWork unitOfWork)
    {
        _correctionService = correctionService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Get All Attendance Correction Requests (Paged)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AttendanceCorrectionRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] AttendanceCorrectionQueryParameters queryParams, CancellationToken cancellationToken)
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

        var result = await _correctionService.GetPagedRequestsAsync(queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<AttendanceCorrectionRequestDto>>.Ok(result, "Attendance correction requests retrieved successfully."));
    }

    [HttpGet("my")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current Employee Correction Requests")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<AttendanceCorrectionRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyRequests(CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var items = await _correctionService.GetMyRequestsAsync(empId.Value, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<AttendanceCorrectionRequestDto>>.Ok(items, "Attendance correction requests retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Attendance Correction Request by ID")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceCorrectionRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var request = await _correctionService.GetByIdAsync(id, cancellationToken);
        if (request == null)
        {
            return NotFound(ApiResponse<object>.Fail($"AttendanceCorrectionRequest with Id {id} not found."));
        }

        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, request.EmployeeId, cancellationToken))
        {
            return Forbid();
        }

        return Ok(ApiResponse<AttendanceCorrectionRequestDto>.Ok(request, "Attendance correction request retrieved successfully."));
    }

    [HttpPost]
    [Authorize]
    [SwaggerOperation(Summary = "Submit Attendance Correction Request")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceCorrectionRequestDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateAttendanceCorrectionDto dto, CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var created = await _correctionService.CreateRequestAsync(empId.Value, dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<AttendanceCorrectionRequestDto>.Ok(created, "Attendance correction request submitted successfully."));
    }

    [HttpPut("{id}/approve")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Approve Attendance Correction Request")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceCorrectionRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReviewRequestDto? dto,
        CancellationToken cancellationToken)
    {
        var approverId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        var isAdmin = User.IsInRole(AppRoles.Admin);
        if (!approverId.HasValue && !isAdmin)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy hồ sơ nhân viên của người phê duyệt."));
        }

        AccessScope? approverScope = null;
        if (User.IsScopedManager())
        {
            approverScope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!approverScope.IsManagerScoped)
            {
                return Forbid();
            }
        }

        var isDirectorOrAdmin = User.IsInRole(AppRoles.Director) || isAdmin;
        var updated = await _correctionService.ApproveRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<AttendanceCorrectionRequestDto>.Ok(updated, "Attendance correction request approved."));
    }

    [HttpPut("{id}/reject")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Reject Attendance Correction Request")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceCorrectionRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReviewRequestDto? dto,
        CancellationToken cancellationToken)
    {
        var approverId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        var isAdmin = User.IsInRole(AppRoles.Admin);
        if (!approverId.HasValue && !isAdmin)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy hồ sơ nhân viên của người phê duyệt."));
        }

        AccessScope? approverScope = null;
        if (User.IsScopedManager())
        {
            approverScope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!approverScope.IsManagerScoped)
            {
                return Forbid();
            }
        }

        var isDirectorOrAdmin = User.IsInRole(AppRoles.Director) || isAdmin;
        var updated = await _correctionService.RejectRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<AttendanceCorrectionRequestDto>.Ok(updated, "Attendance correction request rejected."));
    }

    [HttpPut("{id}/cancel")]
    [Authorize]
    [SwaggerOperation(Summary = "Cancel Attendance Correction Request")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceCorrectionRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var callerEmpId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        var isPrivilegedAdmin = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.HR);
        if (!callerEmpId.HasValue && !isPrivilegedAdmin)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var updated = await _correctionService.CancelRequestAsync(id, callerEmpId ?? 0, isPrivilegedAdmin, cancellationToken);
        return Ok(ApiResponse<AttendanceCorrectionRequestDto>.Ok(updated, "Attendance correction request cancelled."));
    }
}
