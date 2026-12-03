using System.Security.Claims;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet("my")]
    [SwaggerOperation(Summary = "Get My Notifications (Paged)")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<NotificationDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyNotifications(
        [FromQuery] NotificationQueryParameters queryParams,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User identifier claim is missing."));
        }

        var result = await _notificationService.GetMyNotificationsAsync(userId, queryParams, cancellationToken);
        return Ok(ApiResponse<PagedResult<NotificationDto>>.Ok(result, "Notifications retrieved successfully."));
    }

    [HttpGet("unread-count")]
    [SwaggerOperation(Summary = "Get My Unread Notification Count")]
    [ProducesResponseType(typeof(ApiResponse<UnreadNotificationCountDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User identifier claim is missing."));
        }

        var count = await _notificationService.GetUnreadCountAsync(userId, cancellationToken);
        return Ok(ApiResponse<UnreadNotificationCountDto>.Ok(
            new UnreadNotificationCountDto { UnreadCount = count },
            "Unread notification count retrieved successfully."));
    }

    [HttpPut("{id:int}/read")]
    [SwaggerOperation(Summary = "Mark Notification as Read")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User identifier claim is missing."));
        }

        var updated = await _notificationService.MarkAsReadAsync(id, userId, cancellationToken);
        if (!updated)
        {
            return NotFound(ApiResponse<object>.Fail($"Notification with Id {id} not found."));
        }

        return Ok(ApiResponse<object>.Ok(new { notificationId = id }, "Notification marked as read."));
    }

    [HttpPut("read-all")]
    [SwaggerOperation(Summary = "Mark All My Notifications as Read")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User identifier claim is missing."));
        }

        var markedCount = await _notificationService.MarkAllAsReadAsync(userId, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { markedCount }, "All notifications marked as read."));
    }
}
