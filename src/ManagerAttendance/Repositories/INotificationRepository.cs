using ManagerAttendance.DTOs;
using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<(IReadOnlyList<Notification> Items, int TotalCount)> GetPagedByUserAsync(
        string userId,
        NotificationQueryParameters queryParams,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string userId,
        string type,
        string? relatedEntity,
        int? relatedEntityId,
        CancellationToken cancellationToken = default);

    Task<int> MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default);
}
