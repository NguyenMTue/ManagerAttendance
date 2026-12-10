using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IAuthService
{
    Task<AuthResponseDto?> LoginAsync(LoginDto loginDto, string? ipAddress = null, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> RegisterAsync(RegisterDto registerDto, string? ipAddress = null, CancellationToken cancellationToken = default);
    Task<CurrentUserDto> AdminCreateUserAsync(AdminCreateUserDto dto, bool isCallerAdmin, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> RefreshTokenAsync(string refreshToken, string? ipAddress = null, CancellationToken cancellationToken = default);
    Task LogoutAsync(string userId, LogoutRequestDto? dto = null, string? ipAddress = null, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(string userId, ChangePasswordDto dto, string? ipAddress = null, CancellationToken cancellationToken = default);
    Task<CurrentUserDto?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default);
    (string SessionToken, DateTime ExpiresAt) GenerateHangfireSessionToken(string userId, string email);
}
