using System.Security.Claims;
using ManagerAttendance.Common;
using ManagerAttendance.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ManagerAttendance.Hubs;

[Authorize]
public class NotificationHub : Hub
{
    public const string ManagementGroup = "group:management";

    public static string UserGroup(string userId) => $"user:{userId}";

    public static string DepartmentManagementGroup(int departmentId) => $"group:dept-management:{departmentId}";

    private readonly IUnitOfWork _unitOfWork;

    public NotificationHub(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        }

        if (Context.User != null)
        {
            if (Context.User.IsOrgWideViewer())
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, ManagementGroup);
            }
            else if (Context.User.IsInRole(AppRoles.Manager))
            {
                var managerEmpId = await Context.User.ResolveEmployeeIdAsync(_unitOfWork);
                if (managerEmpId.HasValue)
                {
                    var managerEmp = await _unitOfWork.Employees.GetByIdAsync(managerEmpId.Value);
                    if (managerEmp?.DepartmentId != null)
                    {
                        await Groups.AddToGroupAsync(
                            Context.ConnectionId,
                            DepartmentManagementGroup(managerEmp.DepartmentId.Value));
                    }
                }
            }
        }

        await base.OnConnectedAsync();
    }
}
