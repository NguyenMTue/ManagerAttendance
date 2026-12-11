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
public class LeaveController : ControllerBase
{
    private readonly ILeaveService _leaveService;
    private readonly IUnitOfWork _unitOfWork;

    public LeaveController(ILeaveService leaveService, IUnitOfWork unitOfWork)
    {
        _leaveService = leaveService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet("types")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Leave Types")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LeaveTypeDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLeaveTypes([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var types = await _leaveService.GetLeaveTypesAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LeaveTypeDto>>.Ok(types, "Leave types retrieved successfully."));
    }

    [HttpPost("types")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Leave Type")]
    [ProducesResponseType(typeof(ApiResponse<LeaveTypeDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateLeaveType([FromBody] CreateLeaveTypeDto dto, CancellationToken cancellationToken)
    {
        var created = await _leaveService.CreateLeaveTypeAsync(dto, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<LeaveTypeDto>.Ok(created, "Leave type created successfully."));
    }

    [HttpGet("my-balances")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current Employee Leave Balances")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LeaveBalanceDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyBalances([FromQuery] int? year, CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var targetYear = year ?? TimeZoneHelper.CurrentVietnamTime.Year;
        var balances = await _leaveService.GetEmployeeBalancesAsync(empId.Value, targetYear, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LeaveBalanceDto>>.Ok(balances, "Leave balances retrieved successfully."));
    }

    [HttpGet("balances/{employeeId}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Employee Leave Balances")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LeaveBalanceDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetBalancesByEmployee(int employeeId, [FromQuery] int? year, CancellationToken cancellationToken)
    {
        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, employeeId, cancellationToken))
        {
            return Forbid();
        }

        var targetYear = year ?? TimeZoneHelper.CurrentVietnamTime.Year;
        var balances = await _leaveService.GetEmployeeBalancesAsync(employeeId, targetYear, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LeaveBalanceDto>>.Ok(balances, "Leave balances retrieved successfully."));
    }

    [HttpPut("balances")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Upsert Employee Leave Balance")]
    [ProducesResponseType(typeof(ApiResponse<LeaveBalanceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertBalance([FromBody] UpsertLeaveBalanceDto dto, CancellationToken cancellationToken)
    {
        var result = await _leaveService.UpsertBalanceAsync(dto, cancellationToken);
        return Ok(ApiResponse<LeaveBalanceDto>.Ok(result, "Leave balance saved successfully."));
    }

    [HttpGet("requests")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Get All Leave Requests (Paged)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LeaveRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllRequests([FromQuery] LeaveRequestQueryParameters queryParams, CancellationToken cancellationToken)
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

        var result = await _leaveService.GetPagedRequestsAsync(queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<LeaveRequestDto>>.Ok(result, "Leave requests retrieved successfully."));
    }

    [HttpGet("my-requests")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current Employee Leave Requests")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<LeaveRequestDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyRequests(CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var requests = await _leaveService.GetMyRequestsAsync(empId.Value, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<LeaveRequestDto>>.Ok(requests, "Leave requests retrieved successfully."));
    }

    [HttpGet("requests/{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Leave Request by ID")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRequestDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRequestById(int id, CancellationToken cancellationToken)
    {
        var request = await _leaveService.GetRequestByIdAsync(id, cancellationToken);
        if (request == null)
        {
            return NotFound(ApiResponse<object>.Fail($"LeaveRequest with Id {id} not found."));
        }

        if (!await User.CanAccessTargetEmployeeAsync(_unitOfWork, request.EmployeeId, cancellationToken))
        {
            return Forbid();
        }

        return Ok(ApiResponse<LeaveRequestDto>.Ok(request, "Leave request retrieved successfully."));
    }

    [HttpPost("requests")]
    [Authorize]
    [SwaggerOperation(Summary = "Submit Leave Request")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRequestDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRequest([FromBody] CreateLeaveRequestDto dto, CancellationToken cancellationToken)
    {
        var empId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        if (!empId.HasValue)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var created = await _leaveService.CreateRequestAsync(empId.Value, dto, cancellationToken);
        return CreatedAtAction(nameof(GetRequestById), new { id = created.Id }, ApiResponse<LeaveRequestDto>.Ok(created, "Leave request submitted successfully."));
    }

    [HttpPut("requests/{id}/approve")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Approve Leave Request", Description = "Manager approves <=3 days directly or escalates >3 days to PendingExecutive; Director/Admin performs final approval and atomic balance deduction.")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveRequest(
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
        var updated = await _leaveService.ApproveRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(updated, "Leave request processed successfully."));
    }

    [HttpPut("requests/{id}/reject")]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Reject Leave Request")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RejectRequest(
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
        var updated = await _leaveService.RejectRequestAsync(id, approverId, isDirectorOrAdmin, dto, cancellationToken, approverScope);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(updated, "Leave request rejected."));
    }

    [HttpPut("requests/{id}/cancel")]
    [Authorize]
    [SwaggerOperation(Summary = "Cancel Leave Request")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelRequest(int id, CancellationToken cancellationToken)
    {
        var callerEmpId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
        var isPrivilegedAdmin = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.HR);
        if (!callerEmpId.HasValue && !isPrivilegedAdmin)
        {
            return BadRequest(ApiResponse<object>.Fail("Không tìm thấy thông tin nhân viên liên kết với tài khoản hiện tại."));
        }

        var updated = await _leaveService.CancelRequestAsync(id, callerEmpId ?? 0, isPrivilegedAdmin, cancellationToken);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(updated, "Leave request cancelled."));
    }

    [HttpPost("rollover")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Trigger Annual Leave Balance Rollover")]
    [ProducesResponseType(typeof(ApiResponse<LeaveRolloverResultDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RolloverLeaveBalances(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LeaveRolloverRequestDto? dto,
        CancellationToken cancellationToken)
    {
        var result = await _leaveService.RolloverAnnualLeaveAsync(
            dto?.TargetYear,
            dto?.MaxCarryOverDays ?? 5m,
            cancellationToken);
        return Ok(ApiResponse<LeaveRolloverResultDto>.Ok(result, "Annual leave rollover completed."));
    }
}
