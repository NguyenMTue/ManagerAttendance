using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class EmployeeRepository : GenericRepository<Employee>, IEmployeeRepository
{
    public EmployeeRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<Employee>> GetEmployeesWithDetailsAsync(bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(e => e.DepartmentEntity)
            .Include(e => e.Position)
            .Include(e => e.DirectManager)
            .OrderBy(e => e.Id);

        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Employee> Items, int TotalCount)> GetPagedEmployeesAsync(EmployeeQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _dbSet.AsNoTracking()
            .Include(e => e.DepartmentEntity)
            .Include(e => e.Position)
            .Include(e => e.DirectManager)
            .AsQueryable();

        if (queryParams.ScopedManagerId.HasValue)
        {
            var scopedMgrId = queryParams.ScopedManagerId.Value;
            if (queryParams.ScopedDepartmentId.HasValue)
            {
                var scopedDeptId = queryParams.ScopedDepartmentId.Value;
                query = query.Where(e =>
                    e.Id == scopedMgrId ||
                    e.DirectManagerId == scopedMgrId ||
                    e.DepartmentId == scopedDeptId);
            }
            else
            {
                query = query.Where(e =>
                    e.Id == scopedMgrId ||
                    e.DirectManagerId == scopedMgrId);
            }
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Search))
        {
            var search = queryParams.Search.Trim().ToLower();
            query = query.Where(e =>
                e.FirstName.ToLower().Contains(search) ||
                e.LastName.ToLower().Contains(search) ||
                e.Email.ToLower().Contains(search) ||
                (e.EmployeeCode != null && e.EmployeeCode.ToLower().Contains(search)));
        }

        if (queryParams.Department.HasValue)
        {
            var dept = queryParams.Department.Value;
            query = query.Where(e => e.Department == dept);
        }

        if (queryParams.DepartmentId.HasValue)
        {
            var deptId = queryParams.DepartmentId.Value;
            query = query.Where(e => e.DepartmentId == deptId);
        }

        if (queryParams.PositionId.HasValue)
        {
            var posId = queryParams.PositionId.Value;
            query = query.Where(e => e.PositionId == posId);
        }

        if (queryParams.Band.HasValue)
        {
            var band = queryParams.Band.Value;
            query = query.Where(e => e.Band == band);
        }

        if (queryParams.EmploymentStatus.HasValue)
        {
            var empStatus = queryParams.EmploymentStatus.Value;
            query = query.Where(e => e.EmploymentStatus == empStatus);
        }

        if (queryParams.IsActive.HasValue)
        {
            var isActive = queryParams.IsActive.Value;
            query = query.Where(e => e.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.EmployeeType))
        {
            var empType = queryParams.EmployeeType.Trim().ToLowerInvariant();
            query = empType switch
            {
                "developer" or "dev" => query.Where(e => e is Developer),
                "qa" => query.Where(e => e is QA),
                "manager" or "mgr" => query.Where(e => e is Manager),
                _ => query.Where(_ => false)
            };
        }

        var isDescending = string.Equals(queryParams.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
        var sortBy = queryParams.SortBy?.Trim().ToLowerInvariant() ?? "id";

        query = (sortBy, isDescending) switch
        {
            ("firstname", false) => query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            ("firstname", true) => query.OrderByDescending(e => e.FirstName).ThenByDescending(e => e.Id),
            ("lastname", false) => query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            ("lastname", true) => query.OrderByDescending(e => e.LastName).ThenByDescending(e => e.Id),
            ("email", false) => query.OrderBy(e => e.Email),
            ("email", true) => query.OrderByDescending(e => e.Email),
            ("employeecode", false) => query.OrderBy(e => e.EmployeeCode).ThenBy(e => e.Id),
            ("employeecode", true) => query.OrderByDescending(e => e.EmployeeCode).ThenByDescending(e => e.Id),
            ("department", false) => query.OrderBy(e => e.Department).ThenBy(e => e.Id),
            ("department", true) => query.OrderByDescending(e => e.Department).ThenByDescending(e => e.Id),
            ("band", false) => query.OrderBy(e => e.Band).ThenBy(e => e.Id),
            ("band", true) => query.OrderByDescending(e => e.Band).ThenByDescending(e => e.Id),
            ("createdat", false) => query.OrderBy(e => e.CreatedAt),
            ("createdat", true) => query.OrderByDescending(e => e.CreatedAt),
            ("isactive", false) => query.OrderBy(e => e.IsActive).ThenBy(e => e.Id),
            ("isactive", true) => query.OrderByDescending(e => e.IsActive).ThenByDescending(e => e.Id),
            (_, true) => query.OrderByDescending(e => e.Id),
            _ => query.OrderBy(e => e.Id)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<Employee?> GetEmployeeWithDetailsByIdAsync(int id, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(e => e.DepartmentEntity)
            .Include(e => e.Position)
            .Include(e => e.DirectManager);

        return trackChanges
            ? await query.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<Employee?> GetByUserIdAsync(string userId, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.AsQueryable();
        return trackChanges
            ? await query.FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);
    }

    public async Task<Employee?> GetByEmailAsync(string email, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var lowerEmail = email.ToLower();
        var query = _dbSet.AsQueryable();
        return trackChanges
            ? await query.FirstOrDefaultAsync(e => e.Email.ToLower() == lowerEmail, cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(e => e.Email.ToLower() == lowerEmail, cancellationToken);
    }

    public async Task<Employee?> GetByEmployeeCodeAsync(string employeeCode, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var lowerCode = employeeCode.Trim().ToLower();
        var query = _dbSet.AsQueryable();
        return trackChanges
            ? await query.FirstOrDefaultAsync(e => e.EmployeeCode != null && e.EmployeeCode.ToLower() == lowerCode, cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeCode != null && e.EmployeeCode.ToLower() == lowerCode, cancellationToken);
    }

    public async Task<IEnumerable<Employee>> GetByDepartmentAsync(DepartmentType department, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Where(e => e.Department == department);
        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<TDerived>> GetEmployeesByTypeAsync<TDerived>(bool trackChanges = false, CancellationToken cancellationToken = default) where TDerived : Employee
    {
        var query = _context.Set<TDerived>().AsQueryable();
        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }
}
