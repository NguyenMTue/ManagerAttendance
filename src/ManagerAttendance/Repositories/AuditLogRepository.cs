using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class AuditLogRepository : IAuditLogRepository
{
    private readonly ApplicationDbContext _context;

    public AuditLogRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetPagedAsync(
        AuditLogQueryParameters queryParams,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);

        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(queryParams.EntityName))
        {
            var entity = queryParams.EntityName.Trim().ToLower();
            query = query.Where(a => a.EntityName.ToLower() == entity);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Action))
        {
            var action = queryParams.Action.Trim().ToLower();
            query = query.Where(a => a.Action.ToLower() == action);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.UserEmail))
        {
            var email = queryParams.UserEmail.Trim().ToLower();
            query = query.Where(a => a.UserEmail != null && a.UserEmail.ToLower().Contains(email));
        }

        if (queryParams.FromDate.HasValue)
        {
            var (startUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(queryParams.FromDate.Value);
            query = query.Where(a => a.Timestamp >= startUtc);
        }

        if (queryParams.ToDate.HasValue)
        {
            var (_, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(queryParams.ToDate.Value);
            query = query.Where(a => a.Timestamp < endUtc);
        }

        if (!string.IsNullOrWhiteSpace(queryParams.Search))
        {
            var search = queryParams.Search.Trim().ToLower();
            query = query.Where(a =>
                a.EntityName.ToLower().Contains(search) ||
                a.EntityId.ToLower().Contains(search) ||
                a.Action.ToLower().Contains(search) ||
                (a.UserEmail != null && a.UserEmail.ToLower().Contains(search)) ||
                (a.IpAddress != null && a.IpAddress.ToLower().Contains(search)));
        }

        query = query.OrderByDescending(a => a.Timestamp).ThenByDescending(a => a.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
