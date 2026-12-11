using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class AttendanceRepository : GenericRepository<AttendanceRecord>, IAttendanceRepository
{
    public AttendanceRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<AttendanceRecord>> GetAttendanceByEmployeeIdAsync(int employeeId, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.EmployeeId == employeeId)
            .OrderByDescending(a => a.ArrivalTime);

        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<AttendanceRecord>> GetAttendanceByDateRangeAsync(DateTime startDate, DateTime endDate, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var startUtc = TimeZoneHelper.EnsureUtc(startDate);
        var endUtc = TimeZoneHelper.EnsureUtc(endDate);
        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.ArrivalTime >= startUtc && a.ArrivalTime <= endUtc)
            .OrderByDescending(a => a.ArrivalTime);

        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<AttendanceRecord?> GetByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.Id == id);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AttendanceRecord?> GetTodayAttendanceByEmployeeIdAsync(int employeeId, bool trackChanges = true, CancellationToken cancellationToken = default)
    {
        var todayStartUtc = TimeZoneHelper.GetTodayStartUtcInVietnam();
        var todayEndUtc = todayStartUtc.AddDays(1);
        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.EmployeeId == employeeId && a.ArrivalTime >= todayStartUtc && a.ArrivalTime < todayEndUtc);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AttendanceRecord?> GetOpenOvernightAttendanceForEmployeeAsync(int employeeId, DateTime referenceUtc, bool trackChanges = true, CancellationToken cancellationToken = default)
    {
        var refUtc = TimeZoneHelper.EnsureUtc(referenceUtc);
        var vnRef = TimeZoneHelper.GetVietnamTime(refUtc);
        var (todayStartUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(vnRef);
        var windowStartUtc = refUtc.AddHours(-20);

        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.EmployeeId == employeeId
                        && a.DepartureTime == null
                        && a.Status != AttendanceStatus.Absent
                        && a.WorkShift != null
                        && a.WorkShift.IsOvernight
                        && a.ArrivalTime >= windowStartUtc
                        && a.ArrivalTime < todayStartUtc)
            .OrderByDescending(a => a.ArrivalTime);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IEnumerable<AttendanceRecord>> GetAttendanceWithEmployeeDetailsAsync(DateTime? date = null, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .AsQueryable();

        if (date.HasValue)
        {
            var (startUtc, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(date.Value);
            query = query.Where(a => a.ArrivalTime >= startUtc && a.ArrivalTime < endUtc);
        }

        query = query.OrderByDescending(a => a.ArrivalTime);

        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<AttendanceRecord> Items, int TotalCount)> GetPagedAttendanceAsync(AttendanceQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _dbSet.AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .AsQueryable();

        if (queryParams.ScopedManagerId.HasValue)
        {
            var scopedMgrId = queryParams.ScopedManagerId.Value;
            if (queryParams.ScopedDepartmentId.HasValue)
            {
                var scopedDeptId = queryParams.ScopedDepartmentId.Value;
                query = query.Where(a => a.Employee != null && (
                    a.EmployeeId == scopedMgrId ||
                    a.Employee.DirectManagerId == scopedMgrId ||
                    a.Employee.DepartmentId == scopedDeptId));
            }
            else
            {
                query = query.Where(a => a.Employee != null && (
                    a.EmployeeId == scopedMgrId ||
                    a.Employee.DirectManagerId == scopedMgrId));
            }
        }

        if (queryParams.EmployeeId.HasValue)
        {
            var employeeId = queryParams.EmployeeId.Value;
            query = query.Where(a => a.EmployeeId == employeeId);
        }

        if (queryParams.Status.HasValue)
        {
            var status = queryParams.Status.Value;
            query = query.Where(a => a.Status == status);
        }

        if (queryParams.FromDate.HasValue)
        {
            var (startUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(queryParams.FromDate.Value);
            query = query.Where(a => a.ArrivalTime >= startUtc);
        }

        if (queryParams.ToDate.HasValue)
        {
            var (_, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(queryParams.ToDate.Value);
            query = query.Where(a => a.ArrivalTime < endUtc);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Search))
        {
            var search = queryParams.Search.Trim().ToLower();
            query = query.Where(a =>
                (a.Employee != null && (
                    a.Employee.FirstName.ToLower().Contains(search) ||
                    a.Employee.LastName.ToLower().Contains(search) ||
                    a.Employee.Email.ToLower().Contains(search))) ||
                (a.Notes != null && a.Notes.ToLower().Contains(search)));
        }

        var isAscending = string.Equals(queryParams.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        var sortBy = queryParams.SortBy?.Trim().ToLowerInvariant() ?? "arrivaltime";

        query = (sortBy, isAscending) switch
        {
            ("id", true) => query.OrderBy(a => a.Id),
            ("id", false) => query.OrderByDescending(a => a.Id),
            ("departuretime", true) => query.OrderBy(a => a.DepartureTime).ThenBy(a => a.Id),
            ("departuretime", false) => query.OrderByDescending(a => a.DepartureTime).ThenByDescending(a => a.Id),
            ("status", true) => query.OrderBy(a => a.Status).ThenBy(a => a.Id),
            ("status", false) => query.OrderByDescending(a => a.Status).ThenByDescending(a => a.Id),
            ("employeename", true) => query.OrderBy(a => a.Employee != null ? a.Employee.FirstName : string.Empty).ThenBy(a => a.Employee != null ? a.Employee.LastName : string.Empty),
            ("employeename", false) => query.OrderByDescending(a => a.Employee != null ? a.Employee.FirstName : string.Empty).ThenByDescending(a => a.Employee != null ? a.Employee.LastName : string.Empty),
            ("createdat", true) => query.OrderBy(a => a.CreatedAt),
            ("createdat", false) => query.OrderByDescending(a => a.CreatedAt),
            (_, true) => query.OrderBy(a => a.ArrivalTime).ThenBy(a => a.Id),
            _ => query.OrderByDescending(a => a.ArrivalTime).ThenByDescending(a => a.Id)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<HashSet<int>> GetEmployeeIdsWithAttendanceOnDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var (startUtc, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(date.ToDateTime(TimeOnly.MinValue));
        var ids = await _dbSet.AsNoTracking()
            .Where(a => a.ArrivalTime >= startUtc && a.ArrivalTime < endUtc)
            .Select(a => a.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetUncheckedOutRecordsForDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var (startUtc, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(date.ToDateTime(TimeOnly.MinValue));
        return await _dbSet.AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.ArrivalTime >= startUtc
                        && a.ArrivalTime < endUtc
                        && a.DepartureTime == null
                        && a.Status != AttendanceStatus.Absent)
            .OrderBy(a => a.EmployeeId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetRecordsForPeriodAsync(
        DateOnly fromDate,
        DateOnly toDate,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var (startUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(fromDate.ToDateTime(TimeOnly.MinValue));
        var (_, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(toDate.ToDateTime(TimeOnly.MinValue));

        var query = _dbSet.AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.WorkShift)
            .Where(a => a.ArrivalTime >= startUtc && a.ArrivalTime < endUtc);

        if (employeeId.HasValue)
        {
            var id = employeeId.Value;
            query = query.Where(a => a.EmployeeId == id);
        }

        if (departmentId.HasValue)
        {
            var deptId = departmentId.Value;
            query = query.Where(a => a.Employee != null && a.Employee.DepartmentId == deptId);
        }

        return await query
            .OrderBy(a => a.EmployeeId)
            .ThenBy(a => a.ArrivalTime)
            .ToListAsync(cancellationToken);
    }
}
