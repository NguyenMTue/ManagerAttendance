using ManagerAttendance.Repositories;

namespace ManagerAttendance.BackgroundJobs;

/// <summary>
/// Recurring background job that purges expired or long-revoked RefreshTokens from the database.
/// </summary>
public class TokenCleanupJob
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TokenCleanupJob> _logger;

    public TokenCleanupJob(IUnitOfWork unitOfWork, ILogger<TokenCleanupJob> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<int> CleanupExpiredRefreshTokensAsync(CancellationToken cancellationToken = default)
    {
        var cutoffRevoked = DateTime.UtcNow.AddDays(-7);
        var removedCount = await _unitOfWork.RefreshTokens.DeleteExpiredOrRevokedTokensAsync(cutoffRevoked, cancellationToken);

        if (removedCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("RefreshToken cleanup job completed: removed {RemovedCount} expired/revoked token(s).", removedCount);
        return removedCount;
    }
}
