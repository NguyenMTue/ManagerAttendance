using ManagerAttendance.Models;

namespace ManagerAttendance.Repositories;

public interface IRefreshTokenRepository : IGenericRepository<RefreshToken>
{
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RefreshToken>> GetActiveTokensByUserIdAsync(string userId, bool trackChanges = false, CancellationToken cancellationToken = default);
    Task RevokeAllUserTokensAsync(string userId, string? ipAddress, string reason, CancellationToken cancellationToken = default);
    Task<int> DeleteExpiredOrRevokedTokensAsync(DateTime revokedBeforeUtc, CancellationToken cancellationToken = default);
}
