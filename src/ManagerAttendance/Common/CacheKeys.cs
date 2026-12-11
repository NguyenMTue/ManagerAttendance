namespace ManagerAttendance.Common;

public static class CacheKeys
{
    public static string DepartmentsAll(bool includeInactive) =>
        $"hrms:departments:all:{includeInactive.ToString().ToLowerInvariant()}";

    public static string WorkShiftsAll(bool includeInactive) =>
        $"hrms:workshifts:all:{includeInactive.ToString().ToLowerInvariant()}";

    public static string OfficeLocationsAll(bool includeInactive) =>
        $"hrms:officelocations:all:{includeInactive.ToString().ToLowerInvariant()}";

    public const string HolidaysAll = "hrms:holidays:all";

    public static string HolidaysByYear(int year) =>
        $"hrms:holidays:year:{year}";

    public static string DashboardKpi(string scopeKey, DateOnly date) =>
        $"hrms:dashboard:kpi:{scopeKey}:{date:yyyy-MM-dd}";

    public static string CheckInLock(int employeeId, DateOnly date) =>
        $"lock:attendance:checkin:{employeeId}:{date:yyyy-MM-dd}";

    public static string CheckOutLock(int employeeId, DateOnly date) =>
        $"lock:attendance:checkout:{employeeId}:{date:yyyy-MM-dd}";

    public static string LeaveApproveLock(int requestId) =>
        $"lock:leave:approve:{requestId}";

    public static string OvertimeApproveLock(int requestId) =>
        $"lock:overtime:approve:{requestId}";

    public static string CorrectionApproveLock(int requestId) =>
        $"lock:attendance:correction:{requestId}";
}
