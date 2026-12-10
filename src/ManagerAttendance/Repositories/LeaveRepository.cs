using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class LeaveRepository : ILeaveRepository
{
    private readonly ApplicationDbContext _context;

    public LeaveRepository(ApplicationDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IReadOnlyList<LeaveType>> GetAllLeaveTypesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var query = _context.LeaveTypes.AsNoTracking().AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(lt => lt.IsActive);
        }

        return await query.OrderBy(lt => lt.Name).ToListAsync(cancellationToken);
    }

    public async Task<LeaveType?> GetLeaveTypeByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(lt => lt.Id == id, cancellationToken);
    }

    public async Task<LeaveType?> GetLeaveTypeByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var lower = code.Trim().ToLower();
        return await _context.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(lt => lt.Code.ToLower() == lower, cancellationToken);
    }

    public async Task AddLeaveTypeAsync(LeaveType leaveType, CancellationToken cancellationToken = default)
    {
        await _context.LeaveTypes.AddAsync(leaveType, cancellationToken);
    }

    public async Task<LeaveBalance?> GetBalanceAsync(int employeeId, int leaveTypeId, int year, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _context.LeaveBalances
            .Include(lb => lb.Employee)
            .Include(lb => lb.LeaveType)
            .Where(lb => lb.EmployeeId == employeeId && lb.LeaveTypeId == leaveTypeId && lb.Year == year);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<LeaveBalance?> GetBalanceForUpdateAsync(int employeeId, int leaveTypeId, int year, CancellationToken cancellationToken = default)
    {
        if (_context.Database.IsRelational())
        {
            var rows = await _context.LeaveBalances
                .FromSqlInterpolated($@"
                    SELECT * FROM ""LeaveBalances""
                    WHERE ""EmployeeId"" = {employeeId}
                      AND ""LeaveTypeId"" = {leaveTypeId}
                      AND ""Year"" = {year}
                    FOR UPDATE")
                .ToListAsync(cancellationToken);

            return rows.FirstOrDefault();
        }

        return await _context.LeaveBalances
            .FirstOrDefaultAsync(lb => lb.EmployeeId == employeeId && lb.LeaveTypeId == leaveTypeId && lb.Year == year, cancellationToken);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetBalancesByEmployeeAsync(int employeeId, int year, CancellationToken cancellationToken = default)
    {
        return await _context.LeaveBalances.AsNoTracking()
            .Include(lb => lb.Employee)
            .Include(lb => lb.LeaveType)
            .Where(lb => lb.EmployeeId == employeeId && lb.Year == year)
            .OrderBy(lb => lb.LeaveTypeId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetBalancesByYearAsync(int year, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _context.LeaveBalances.Where(lb => lb.Year == year);
        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task AddBalanceAsync(LeaveBalance balance, CancellationToken cancellationToken = default)
    {
        await _context.LeaveBalances.AddAsync(balance, cancellationToken);
    }

    public void UpdateBalance(LeaveBalance balance)
    {
        _context.LeaveBalances.Update(balance);
    }

    public async Task<LeaveRequest?> GetRequestByIdWithDetailsAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _context.LeaveRequests
            .Include(lr => lr.Employee)
            .Include(lr => lr.LeaveType)
            .Include(lr => lr.ManagerApprover)
            .Include(lr => lr.DirectorApprover)
            .Where(lr => lr.Id == id);

        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetRequestsByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await _context.LeaveRequests.AsNoTracking()
            .Include(lr => lr.Employee)
            .Include(lr => lr.LeaveType)
            .Include(lr => lr.ManagerApprover)
            .Include(lr => lr.DirectorApprover)
            .Where(lr => lr.EmployeeId == employeeId)
            .OrderByDescending(lr => lr.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedRequestsAsync(LeaveRequestQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _context.LeaveRequests.AsNoTracking()
            .Include(lr => lr.Employee)
            .Include(lr => lr.LeaveType)
            .Include(lr => lr.ManagerApprover)
            .Include(lr => lr.DirectorApprover)
            .AsQueryable();

        if (queryParams.ScopedManagerId.HasValue)
        {
            var scopedMgrId = queryParams.ScopedManagerId.Value;
            if (queryParams.ScopedDepartmentId.HasValue)
            {
                var scopedDeptId = queryParams.ScopedDepartmentId.Value;
                query = query.Where(lr => lr.Employee != null && (
                    lr.EmployeeId == scopedMgrId ||
                    lr.Employee.DirectManagerId == scopedMgrId ||
                    lr.Employee.DepartmentId == scopedDeptId));
            }
            else
            {
                query = query.Where(lr => lr.Employee != null && (
                    lr.EmployeeId == scopedMgrId ||
                    lr.Employee.DirectManagerId == scopedMgrId));
            }
        }

        if (queryParams.EmployeeId.HasValue)
        {
            var employeeId = queryParams.EmployeeId.Value;
            query = query.Where(lr => lr.EmployeeId == employeeId);
        }

        if (queryParams.Status.HasValue)
        {
            var status = queryParams.Status.Value;
            query = query.Where(lr => lr.Status == status);
        }

        if (queryParams.LeaveTypeId.HasValue)
        {
            var leaveTypeId = queryParams.LeaveTypeId.Value;
            query = query.Where(lr => lr.LeaveTypeId == leaveTypeId);
        }

        if (queryParams.FromDate.HasValue)
        {
            var fromDate = queryParams.FromDate.Value;
            query = query.Where(lr => lr.EndDate >= fromDate);
        }

        if (queryParams.ToDate.HasValue)
        {
            var toDate = queryParams.ToDate.Value;
            query = query.Where(lr => lr.StartDate <= toDate);
        }

        query = query.OrderByDescending(lr => lr.CreatedAt).ThenByDescending(lr => lr.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> HasOverlappingRequestAsync(
        int employeeId,
        DateOnly startDate,
        DateOnly endDate,
        int? excludeRequestId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.LeaveRequests.AsNoTracking()
            .AnyAsync(lr => lr.EmployeeId == employeeId
                         && (!excludeRequestId.HasValue || lr.Id != excludeRequestId.Value)
                         && (lr.Status == RequestStatus.Pending
                             || lr.Status == RequestStatus.PendingExecutive
                             || lr.Status == RequestStatus.Approved)
                         && lr.StartDate <= endDate
                         && lr.EndDate >= startDate, cancellationToken);
    }

    public async Task<bool> HasOverlappingSessionRequestAsync(
        int employeeId,
        DateOnly startDate,
        DateOnly endDate,
        LeaveSession session,
        int? excludeRequestId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.LeaveRequests.AsNoTracking()
            .AnyAsync(lr => lr.EmployeeId == employeeId
                         && (!excludeRequestId.HasValue || lr.Id != excludeRequestId.Value)
                         && (lr.Status == RequestStatus.Pending
                             || lr.Status == RequestStatus.PendingExecutive
                             || lr.Status == RequestStatus.Approved)
                         && lr.StartDate <= endDate
                         && lr.EndDate >= startDate
                         && (session == LeaveSession.FullDay
                             || lr.Session == LeaveSession.FullDay
                             || lr.Session == session), cancellationToken);
    }

    public async Task<HashSet<int>> GetApprovedLeaveEmployeeIdsForDateAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var ids = await _context.LeaveRequests.AsNoTracking()
            .Where(lr => lr.Status == RequestStatus.Approved && lr.StartDate <= date && lr.EndDate >= date)
            .Select(lr => lr.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public async Task AddRequestAsync(LeaveRequest request, CancellationToken cancellationToken = default)
    {
        await _context.LeaveRequests.AddAsync(request, cancellationToken);
    }

    public void UpdateRequest(LeaveRequest request)
    {
        _context.LeaveRequests.Update(request);
    }
}
