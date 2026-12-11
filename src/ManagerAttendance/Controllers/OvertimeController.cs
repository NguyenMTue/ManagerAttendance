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
public class OvertimeController : ControllerBase
{
    private readonly IOvertimeService _overtimeService;
    private readonly IUnitOfWork _unitOfWork;

    public OvertimeController(IOvertimeService overtimeService, IUnitOfWork unitOfWork)
    {
        _overtimeService = overtimeService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Get All Overtime Requests (Paged)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<OvertimeRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] OvertimeQueryParameters queryParams, CancellationToken cancellationToken)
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

        var result = await _overtimeService.GetPagedRequestsAsync(queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<OvertimeRequestDto>>.Ok(result, "Overtime requests retrieved successfully."));
    }

    [HttpGet("my-requests")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current Employee Overtime Requests")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<OvertimeRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyRequests(CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var items = await _overtimeService.GetMyRequestsAsync(empId.Value, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<OvertimeRequestDto>>.Ok(items, "Overtime requests retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Overtime Request by ID")]
    [ProducesResponseType(typeof(ApiResponse<OvertimeRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var request = await _overtimeService.GetByIdAsync(id, cancellationToken);
        if (request == null)
        {
            return NotFound(ApiResponse<object>.Fail($"OvertimeRequest with Id {id} not found."));
        }

        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, request.EmployeeId, cancellationToken))
        {
            return Forbid();
        }

        return Ok(ApiResponse<OvertimeRequestDto>.Ok(request, "Overtime request retrieved successfully."));
    }

    [HttpPost]
    [Authorize]
    [SwaggerOperation(Summary = "Submit Overtime Request")]
    [ProducesResponseType(typeof(ApiResponse<OvertimeRequestDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateOvertimeRequestDto dto, CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var created = await _overtimeService.CreateRequestAsync(empId.Value, dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<OvertimeRequestDto>.Ok(created, "Overtime request submitted successfully."));
    }

    [HttpPut("{id}/approve")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Approve Overtime Request")]
    [ProducesResponseType(typeof(ApiResponse<OvertimeRequestDto>), StatusCodes.Status200OK)]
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
        var updated = await _overtimeService.ApproveRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(updated, "Overtime request approved."));
    }

    [HttpPut("{id}/reject")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Reject Overtime Request")]
    [ProducesResponseType(typeof(ApiResponse<OvertimeRequestDto>), StatusCodes.Status200OK)]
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
        var updated = await _overtimeService.RejectRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(updated, "Overtime request rejected."));
    }

    [HttpPut("{id}/cancel")]
    [Authorize]
    [SwaggerOperation(Summary = "Cancel Overtime Request")]
    [ProducesResponseType(typeof(ApiResponse<OvertimeRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var callerEmpId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        var isPrivilegedAdmin = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.HR);
        if (!callerEmpId.HasValue && !isPrivilegedAdmin)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var updated = await _overtimeService.CancelRequestAsync(id, callerEmpId ?? 0, isPrivilegedAdmin, cancellationToken);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(updated, "Overtime request cancelled."));
    }
}
