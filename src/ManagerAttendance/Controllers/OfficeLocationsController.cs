using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/office-locations")]
[Produces("application/json")]
public class OfficeLocationsController : ControllerBase
{
    private readonly IOfficeLocationService _officeLocationService;

    public OfficeLocationsController(IOfficeLocationService officeLocationService)
    {
        _officeLocationService = officeLocationService;
    }

    [HttpGet]
    [Authorize]
    [SwaggerOperation(Summary = "Get Office Locations")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<OfficeLocationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var items = await _officeLocationService.GetAllAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<OfficeLocationDto>>.Ok(items, "Office locations retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Office Location by ID")]
    [ProducesResponseType(typeof(ApiResponse<OfficeLocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var item = await _officeLocationService.GetByIdAsync(id, cancellationToken);
        if (item == null)
        {
            return NotFound(ApiResponse<object>.Fail($"OfficeLocation with Id {id} not found."));
        }

        return Ok(ApiResponse<OfficeLocationDto>.Ok(item, "Office location retrieved successfully."));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Office Location")]
    [ProducesResponseType(typeof(ApiResponse<OfficeLocationDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateOfficeLocationDto dto, CancellationToken cancellationToken)
    {
        var created = await _officeLocationService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<OfficeLocationDto>.Ok(created, "Office location created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Office Location")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateOfficeLocationDto dto, CancellationToken cancellationToken)
    {
        var updated = await _officeLocationService.UpdateAsync(id, dto, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"OfficeLocation with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Office location updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Delete Office Location")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _officeLocationService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"OfficeLocation with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Office location deleted successfully."));
    }
}
