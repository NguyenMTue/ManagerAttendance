using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class OvertimeRepository : GenericRepository<OvertimeRequest>, IOvertimeRepository
{
    public OvertimeRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<OvertimeRequest?> GetByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(ot => ot.Employee)
            .Include(ot => ot.Approver)
            .Where(ot => ot.Id == id);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OvertimeRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Include(ot => ot.Employee)
            .Include(ot => ot.Approver)
            .Where(ot => ot.EmployeeId == employeeId)
            .OrderByDescending(ot => ot.WorkDate)
            .ThenByDescending(ot => ot.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<OvertimeRequest> Items, int TotalCount)> GetPagedAsync(OvertimeQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _dbSet.AsNoTracking()
            .Include(ot => ot.Employee)
            .Include(ot => ot.Approver)
            .AsQueryable();

        if (queryParams.ScopedManagerId.HasValue)
        {
            var scopedMgrId = queryParams.ScopedManagerId.Value;
            if (queryParams.ScopedDepartmentId.HasValue)
            {
                var scopedDeptId = queryParams.ScopedDepartmentId.Value;
                query = query.Where(ot => ot.Employee != null && (
                    ot.EmployeeId == scopedMgrId ||
                    ot.Employee.DirectManagerId == scopedMgrId ||
                    ot.Employee.DepartmentId == scopedDeptId));
            }
            else
            {
                query = query.Where(ot => ot.Employee != null && (
                    ot.EmployeeId == scopedMgrId ||
                    ot.Employee.DirectManagerId == scopedMgrId));
            }
        }

        if (queryParams.EmployeeId.HasValue)
        {
            var employeeId = queryParams.EmployeeId.Value;
            query = query.Where(ot => ot.EmployeeId == employeeId);
        }

        if (queryParams.Status.HasValue)
        {
            var status = queryParams.Status.Value;
            query = query.Where(ot => ot.Status == status);
        }

        if (queryParams.FromDate.HasValue)
        {
            var fromDate = queryParams.FromDate.Value;
            query = query.Where(ot => ot.WorkDate >= fromDate);
        }

        if (queryParams.ToDate.HasValue)
        {
            var toDate = queryParams.ToDate.Value;
            query = query.Where(ot => ot.WorkDate <= toDate);
        }

        query = query.OrderByDescending(ot => ot.WorkDate).ThenByDescending(ot => ot.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> HasOverlappingRequestAsync(
        int employeeId,
        DateOnly workDate,
        TimeOnly startTime,
        TimeOnly endTime,
        int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .AnyAsync(ot => ot.EmployeeId == employeeId
                         && ot.WorkDate == workDate
                         && (!excludeId.HasValue || ot.Id != excludeId.Value)
                         && (ot.Status == RequestStatus.Pending
                             || ot.Status == RequestStatus.PendingExecutive
                             || ot.Status == RequestStatus.Approved)
                         && ot.StartTime < endTime
                         && ot.EndTime > startTime, cancellationToken);
    }

    public async Task<OvertimeRequest?> GetApprovedOvertimeForDateAsync(int employeeId, DateOnly workDate, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Where(ot => ot.EmployeeId == employeeId && ot.WorkDate == workDate && ot.Status == RequestStatus.Approved)
            .OrderByDescending(ot => ot.EndTime);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }
}
