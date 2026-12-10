using System.Security.Claims;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Common;

public static class ClaimsPrincipalExtensions
{
    public static bool IsOrgWideViewer(this ClaimsPrincipal user)
    {
        return user.IsInRole(AppRoles.Admin)
            || user.IsInRole(AppRoles.Director)
            || user.IsInRole(AppRoles.HR);
    }

    public static bool IsScopedManager(this ClaimsPrincipal user)
    {
        return user.IsInRole(AppRoles.Manager) && !user.IsOrgWideViewer();
    }

    public static bool IsPrivilegedViewer(this ClaimsPrincipal user)
    {
        return user.IsOrgWideViewer() || user.IsInRole(AppRoles.Manager);
    }

    public static async Task<AccessScope> ResolveAccessScopeAsync(
        this ClaimsPrincipal user,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken = default)
    {
        var employeeId = await user.ResolveEmployeeIdAsync(unitOfWork, cancellationToken);
        if (user.IsOrgWideViewer())
        {
            return AccessScope.OrgWide(employeeId);
        }

        if (user.IsInRole(AppRoles.Manager) && employeeId.HasValue && unitOfWork.Employees != null)
        {
            var managerEmployee = await unitOfWork.Employees.GetByIdAsync(employeeId.Value, cancellationToken);
            if (managerEmployee != null)
            {
                return AccessScope.ManagerScoped(managerEmployee.Id, managerEmployee.DepartmentId);
            }
        }

        return AccessScope.SelfOnly(employeeId);
    }

    public static async Task<bool> CanAccessTargetEmployeeAsync(
        this ClaimsPrincipal user,
        IUnitOfWork unitOfWork,
        int targetEmployeeId,
        CancellationToken cancellationToken = default)
    {
        if (user.IsOrgWideViewer())
        {
            return true;
        }

        if (user.IsScopedManager())
        {
            var scope = await user.ResolveAccessScopeAsync(unitOfWork, cancellationToken);
            if (!scope.IsManagerScoped)
            {
                return false;
            }

            if (targetEmployeeId == scope.CallerEmployeeId)
            {
                return true;
            }

            var target = await unitOfWork.Employees.GetByIdAsync(targetEmployeeId, cancellationToken);
            return target != null && scope.CanAccessEmployee(target.Id, target.DepartmentId, target.DirectManagerId);
        }

        var currentEmpId = await user.ResolveEmployeeIdAsync(unitOfWork, cancellationToken);
        return currentEmpId.HasValue && currentEmpId.Value == targetEmployeeId;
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
