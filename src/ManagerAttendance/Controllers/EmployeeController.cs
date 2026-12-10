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
public class EmployeeController : ControllerBase
{
    private readonly IEmployeeService _employeeService;
    private readonly IUnitOfWork _unitOfWork;

    public EmployeeController(IEmployeeService employeeService, IUnitOfWork unitOfWork)
    {
        _employeeService = employeeService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.RequireManagement)]
    [SwaggerOperation(Summary = "Get All Employees (Paged)", Description = "Retrieves employees with pagination, filtering, and sorting.")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<EmployeeDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAll([FromQuery] EmployeeQueryParameters queryParams, CancellationToken cancellationToken)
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

        var result = await _employeeService.GetPagedEmployeesAsync(queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<EmployeeDto>>.Ok(result, "Employees retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Employee by ID", Description = "Retrieves an employee by ID. Non-management users can only access their own profile; Managers are scoped to their department/team.")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        if (!User.IsPrivilegedViewer())
        {
            var currentEmpId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
            if (!currentEmpId.HasValue || currentEmpId.Value != id)
            {
                return Forbid();
            }
        }

        var employee = await _employeeService.GetEmployeeByIdAsync(id);
        if (employee == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {id} not found."));
        }

        if (User.IsScopedManager())
        {
            var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!scope.CanAccessEmployee(employee.Id, employee.DepartmentId, employee.DirectManagerId))
            {
                return Forbid();
            }
        }

        return Ok(ApiResponse<EmployeeDto>.Ok(employee, "Employee retrieved successfully."));
    }

    [HttpPost("developer")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Create Developer Employee", Description = "Creates a new Developer employee using TPH inheritance.")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateDeveloper([FromBody] CreateDeveloperDto dto, CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ApplyManagerScopeOnCreateAsync(dto, cancellationToken);
        if (scopeCheck != null) return scopeCheck;

        var result = await _employeeService.CreateDeveloperAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<EmployeeDto>.Ok(result, "Developer created successfully."));
    }

    [HttpPost("qa")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Create QA Employee", Description = "Creates a new QA employee using TPH inheritance.")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateQA([FromBody] CreateQADto dto, CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ApplyManagerScopeOnCreateAsync(dto, cancellationToken);
        if (scopeCheck != null) return scopeCheck;

        var result = await _employeeService.CreateQAAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<EmployeeDto>.Ok(result, "QA employee created successfully."));
    }

    [HttpPost("manager")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Create Manager Employee", Description = "Creates a new Manager employee using TPH inheritance.")]
    [ProducesResponseType(typeof(ApiResponse<EmployeeDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateManager([FromBody] CreateManagerDto dto, CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ApplyManagerScopeOnCreateAsync(dto, cancellationToken);
        if (scopeCheck != null) return scopeCheck;

        var result = await _employeeService.CreateManagerAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, ApiResponse<EmployeeDto>.Ok(result, "Manager created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Update Employee", Description = "Updates employee information by ID.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateEmployeeDto dto, CancellationToken cancellationToken = default)
    {
        var scopeResult = await ValidateManagerTargetAccessAsync(
            id,
            cancellationToken,
            (scope, target) =>
                !dto.DepartmentId.HasValue || dto.DepartmentId == target.DepartmentId || dto.DepartmentId == scope.DepartmentId);
        if (scopeResult != null) return scopeResult;

        var success = await _employeeService.UpdateEmployeeAsync(id, dto);
        if (!success)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Employee updated successfully."));
    }

    [HttpPut("{id}/promote")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Promote Employee", Description = "Promotes employee band level and optional department.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Promote(int id, [FromBody] PromoteEmployeeDto dto, CancellationToken cancellationToken = default)
    {
        var scopeResult = await ValidateManagerTargetAccessAsync(
            id,
            cancellationToken,
            (_, target) => !dto.Department.HasValue || dto.Department.Value == target.Department);
        if (scopeResult != null) return scopeResult;

        var success = await _employeeService.PromoteEmployeeAsync(id, dto);
        if (!success)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Employee promoted successfully."));
    }

    [HttpPut("{id}/status")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Update Employee Active Status", Description = "Updates active status for employee and revokes sessions when deactivated.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateEmployeeStatusDto dto, CancellationToken cancellationToken = default)
    {
        var scopeResult = await ValidateManagerTargetAccessAsync(id, cancellationToken);
        if (scopeResult != null) return scopeResult;

        var success = await _employeeService.UpdateEmployeeStatusAsync(id, dto);
        if (!success)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id, dto.IsActive }, "Employee status updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    [SwaggerOperation(Summary = "Delete Employee", Description = "Deletes an employee record and linked Identity user atomically.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var success = await _employeeService.DeleteEmployeeAsync(id);
        if (!success)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Employee deleted successfully."));
    }

    [HttpPost("import-excel")]
    [Authorize(Policy = AuthorizationPolicies.CanManageEmployees)]
    [SwaggerOperation(Summary = "Bulk Import Employees from Excel", Description = "Uploads an Excel file (.xlsx) to bulk create employees in a database transaction. Supports dry-run validation mode.")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ApiResponse<ExcelImportResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ImportExcel(IFormFile file, [FromQuery] bool dryRun = false, CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("Vui lòng chọn file Excel (.xlsx) để tải lên."));
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension != ".xlsx" && extension != ".xls")
        {
            return BadRequest(ApiResponse<object>.Fail("Chỉ chấp nhận định dạng file Excel (.xlsx, .xls)."));
        }

        AccessScope? callerScope = null;
        if (User.IsScopedManager())
        {
            callerScope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!callerScope.IsManagerScoped)
            {
                return Forbid();
            }
        }

        using var stream = file.OpenReadStream();
        var result = await _employeeService.ImportEmployeesFromExcelAsync(stream, dryRun, cancellationToken, callerScope);
        return Ok(ApiResponse<ExcelImportResultDto>.Ok(result, dryRun ? "Dry-run validation completed." : "Excel import completed."));
    }

    private async Task<IActionResult?> ApplyManagerScopeOnCreateAsync(CreateEmployeeBaseDto dto, CancellationToken cancellationToken)
    {
        if (!User.IsScopedManager())
        {
            return null;
        }

        var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
        if (!scope.IsManagerScoped)
        {
            return Forbid();
        }

        if (dto.DepartmentId.HasValue && dto.DepartmentId.Value != scope.DepartmentId)
        {
            return Forbid();
        }

        dto.DepartmentId ??= scope.DepartmentId;
        dto.DirectManagerId ??= scope.CallerEmployeeId;
        return null;
    }

    private async Task<IActionResult?> ValidateManagerTargetAccessAsync(
        int targetEmployeeId,
        CancellationToken cancellationToken,
        Func<AccessScope, Models.Employee, bool>? extraCheck = null)
    {
        if (!User.IsScopedManager())
        {
            return null;
        }

        var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
        if (!scope.IsManagerScoped)
        {
            return Forbid();
        }

        var target = await _unitOfWork.Employees.GetByIdAsync(targetEmployeeId, cancellationToken);
        if (target == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Employee with Id {targetEmployeeId} not found."));
        }

        if (!scope.CanAccessEmployee(target.Id, target.DepartmentId, target.DirectManagerId))
        {
            return Forbid();
        }

        if (extraCheck != null && !extraCheck(scope, target))
        {
            return Forbid();
        }

        return null;
    }
}
