using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ManagerAttendance.Interceptors;

/// <summary>
/// EF Core SaveChangesInterceptor that writes structured AuditLog rows (including PostgreSQL jsonb
/// OldValues / NewValues diffs) for Create, Update, Approve, Reject, Cancel, and Delete actions
/// on core HRMS entities.
/// </summary>
public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private static readonly AsyncLocal<bool> IsSavingAuditLogs = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly HashSet<string> SensitivePropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "PasswordHash",
        "SecurityStamp",
        "ConcurrencyStamp",
        "Token"
    };

    private readonly ConditionalWeakTable<DbContext, List<PendingAuditEntry>> _pendingEntries = new();
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditSaveChangesInterceptor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CollectAuditEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CollectAuditEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        PersistDeferredAuditEntries(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await PersistDeferredAuditEntriesAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context != null)
        {
            _pendingEntries.Remove(eventData.Context);
        }
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Context != null)
        {
            _pendingEntries.Remove(eventData.Context);
        }
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void CollectAuditEntries(DbContext? context)
    {
        if (context == null || IsSavingAuditLogs.Value)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();

        var (userId, userEmail, ipAddress) = ResolveActorContext();
        var now = DateTime.UtcNow;

        var immediateLogs = new List<AuditLog>();
        var deferredEntries = new List<PendingAuditEntry>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (!ShouldAuditEntity(entry))
            {
                continue;
            }

            var (action, oldValues, newValues) = ExtractAuditDiff(entry);
            if (action == null)
            {
                continue;
            }

            var auditLog = new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityName = entry.Entity is Employee ? nameof(Employee) : entry.Metadata.ClrType.Name,
                EntityId = ResolvePrimaryKeyString(entry),
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues, JsonOptions) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues, JsonOptions) : null,
                IpAddress = ipAddress,
                Timestamp = now
            };

            if (HasTemporaryKey(entry))
            {
                deferredEntries.Add(new PendingAuditEntry(entry, auditLog));
            }
            else
            {
                immediateLogs.Add(auditLog);
            }
        }

        if (immediateLogs.Count > 0)
        {
            IsSavingAuditLogs.Value = true;
            try
            {
                context.Set<AuditLog>().AddRange(immediateLogs);
            }
            finally
            {
                IsSavingAuditLogs.Value = false;
            }
        }

        if (deferredEntries.Count > 0)
        {
            _pendingEntries.AddOrUpdate(context, deferredEntries);
        }
        else
        {
            _pendingEntries.Remove(context);
        }
    }

    private void PersistDeferredAuditEntries(DbContext? context)
    {
        var logsToSave = PopDeferredLogs(context);
        if (context == null || logsToSave.Count == 0)
        {
            return;
        }

        IsSavingAuditLogs.Value = true;
        try
        {
            context.Set<AuditLog>().AddRange(logsToSave);
            context.SaveChanges();
        }
        finally
        {
            IsSavingAuditLogs.Value = false;
        }
    }

    private async Task PersistDeferredAuditEntriesAsync(DbContext? context, CancellationToken cancellationToken)
    {
        var logsToSave = PopDeferredLogs(context);
        if (context == null || logsToSave.Count == 0)
        {
            return;
        }

        IsSavingAuditLogs.Value = true;
        try
        {
            context.Set<AuditLog>().AddRange(logsToSave);
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            IsSavingAuditLogs.Value = false;
        }
    }

    private List<AuditLog> PopDeferredLogs(DbContext? context)
    {
        if (context == null || IsSavingAuditLogs.Value)
        {
            return [];
        }

        if (!_pendingEntries.TryGetValue(context, out var pending))
        {
            return [];
        }

        _pendingEntries.Remove(context);
        var logs = new List<AuditLog>(pending.Count);

        foreach (var item in pending)
        {
            item.AuditLog.EntityId = ResolvePrimaryKeyString(item.Entry);
            logs.Add(item.AuditLog);
        }

        return logs;
    }

    private (string? UserId, string? UserEmail, string? IpAddress) ResolveActorContext()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext == null)
        {
            return (null, "system@attendance.local", null);
        }

        var user = httpContext.User;
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var userEmail = user?.FindFirstValue(ClaimTypes.Email);

        string? ipAddress = null;
        var forwardedFor = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            ipAddress = forwardedFor
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            ipAddress = httpContext.Connection.RemoteIpAddress?.ToString();
        }

        if (!string.IsNullOrWhiteSpace(ipAddress) && ipAddress.Length > 64)
        {
            ipAddress = ipAddress[..64];
        }

        return (userId, userEmail, ipAddress);
    }

    private static bool ShouldAuditEntity(EntityEntry entry)
    {
        if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            return false;
        }

        return entry.Entity is Employee
            or AttendanceRecord
            or Department
            or Position
            or WorkShift
            or EmployeeSchedule
            or LeaveType
            or LeaveBalance
            or LeaveRequest
            or OvertimeRequest
            or Holiday
            or AttendanceCorrectionRequest
            or OfficeLocation;
    }

    private static (string? Action, Dictionary<string, object?> OldValues, Dictionary<string, object?> NewValues) ExtractAuditDiff(EntityEntry entry)
    {
        var oldValues = new Dictionary<string, object?>();
        var newValues = new Dictionary<string, object?>();

        if (entry.State == EntityState.Added)
        {
            foreach (var prop in entry.Properties)
            {
                if (prop.IsTemporary || SensitivePropertyNames.Contains(prop.Metadata.Name))
                {
                    continue;
                }

                newValues[prop.Metadata.Name] = prop.CurrentValue;
            }

            return ("Create", oldValues, newValues);
        }

        if (entry.State == EntityState.Deleted)
        {
            foreach (var prop in entry.Properties)
            {
                if (SensitivePropertyNames.Contains(prop.Metadata.Name))
                {
                    continue;
                }

                oldValues[prop.Metadata.Name] = prop.OriginalValue;
            }

            return ("Delete", oldValues, newValues);
        }

        if (entry.State == EntityState.Modified)
        {
            string? resolvedWorkflowAction = null;

            foreach (var prop in entry.Properties)
            {
                if (!prop.IsModified || SensitivePropertyNames.Contains(prop.Metadata.Name))
                {
                    continue;
                }

                if (Equals(prop.OriginalValue, prop.CurrentValue))
                {
                    continue;
                }

                oldValues[prop.Metadata.Name] = prop.OriginalValue;
                newValues[prop.Metadata.Name] = prop.CurrentValue;

                if (prop.Metadata.Name == "Status" && entry.Entity is LeaveRequest or OvertimeRequest or AttendanceCorrectionRequest)
                {
                    resolvedWorkflowAction = prop.CurrentValue switch
                    {
                        RequestStatus.Approved or RequestStatus.PendingExecutive => "Approve",
                        RequestStatus.Rejected => "Reject",
                        RequestStatus.Cancelled => "Cancel",
                        _ => resolvedWorkflowAction
                    };
                }
            }

            if (oldValues.Count == 0 && newValues.Count == 0)
            {
                return (null, oldValues, newValues);
            }

            return (resolvedWorkflowAction ?? "Update", oldValues, newValues);
        }

        return (null, oldValues, newValues);
    }

    private static bool HasTemporaryKey(EntityEntry entry) =>
        entry.Properties.Any(p => p.Metadata.IsPrimaryKey() && p.IsTemporary);

    private static string ResolvePrimaryKeyString(EntityEntry entry)
    {
        var pkValues = entry.Properties
            .Where(p => p.Metadata.IsPrimaryKey())
            .Select(p => p.CurrentValue?.ToString() ?? string.Empty)
            .ToArray();

        return pkValues.Length == 0 ? string.Empty : string.Join(":", pkValues);
    }

    private sealed record PendingAuditEntry(EntityEntry Entry, AuditLog AuditLog);
}
