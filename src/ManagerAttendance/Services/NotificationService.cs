using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Hubs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using Microsoft.AspNetCore.SignalR;

namespace ManagerAttendance.Services;

public class NotificationService : INotificationService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IHubContext<NotificationHub> hubContext,
        ILogger<NotificationService> logger)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<NotificationDto> NotifyUserAsync(
        string userId,
        string title,
        string message,
        string type,
        string? relatedEntity = null,
        int? relatedEntityId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("Recipient UserId is required.", nameof(userId));
        }

        var notification = new Notification
        {
            UserId = userId,
            Title = title.Trim(),
            Message = message.Trim(),
            Type = string.IsNullOrWhiteSpace(type) ? "Info" : type.Trim(),
            RelatedEntity = relatedEntity,
            RelatedEntityId = relatedEntityId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        await _unitOfWork.Notifications.AddAsync(notification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = _mapper.Map<NotificationDto>(notification);
        try
        {
            await _hubContext.Clients
                .Group(NotificationHub.UserGroup(userId))
                .SendAsync("ReceiveNotification", dto, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR push failed for user {UserId} notification {NotificationId}.", userId, notification.Id);
        }

        return dto;
    }

    public async Task BroadcastEmployeeCheckInAsync(
        AttendanceRecordDto record,
        string? directManagerUserId = null,
        CancellationToken cancellationToken = default,
        int? departmentId = null)
    {
        try
        {
            await _hubContext.Clients
                .Group(NotificationHub.ManagementGroup)
                .SendAsync("EmployeeCheckedIn", record, cancellationToken);

            if (departmentId.HasValue)
            {
                await _hubContext.Clients
                    .Group(NotificationHub.DepartmentManagementGroup(departmentId.Value))
                    .SendAsync("EmployeeCheckedIn", record, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR broadcast EmployeeCheckedIn failed for employee {EmployeeId}.", record.EmployeeId);
        }

        if (!string.IsNullOrWhiteSpace(directManagerUserId))
        {
            var vnArrival = TimeZoneHelper.GetVietnamTime(record.ArrivalTime);
            await NotifyUserAsync(
                directManagerUserId,
                "Nhân viên Check-in",
                $"{record.EmployeeName} đã Check-in lúc {vnArrival:HH:mm} ({record.Status}).",
                "EmployeeCheckedIn",
                "AttendanceRecord",
                record.Id,
                cancellationToken);
        }
    }

    public async Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(
        string userId,
        NotificationQueryParameters queryParams,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.Notifications.GetPagedByUserAsync(userId, queryParams, cancellationToken);

        return new PagedResult<NotificationDto>
        {
            Items = _mapper.Map<List<NotificationDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.Notifications.GetUnreadCountAsync(userId, cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(int notificationId, string userId, CancellationToken cancellationToken = default)
    {
        var notification = await _unitOfWork.Notifications.GetByIdAsync(notificationId, cancellationToken);
        if (notification == null)
        {
            return false;
        }

        if (!string.Equals(notification.UserId, userId, StringComparison.Ordinal))
        {
            throw new ForbiddenAccessException("You cannot modify another user's notification.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            _unitOfWork.Notifications.Update(notification);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<int> MarkAllAsReadAsync(string userId, CancellationToken cancellationToken = default)
    {
        var count = await _unitOfWork.Notifications.MarkAllAsReadAsync(userId, cancellationToken);
        if (count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return count;
    }
}
