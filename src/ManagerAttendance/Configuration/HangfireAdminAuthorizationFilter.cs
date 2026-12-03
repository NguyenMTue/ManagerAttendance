using Hangfire.Dashboard;
using ManagerAttendance.Common;

namespace ManagerAttendance.Configuration;

public class HangfireAdminAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole(AppRoles.Admin);
    }
}
