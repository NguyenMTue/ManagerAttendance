using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departmentService;

    public DepartmentsController(IDepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    [HttpGet]
    [Authorize]
    [SwaggerOperation(Summary = "Get All Departments", Description = "Lists departments along with assigned manager details.")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<DepartmentDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var items = await _departmentService.GetAllAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<DepartmentDto>>.Ok(items, "Departments retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Department by ID")]
    [ProducesResponseType(typeof(ApiResponse<DepartmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var item = await _departmentService.GetByIdAsync(id, cancellationToken);
        if (item == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Department with Id {id} not found."));
        }

        return Ok(ApiResponse<DepartmentDto>.Ok(item, "Department retrieved successfully."));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Department")]
    [ProducesResponseType(typeof(ApiResponse<DepartmentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateDepartmentDto dto, CancellationToken cancellationToken)
    {
        var created = await _departmentService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<DepartmentDto>.Ok(created, "Department created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Department")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateDepartmentDto dto, CancellationToken cancellationToken)
    {
        var updated = await _departmentService.UpdateAsync(id, dto, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"Department with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Department updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    [SwaggerOperation(Summary = "Delete Department")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _departmentService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"Department with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Department deleted successfully."));
    }
}
