using System.Security.Claims;
using ManagerAttendance.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ManagerAttendance.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    public const string ManagementGroup = "group:management";

    public static string UserGroup(string userId) => $"user:{userId}";

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        }

        if (Context.User != null &&
            (Context.User.IsInRole(AppRoles.Admin) ||
             Context.User.IsInRole(AppRoles.Director) ||
             Context.User.IsInRole(AppRoles.HR) ||
             Context.User.IsInRole(AppRoles.Manager)))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, ManagementGroup);
        }

        await base.OnConnectedAsync();
    }
}
