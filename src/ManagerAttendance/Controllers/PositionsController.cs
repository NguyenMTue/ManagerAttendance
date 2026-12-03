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
public class PositionsController : ControllerBase
{
    private readonly IPositionService _positionService;

    public PositionsController(IPositionService positionService)
    {
        _positionService = positionService;
    }

    [HttpGet]
    [Authorize]
    [SwaggerOperation(Summary = "Get All Positions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<PositionDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var items = await _positionService.GetAllAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<PositionDto>>.Ok(items, "Positions retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Position by ID")]
    [ProducesResponseType(typeof(ApiResponse<PositionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var item = await _positionService.GetByIdAsync(id, cancellationToken);
        if (item == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Position with Id {id} not found."));
        }

        return Ok(ApiResponse<PositionDto>.Ok(item, "Position retrieved successfully."));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Position")]
    [ProducesResponseType(typeof(ApiResponse<PositionDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreatePositionDto dto, CancellationToken cancellationToken)
    {
        var created = await _positionService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<PositionDto>.Ok(created, "Position created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Position")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdatePositionDto dto, CancellationToken cancellationToken)
    {
        var updated = await _positionService.UpdateAsync(id, dto, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"Position with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Position updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    [SwaggerOperation(Summary = "Delete Position")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _positionService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"Position with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Position deleted successfully."));
    }
}
