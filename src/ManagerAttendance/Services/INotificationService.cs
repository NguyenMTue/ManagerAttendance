using ManagerAttendance.Common;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface INotificationService
{
    Task<NotificationDto> NotifyUserAsync(
        string userId,
        string title,
        string message,
        string type,
        string? relatedEntity = null,
        int? relatedEntityId = null,
        CancellationToken cancellationToken = default);

    Task BroadcastEmployeeCheckInAsync(
        AttendanceRecordDto record,
        string? directManagerUserId = null,
        CancellationToken cancellationToken = default,
        int? departmentId = null);

    Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(
        string userId,
        NotificationQueryParameters queryParams,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default);

    Task<bool> MarkAsReadAsync(int notificationId, string userId, CancellationToken cancellationToken = default);

    Task<int> MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default);
}
