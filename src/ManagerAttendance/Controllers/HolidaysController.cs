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
public class HolidaysController : ControllerBase
{
    private readonly IHolidayService _holidayService;

    public HolidaysController(IHolidayService holidayService)
    {
        _holidayService = holidayService;
    }

    [HttpGet]
    [Authorize]
    [SwaggerOperation(Summary = "Get Holidays", Description = "Lists all holidays or filters by year.")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<HolidayDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] int? year, CancellationToken cancellationToken)
    {
        var items = year.HasValue
            ? await _holidayService.GetByYearAsync(year.Value, cancellationToken)
            : await _holidayService.GetAllAsync(cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<HolidayDto>>.Ok(items, "Holidays retrieved successfully."));
    }

    [HttpGet("{id}")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Holiday by ID")]
    [ProducesResponseType(typeof(ApiResponse<HolidayDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var item = await _holidayService.GetByIdAsync(id, cancellationToken);
        if (item == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Holiday with Id {id} not found."));
        }

        return Ok(ApiResponse<HolidayDto>.Ok(item, "Holiday retrieved successfully."));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Create Holiday")]
    [ProducesResponseType(typeof(ApiResponse<HolidayDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateHolidayDto dto, CancellationToken cancellationToken)
    {
        var created = await _holidayService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse<HolidayDto>.Ok(created, "Holiday created successfully."));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Update Holiday")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateHolidayDto dto, CancellationToken cancellationToken)
    {
        var updated = await _holidayService.UpdateAsync(id, dto, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"Holiday with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Holiday updated successfully."));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Delete Holiday")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await _holidayService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return NotFound(ApiResponse<object>.Fail($"Holiday with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { id }, "Holiday deleted successfully."));
    }
}
