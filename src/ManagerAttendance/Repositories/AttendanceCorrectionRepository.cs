using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class AttendanceCorrectionRepository : GenericRepository<AttendanceCorrectionRequest>, IAttendanceCorrectionRepository
{
    public AttendanceCorrectionRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<AttendanceCorrectionRequest?> GetByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(c => c.Employee)
            .Include(c => c.Approver)
            .Include(c => c.AttendanceRecord)
            .Where(c => c.Id == id);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceCorrectionRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .Include(c => c.Employee)
            .Include(c => c.Approver)
            .Where(c => c.EmployeeId == employeeId)
            .OrderByDescending(c => c.TargetDate)
            .ThenByDescending(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<AttendanceCorrectionRequest> Items, int TotalCount)> GetPagedAsync(AttendanceCorrectionQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _dbSet.AsNoTracking()
            .Include(c => c.Employee)
            .Include(c => c.Approver)
            .AsQueryable();

        if (queryParams.ScopedManagerId.HasValue)
        {
            var scopedMgrId = queryParams.ScopedManagerId.Value;
            if (queryParams.ScopedDepartmentId.HasValue)
            {
                var scopedDeptId = queryParams.ScopedDepartmentId.Value;
                query = query.Where(c => c.Employee != null && (
                    c.EmployeeId == scopedMgrId ||
                    c.Employee.DirectManagerId == scopedMgrId ||
                    c.Employee.DepartmentId == scopedDeptId));
            }
            else
            {
                query = query.Where(c => c.Employee != null && (
                    c.EmployeeId == scopedMgrId ||
                    c.Employee.DirectManagerId == scopedMgrId));
            }
        }

        if (queryParams.EmployeeId.HasValue)
        {
            var empId = queryParams.EmployeeId.Value;
            query = query.Where(c => c.EmployeeId == empId);
        }

        if (queryParams.Status.HasValue)
        {
            var status = queryParams.Status.Value;
            query = query.Where(c => c.Status == status);
        }

        if (queryParams.CorrectionType.HasValue)
        {
            var correctionType = queryParams.CorrectionType.Value;
            query = query.Where(c => c.CorrectionType == correctionType);
        }

        if (queryParams.FromDate.HasValue)
        {
            var fromDate = queryParams.FromDate.Value;
            query = query.Where(c => c.TargetDate >= fromDate);
        }

        if (queryParams.ToDate.HasValue)
        {
            var toDate = queryParams.ToDate.Value;
            query = query.Where(c => c.TargetDate <= toDate);
        }

        query = query.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> HasPendingForDateAsync(int employeeId, DateOnly targetDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking()
            .AnyAsync(c => c.EmployeeId == employeeId
                        && c.TargetDate == targetDate
                        && c.Status == RequestStatus.Pending, cancellationToken);
    }
}
