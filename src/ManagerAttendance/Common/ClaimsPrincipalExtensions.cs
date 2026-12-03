using System.Security.Claims;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Common;

public static class ClaimsPrincipalExtensions
{
    public static bool IsPrivilegedViewer(this ClaimsPrincipal user)
    {
        return user.IsInRole(AppRoles.Admin)
            || user.IsInRole(AppRoles.Director)
            || user.IsInRole(AppRoles.HR)
            || user.IsInRole(AppRoles.Manager);
    }

    public static async Task<int?> ResolveEmployeeIdAsync(
        this ClaimsPrincipal user,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken = default)
    {
        var employeeIdClaim = user.FindFirst("EmployeeId")?.Value;
        if (!string.IsNullOrEmpty(employeeIdClaim) && int.TryParse(employeeIdClaim, out int empId))
        {
            return empId;
        }

        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            var emp = await unitOfWork.Employees.GetByUserIdAsync(userId, cancellationToken: cancellationToken);
            if (emp != null) return emp.Id;
        }

        var email = user.FindFirst(ClaimTypes.Email)?.Value;
        if (!string.IsNullOrEmpty(email))
        {
            var emp = await unitOfWork.Employees.GetByEmailAsync(email, cancellationToken: cancellationToken);
            if (emp != null) return emp.Id;
        }

        return null;
    }
}
