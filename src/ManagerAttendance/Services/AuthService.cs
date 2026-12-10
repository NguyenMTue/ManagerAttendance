using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ManagerAttendance.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly JwtSettings _jwtSettings;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<JwtSettings> jwtSettings,
        IUnitOfWork unitOfWork,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _jwtSettings = jwtSettings.Value;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<AuthResponseDto?> LoginAsync(LoginDto loginDto, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(loginDto.Email);
        if (user == null)
        {
            _logger.LogWarning("Login failed: User with email {Email} not found.", loginDto.Email);
            return null;
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Login blocked: Account {Email} is locked until {LockoutEnd}.", loginDto.Email, user.LockoutEnd);
            throw new AccountLockedException(
                "Tài khoản của bạn tạm thời bị khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau.",
                user.LockoutEnd);
        }

        var isPasswordValid = await _userManager.CheckPasswordAsync(user, loginDto.Password);
        if (!isPasswordValid)
        {
            await _userManager.AccessFailedAsync(user);
            if (await _userManager.IsLockedOutAsync(user))
            {
                _logger.LogWarning("Account {Email} has been locked out after consecutive failed attempts.", loginDto.Email);
                throw new AccountLockedException(
                    "Tài khoản của bạn đã bị khóa tạm thời do nhập sai mật khẩu quá số lần cho phép.",
                    user.LockoutEnd);
            }

            _logger.LogWarning("Login failed: Invalid password for user {Email}.", loginDto.Email);
            return null;
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        var employee = await ResolveEmployeeForUserAsync(user, cancellationToken);
        if (employee != null && !employee.IsActive)
        {
            _logger.LogWarning("Login failed: Account for {Email} is inactive or terminated.", loginDto.Email);
            throw new ForbiddenAccessException("Tài khoản của bạn đã bị vô hiệu hóa, sa thải hoặc đã nghỉ việc!");
        }

        return await IssueAuthTokensAsync(user, employee, ipAddress, cancellationToken);
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto registerDto, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        await EnsureEmailAvailableAsync(registerDto.Email, cancellationToken);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var user = new IdentityUser
            {
                UserName = registerDto.Email,
                Email = registerDto.Email,
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, registerDto.Password);
            if (!createResult.Succeeded)
            {
                var errMsg = string.Join("; ", createResult.Errors.Select(e => e.Description));
                _logger.LogError("Registration failed for {Email}: {Errors}", registerDto.Email, errMsg);
                throw new InvalidOperationException($"Registration failed: {errMsg}");
            }

            // Public registration MUST strictly assign the lowest-privilege Employee role.
            await EnsureRoleAssignedAsync(user, AppRoles.Employee);

            Employee employee = string.Equals(registerDto.EmployeeType?.Trim(), "QA", StringComparison.OrdinalIgnoreCase)
                ? new QA
                {
                    UserId = user.Id,
                    FirstName = registerDto.FirstName.Trim(),
                    LastName = registerDto.LastName.Trim(),
                    Email = registerDto.Email.Trim(),
                    Gender = registerDto.Gender,
                    Department = registerDto.Department,
                    Band = registerDto.Band,
                    IsActive = true,
                    TestingMethodology = "Manual",
                    AutomationSkills = false
                }
                : new Developer
                {
                    UserId = user.Id,
                    FirstName = registerDto.FirstName.Trim(),
                    LastName = registerDto.LastName.Trim(),
                    Email = registerDto.Email.Trim(),
                    Gender = registerDto.Gender,
                    Department = registerDto.Department,
                    Band = registerDto.Band,
                    IsActive = true,
                    TechnicalDirection = "General",
                    CodingSkillsFlag = "General"
                };

            await _unitOfWork.Employees.AddAsync(employee, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Public registration succeeded for {Email} with role {Role} and EmployeeId {EmployeeId}.",
                user.Email, AppRoles.Employee, employee.Id);

            return await IssueAuthTokensAsync(user, employee, ipAddress, ct);
        }, cancellationToken);
    }

    public async Task<CurrentUserDto> AdminCreateUserAsync(AdminCreateUserDto dto, bool isCallerAdmin, CancellationToken cancellationToken = default)
    {
        if (!isCallerAdmin &&
            (dto.Role == RoleType.Admin || dto.Role == RoleType.Director))
        {
            throw new ForbiddenAccessException("Only Admin can assign Admin or Director roles.");
        }

        await EnsureEmailAvailableAsync(dto.Email, cancellationToken);

        var targetRole = dto.Role.ToString();

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var user = new IdentityUser
            {
                UserName = dto.Email.Trim(),
                Email = dto.Email.Trim(),
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, dto.Password);
            if (!createResult.Succeeded)
            {
                var errMsg = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"User creation failed: {errMsg}");
            }

            await EnsureRoleAssignedAsync(user, targetRole);

            Employee? employee = null;
            if (dto.CreateEmployeeProfile)
            {
                employee = BuildEmployeeForAdminCreate(dto, user.Id);
                await _unitOfWork.Employees.AddAsync(employee, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }

            _logger.LogInformation("Admin/HR created user {Email} with role {Role}.", user.Email, targetRole);

            return new CurrentUserDto
            {
                UserId = user.Id,
                Email = user.Email!,
                Role = targetRole,
                Roles = [targetRole],
                EmployeeId = employee?.Id,
                FirstName = employee?.FirstName,
                LastName = employee?.LastName,
                Department = employee?.Department.ToString(),
                Band = employee?.Band.ToString(),
                EmployeeType = employee?.GetType().Name,
                IsActive = employee?.IsActive ?? true
            };
        }, cancellationToken);
    }

    public async Task<AuthResponseDto> RefreshTokenAsync(string refreshToken, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedAccessException("Refresh token is required.");
        }

        var tokenHash = HashToken(refreshToken);
        var existingToken = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(tokenHash, trackChanges: false, cancellationToken);
        if (existingToken == null)
        {
            throw new UnauthorizedAccessException("Invalid refresh token.");
        }

        if (existingToken.IsRevoked)
        {
            // Reuse detection: revoke every active refresh token for this user and commit before throwing.
            _logger.LogWarning("Refresh token reuse detected for UserId {UserId}. Revoking all active tokens.", existingToken.UserId);
            await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(
                existingToken.UserId,
                ipAddress,
                "Attempted reuse of revoked refresh token",
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            throw new UnauthorizedAccessException("Refresh token reuse detected. All sessions have been revoked.");
        }

        if (existingToken.IsExpired)
        {
            throw new UnauthorizedAccessException("Refresh token has expired.");
        }

        var user = await _userManager.FindByIdAsync(existingToken.UserId);
        if (user == null)
        {
            throw new UnauthorizedAccessException("Associated user account no longer exists.");
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            throw new AccountLockedException("Tài khoản của bạn đang bị khóa tạm thời.", user.LockoutEnd);
        }

        var employee = await ResolveEmployeeForUserAsync(user, cancellationToken);
        if (employee != null && !employee.IsActive)
        {
            await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(
                user.Id,
                ipAddress,
                "Employee deactivated",
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            throw new ForbiddenAccessException("Tài khoản của bạn đã bị vô hiệu hóa, sa thải hoặc đã nghỉ việc!");
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var trackedToken = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(tokenHash, trackChanges: true, ct);
            if (trackedToken == null || !trackedToken.IsActive)
            {
                throw new UnauthorizedAccessException("Refresh token is no longer active.");
            }

            var (response, newTokenHash) = await IssueAuthTokensInternalAsync(user, employee, ipAddress, ct);

            trackedToken.RevokedAt = DateTime.UtcNow;
            trackedToken.RevokedByIp = ipAddress;
            trackedToken.ReasonRevoked = "Replaced by new token";
            trackedToken.ReplacedByToken = newTokenHash;
            _unitOfWork.RefreshTokens.Update(trackedToken);

            await _unitOfWork.SaveChangesAsync(ct);
            return response;
        }, cancellationToken);
    }

    public async Task LogoutAsync(string userId, LogoutRequestDto? dto = null, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedAccessException("User is not authenticated.");
        }

        if (dto == null || dto.RevokeAll || string.IsNullOrWhiteSpace(dto.RefreshToken))
        {
            await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(userId, ipAddress, "Logged out", cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        var tokenHash = HashToken(dto.RefreshToken);
        var storedToken = await _unitOfWork.RefreshTokens.GetByTokenHashAsync(tokenHash, trackChanges: true, cancellationToken);
        if (storedToken != null && storedToken.UserId == userId && storedToken.IsActive)
        {
            storedToken.RevokedAt = DateTime.UtcNow;
            storedToken.RevokedByIp = ipAddress;
            storedToken.ReasonRevoked = "Logged out";
            _unitOfWork.RefreshTokens.Update(storedToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordDto dto, string? ipAddress = null, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new KeyNotFoundException("User account not found.");
        }

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Password change failed: {errors}");
        }

        await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(user.Id, ipAddress, "Password changed", cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Password changed and active refresh tokens revoked for UserId {UserId}.", user.Id);
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return null;

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var mainRole = roles.FirstOrDefault() ?? AppRoles.Employee;
        var employee = await ResolveEmployeeForUserAsync(user, cancellationToken);

        return new CurrentUserDto
        {
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            Role = mainRole,
            Roles = roles.Count > 0 ? roles : [AppRoles.Employee],
            EmployeeId = employee?.Id,
            FirstName = employee?.FirstName,
            LastName = employee?.LastName,
            Department = employee?.Department.ToString(),
            Band = employee?.Band.ToString(),
            EmployeeType = employee?.GetType().Name,
            IsActive = employee?.IsActive ?? true
        };
    }

    private async Task EnsureEmailAvailableAsync(string email, CancellationToken cancellationToken)
    {
        var existingUser = await _userManager.FindByEmailAsync(email);
        var existingEmployee = await _unitOfWork.Employees.GetByEmailAsync(email, cancellationToken: cancellationToken);
        if (existingUser != null || existingEmployee != null)
        {
            _logger.LogWarning("Registration rejected: Email {Email} already exists.", email);
            throw new ConflictException($"Email '{email}' is already registered.");
        }
    }

    private async Task EnsureRoleAssignedAsync(IdentityUser user, string roleName)
    {
        if (!await _roleManager.RoleExistsAsync(roleName))
        {
            var roleCreateResult = await _roleManager.CreateAsync(new IdentityRole(roleName));
            if (!roleCreateResult.Succeeded)
            {
                throw new InvalidOperationException($"Failed to ensure role '{roleName}'.");
            }
        }

        var addToRoleResult = await _userManager.AddToRoleAsync(user, roleName);
        if (!addToRoleResult.Succeeded)
        {
            var errors = string.Join("; ", addToRoleResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign role '{roleName}': {errors}");
        }
    }

    private async Task<Employee?> ResolveEmployeeForUserAsync(IdentityUser user, CancellationToken cancellationToken)
    {
        var employee = await _unitOfWork.Employees.GetByUserIdAsync(user.Id, cancellationToken: cancellationToken);
        if (employee == null && !string.IsNullOrEmpty(user.Email))
        {
            employee = await _unitOfWork.Employees.GetByEmailAsync(user.Email, cancellationToken: cancellationToken);
        }

        return employee;
    }

    private static Employee BuildEmployeeForAdminCreate(AdminCreateUserDto dto, string userId)
    {
        var isManagementRole = dto.Role is RoleType.Admin or RoleType.Director or RoleType.HR or RoleType.Manager;
        var explicitType = dto.EmployeeType?.Trim().ToLowerInvariant();

        if (isManagementRole || explicitType == "manager")
        {
            var managerType = dto.Role switch
            {
                RoleType.Director or RoleType.Admin => ManagerType.General,
                RoleType.HR => ManagerType.Operations,
                _ => ManagerType.Technical
            };

            return new Manager
            {
                UserId = userId,
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),
                Email = dto.Email.Trim(),
                Gender = dto.Gender,
                Department = dto.Department,
                Band = dto.Band,
                IsActive = true,
                ManagerType = managerType,
                ManagedDepartment = dto.Department.ToString()
            };
        }

        if (explicitType == "qa")
        {
            return new QA
            {
                UserId = userId,
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),
                Email = dto.Email.Trim(),
                Gender = dto.Gender,
                Department = dto.Department,
                Band = dto.Band,
                IsActive = true,
                TestingMethodology = "Manual",
                AutomationSkills = false
            };
        }

        return new Developer
        {
            UserId = userId,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            Email = dto.Email.Trim(),
            Gender = dto.Gender,
            Department = dto.Department,
            Band = dto.Band,
            IsActive = true,
            TechnicalDirection = "General",
            CodingSkillsFlag = "General"
        };
    }

    private async Task<AuthResponseDto> IssueAuthTokensAsync(
        IdentityUser user,
        Employee? employee,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var (response, _) = await IssueAuthTokensInternalAsync(user, employee, ipAddress, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return response;
    }

    private async Task<(AuthResponseDto Response, string NewTokenHash)> IssueAuthTokensInternalAsync(
        IdentityUser user,
        Employee? employee,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_jwtSettings.Secret) || Encoding.UTF8.GetByteCount(_jwtSettings.Secret) < 32)
        {
            throw new InvalidOperationException("JWT Secret is not configured or is shorter than 32 bytes.");
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        if (roles.Count == 0)
        {
            roles.Add(AppRoles.Employee);
        }

        var mainRole = roles[0];
        var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        if (employee != null)
        {
            claims.Add(new Claim("EmployeeId", employee.Id.ToString()));
        }

        var accessMinutes = _jwtSettings.ExpiryMinutes > 0 ? _jwtSettings.ExpiryMinutes : 15;
        var expiration = DateTime.UtcNow.AddMinutes(accessMinutes);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiration,
            Issuer = _jwtSettings.Issuer,
            Audience = _jwtSettings.Audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var accessToken = tokenHandler.WriteToken(tokenHandler.CreateToken(tokenDescriptor));

        var rawRefreshToken = GenerateRawRefreshToken();
        var refreshTokenHash = HashToken(rawRefreshToken);
        var refreshDays = _jwtSettings.RefreshTokenExpiryDays > 0 ? _jwtSettings.RefreshTokenExpiryDays : 7;
        var refreshExpiration = DateTime.UtcNow.AddDays(refreshDays);

        var refreshTokenEntity = new RefreshToken
        {
            Token = refreshTokenHash,
            UserId = user.Id,
            ExpiresAt = refreshExpiration,
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = ipAddress
        };

        await _unitOfWork.RefreshTokens.AddAsync(refreshTokenEntity, cancellationToken);

        var response = new AuthResponseDto
        {
            Token = accessToken,
            RefreshToken = rawRefreshToken,
            Email = user.Email ?? string.Empty,
            Role = mainRole,
            Roles = roles,
            Expiration = expiration,
            RefreshTokenExpiration = refreshExpiration,
            UserId = user.Id,
            EmployeeId = employee?.Id
        };

        return (response, refreshTokenHash);
    }

    public (string SessionToken, DateTime ExpiresAt) GenerateHangfireSessionToken(string userId, string email)
    {
        if (string.IsNullOrWhiteSpace(_jwtSettings.Secret) || Encoding.UTF8.GetByteCount(_jwtSettings.Secret) < 32)
        {
            throw new InvalidOperationException("JWT Secret is not configured or is shorter than 32 bytes.");
        }

        var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);
        var expiresAt = DateTime.UtcNow.AddMinutes(30);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, AppRoles.Admin),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = _jwtSettings.Issuer,
            Audience = HangfireAdminAuthorizationFilter.HangfireAudience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.WriteToken(tokenHandler.CreateToken(descriptor));
        return (token, expiresAt);
    }

    public static string GenerateRawRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
