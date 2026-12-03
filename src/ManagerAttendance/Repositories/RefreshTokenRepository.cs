using ManagerAttendance.Common;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance.Repositories;

public class RefreshTokenRepository : GenericRepository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Include(rt => rt.User).Where(rt => rt.Token == tokenHash);
        return trackChanges
            ? await query.FirstOrDefaultAsync(cancellationToken)
            : await query.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RefreshToken>> GetActiveTokensByUserIdAsync(string userId, bool trackChanges = false, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var query = _dbSet.Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > now);
        return trackChanges
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task RevokeAllUserTokensAsync(string userId, string? ipAddress, string reason, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var activeTokens = await _dbSet
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
            token.RevokedByIp = ipAddress;
            token.ReasonRevoked = reason;
        }
    }

    public async Task<int> DeleteExpiredOrRevokedTokensAsync(DateTime revokedBeforeUtc, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var cutoffRevoked = TimeZoneHelper.EnsureUtc(revokedBeforeUtc);

        var staleTokens = await _dbSet
            .Where(rt => rt.ExpiresAt <= now || (rt.RevokedAt != null && rt.RevokedAt <= cutoffRevoked))
            .ToListAsync(cancellationToken);

        if (staleTokens.Count == 0)
        {
            return 0;
        }

        _dbSet.RemoveRange(staleTokens);
        return staleTokens.Count;
    }
}
