using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;

namespace ManagerAttendance.Common;

public static class CacheInvalidationHelper
{
    public static async Task InvalidateDashboardKpiAsync(
        ICacheService? cacheService,
        IUnitOfWork unitOfWork,
        int? employeeId,
        int? departmentId,
        int? directManagerId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (cacheService == null)
        {
            return;
        }

        var keys = new HashSet<string>(StringComparer.Ordinal)
        {
            CacheKeys.DashboardKpi("org", date)
        };

        if (employeeId.HasValue)
        {
            keys.Add(CacheKeys.DashboardKpi($"emp:{employeeId.Value}", date));
            keys.Add(CacheKeys.DashboardKpi($"mgr:{employeeId.Value}:dept:{departmentId ?? 0}", date));
        }

        if (departmentId.HasValue)
        {
            keys.Add(CacheKeys.DashboardKpi($"dept:{departmentId.Value}", date));
            if (unitOfWork.Employees != null)
            {
                var deptManagers = await unitOfWork.Employees.FindAsync(
                    e => e is Manager && e.DepartmentId == departmentId.Value,
                    cancellationToken: cancellationToken);
                if (deptManagers != null)
                {
                    foreach (var mgr in deptManagers)
                    {
                        keys.Add(CacheKeys.DashboardKpi($"mgr:{mgr.Id}:dept:{departmentId.Value}", date));
                    }
                }
            }
        }

        if (directManagerId.HasValue)
        {
            keys.Add(CacheKeys.DashboardKpi($"mgr:{directManagerId.Value}:dept:{departmentId ?? 0}", date));
            keys.Add(CacheKeys.DashboardKpi($"mgr:{directManagerId.Value}:dept:0", date));
        }

        await cacheService.RemoveManyAsync(keys, cancellationToken);
    }
}
