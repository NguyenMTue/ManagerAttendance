namespace ManagerAttendance.Common;

public sealed record AccessScope(
    bool IsOrgWide,
    bool IsManagerScoped,
    int? CallerEmployeeId,
    int? DepartmentId)
{
    public static AccessScope OrgWide(int? callerEmployeeId = null) =>
        new(IsOrgWide: true, IsManagerScoped: false, CallerEmployeeId: callerEmployeeId, DepartmentId: null);

    public static AccessScope ManagerScoped(int managerEmployeeId, int? departmentId) =>
        new(IsOrgWide: false, IsManagerScoped: true, CallerEmployeeId: managerEmployeeId, DepartmentId: departmentId);

    public static AccessScope SelfOnly(int? employeeId) =>
        new(IsOrgWide: false, IsManagerScoped: false, CallerEmployeeId: employeeId, DepartmentId: null);

    public bool CanAccessEmployee(int targetEmployeeId, int? targetDepartmentId, int? targetDirectManagerId)
    {
        if (IsOrgWide)
        {
            return true;
        }

        if (!CallerEmployeeId.HasValue)
        {
            return false;
        }

        if (targetEmployeeId == CallerEmployeeId.Value)
        {
            return true;
        }

        if (!IsManagerScoped)
        {
            return false;
        }

        if (targetDirectManagerId == CallerEmployeeId.Value)
        {
            return true;
        }

        return DepartmentId.HasValue && targetDepartmentId == DepartmentId.Value;
    }
}
