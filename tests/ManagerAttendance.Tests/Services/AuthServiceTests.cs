using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class AuthServiceTests
{
    private Mock<UserManager<IdentityUser>> _userManagerMock;
    private Mock<RoleManager<IdentityRole>> _roleManagerMock;
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;
    private Mock<IRefreshTokenRepository> _refreshTokenRepoMock;
    private Mock<ILogger<AuthService>> _loggerMock;
    private JwtSettings _jwtSettings;
    private AuthService _authService;

    [SetUp]
    public void SetUp()
    {
        var userStoreMock = new Mock<IUserStore<IdentityUser>>();
        _userManagerMock = new Mock<UserManager<IdentityUser>>(
            userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        var roleStoreMock = new Mock<IRoleStore<IdentityRole>>();
        _roleManagerMock = new Mock<RoleManager<IdentityRole>>(
            roleStoreMock.Object, null!, null!, null!, null!);

        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _refreshTokenRepoMock = new Mock<IRefreshTokenRepository>();
        _loggerMock = new Mock<ILogger<AuthService>>();

        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.RefreshTokens).Returns(_refreshTokenRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<AuthResponseDto>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<AuthResponseDto>>, CancellationToken>((op, ct) => op(ct));

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<CurrentUserDto>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<CurrentUserDto>>, CancellationToken>((op, ct) => op(ct));

        _jwtSettings = new JwtSettings
        {
            Secret = "SuperSecretTestKeyForManagerAttendanceTests123!",
            Issuer = "TestIssuer",
            Audience = "TestAudience",
            ExpiryMinutes = 15,
            RefreshTokenExpiryDays = 7
        };

        _authService = new AuthService(
            _userManagerMock.Object,
            _roleManagerMock.Object,
            Options.Create(_jwtSettings),
            _unitOfWorkMock.Object,
            _loggerMock.Object);
    }

    [Test]
    public async Task LoginAsync_WhenValidCredentials_ShouldReturnJwtAndStoreHashedRefreshToken()
    {
        var user = new IdentityUser { Id = "u-1", Email = "dev@attendance.com", UserName = "dev@attendance.com" };
        var employee = new Developer { Id = 10, UserId = "u-1", Email = "dev@attendance.com", IsActive = true };

        _userManagerMock.Setup(u => u.FindByEmailAsync("dev@attendance.com")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(u => u.CheckPasswordAsync(user, "ValidPass1!")).ReturnsAsync(true);
        _userManagerMock.Setup(u => u.ResetAccessFailedCountAsync(user)).ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(u => u.GetRolesAsync(user)).ReturnsAsync(["Employee"]);
        _employeeRepoMock.Setup(r => r.GetByUserIdAsync("u-1", false, default)).ReturnsAsync(employee);

        RefreshToken? capturedToken = null;
        _refreshTokenRepoMock.Setup(r => r.AddAsync(It.IsAny<RefreshToken>(), default))
            .Callback<RefreshToken, CancellationToken>((rt, _) => capturedToken = rt)
            .Returns(Task.CompletedTask);

        var result = await _authService.LoginAsync(new LoginDto { Email = "dev@attendance.com", Password = "ValidPass1!" }, "127.0.0.1");

        result.ShouldNotBeNull();
        result.Role.ShouldBe("Employee");
        result.EmployeeId.ShouldBe(10);
        result.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        capturedToken.ShouldNotBeNull();
        capturedToken.Token.ShouldBe(AuthService.HashToken(result.RefreshToken));
        capturedToken.Token.ShouldNotBe(result.RefreshToken);
        capturedToken.CreatedByIp.ShouldBe("127.0.0.1");

        var handler = new JwtSecurityTokenHandler();
        handler.ValidateToken(result.Token, new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Secret)),
            ValidateIssuer = true,
            ValidIssuer = _jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = _jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        }, out _);

        _userManagerMock.Verify(u => u.ResetAccessFailedCountAsync(user), Times.Once);
    }

    [Test]
    public async Task LoginAsync_WhenAccountIsLockedOut_ShouldThrowAccountLockedException()
    {
        var user = new IdentityUser { Id = "u-2", Email = "locked@attendance.com", LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10) };
        _userManagerMock.Setup(u => u.FindByEmailAsync("locked@attendance.com")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.IsLockedOutAsync(user)).ReturnsAsync(true);

        await Should.ThrowAsync<AccountLockedException>(async () =>
            await _authService.LoginAsync(new LoginDto { Email = "locked@attendance.com", Password = "AnyPassword" }));
    }

    [Test]
    public async Task LoginAsync_WhenPasswordInvalid_ShouldCallAccessFailedAsync()
    {
        var user = new IdentityUser { Id = "u-3", Email = "dev@attendance.com" };
        _userManagerMock.Setup(u => u.FindByEmailAsync("dev@attendance.com")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(u => u.CheckPasswordAsync(user, "WrongPass")).ReturnsAsync(false);
        _userManagerMock.Setup(u => u.AccessFailedAsync(user)).ReturnsAsync(IdentityResult.Success);

        var result = await _authService.LoginAsync(new LoginDto { Email = "dev@attendance.com", Password = "WrongPass" });

        result.ShouldBeNull();
        _userManagerMock.Verify(u => u.AccessFailedAsync(user), Times.Once);
    }

    [Test]
    public async Task LoginAsync_WhenEmployeeInactive_ShouldThrowForbiddenAccessException()
    {
        var user = new IdentityUser { Id = "u-4", Email = "inactive@attendance.com" };
        var employee = new Developer { Id = 20, UserId = "u-4", Email = "inactive@attendance.com", IsActive = false };

        _userManagerMock.Setup(u => u.FindByEmailAsync("inactive@attendance.com")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(u => u.CheckPasswordAsync(user, "Valid123!")).ReturnsAsync(true);
        _userManagerMock.Setup(u => u.ResetAccessFailedCountAsync(user)).ReturnsAsync(IdentityResult.Success);
        _employeeRepoMock.Setup(r => r.GetByUserIdAsync("u-4", false, default)).ReturnsAsync(employee);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _authService.LoginAsync(new LoginDto { Email = "inactive@attendance.com", Password = "Valid123!" }));
    }

    [Test]
    public async Task RegisterAsync_ShouldAlwaysAssignEmployeeRoleAndCreateEmployee()
    {
        var dto = new RegisterDto
        {
            Email = "new.dev@attendance.com",
            Password = "Password123",
            FirstName = "New",
            LastName = "Dev",
            Department = DepartmentType.Development,
            Band = BandType.Junior,
            EmployeeType = "Developer"
        };

        _userManagerMock.Setup(u => u.FindByEmailAsync(dto.Email)).ReturnsAsync((IdentityUser?)null);
        _employeeRepoMock.Setup(r => r.GetByEmailAsync(dto.Email, false, default)).ReturnsAsync((Employee?)null);
        _userManagerMock.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), dto.Password)).ReturnsAsync(IdentityResult.Success);
        _roleManagerMock.Setup(r => r.RoleExistsAsync(AppRoles.Employee)).ReturnsAsync(true);
        _userManagerMock.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Employee)).ReturnsAsync(IdentityResult.Success);
        _userManagerMock.Setup(u => u.GetRolesAsync(It.IsAny<IdentityUser>())).ReturnsAsync([AppRoles.Employee]);
        _employeeRepoMock.Setup(r => r.AddAsync(It.IsAny<Employee>(), default))
            .Callback<Employee, CancellationToken>((emp, _) => emp.Id = 99)
            .Returns(Task.CompletedTask);

        var result = await _authService.RegisterAsync(dto, "127.0.0.1");

        result.ShouldNotBeNull();
        result.Role.ShouldBe(AppRoles.Employee);
        result.EmployeeId.ShouldBe(99);
        _userManagerMock.Verify(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Employee), Times.Once);
        _roleManagerMock.Verify(r => r.CreateAsync(It.IsAny<IdentityRole>()), Times.Never);
        _employeeRepoMock.Verify(r => r.AddAsync(It.Is<Employee>(e => e is Developer && e.Email == dto.Email), default), Times.Once);
    }

    [Test]
    public async Task AdminCreateUserAsync_WhenCallerIsNotAdminAndRoleIsAdmin_ShouldThrowForbidden()
    {
        var dto = new AdminCreateUserDto
        {
            Email = "elevate@attendance.com",
            Password = "Password123",
            FirstName = "Try",
            LastName = "Admin",
            Role = RoleType.Admin
        };

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _authService.AdminCreateUserAsync(dto, isCallerAdmin: false));
    }

    [Test]
    public async Task AdminCreateUserAsync_WhenCallerIsAdminAndRoleIsAdmin_ShouldSucceed()
    {
        var dto = new AdminCreateUserDto
        {
            Email = "new.admin@attendance.com",
            Password = "Password123",
            FirstName = "Super",
            LastName = "Admin",
            Role = RoleType.Admin,
            Department = DepartmentType.Management,
            Band = BandType.Principal
        };

        _userManagerMock.Setup(u => u.FindByEmailAsync(dto.Email)).ReturnsAsync((IdentityUser?)null);
        _employeeRepoMock.Setup(r => r.GetByEmailAsync(dto.Email, false, default)).ReturnsAsync((Employee?)null);
        _userManagerMock.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), dto.Password)).ReturnsAsync(IdentityResult.Success);
        _roleManagerMock.Setup(r => r.RoleExistsAsync(AppRoles.Admin)).ReturnsAsync(true);
        _userManagerMock.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Admin)).ReturnsAsync(IdentityResult.Success);
        _employeeRepoMock.Setup(r => r.AddAsync(It.IsAny<Employee>(), default))
            .Callback<Employee, CancellationToken>((emp, _) => emp.Id = 77)
            .Returns(Task.CompletedTask);

        var result = await _authService.AdminCreateUserAsync(dto, isCallerAdmin: true);

        result.ShouldNotBeNull();
        result.Role.ShouldBe(AppRoles.Admin);
        result.EmployeeId.ShouldBe(77);
    }

    [Test]
    public async Task RefreshTokenAsync_WhenActive_ShouldRotateAndRevokeOldToken()
    {
        var rawToken = "valid-raw-token";
        var tokenHash = AuthService.HashToken(rawToken);
        var user = new IdentityUser { Id = "u-10", Email = "emp@attendance.com" };
        var employee = new Developer { Id = 44, UserId = "u-10", Email = "emp@attendance.com", IsActive = true };
        var storedToken = new RefreshToken
        {
            Id = 1,
            Token = tokenHash,
            UserId = "u-10",
            ExpiresAt = DateTime.UtcNow.AddDays(3)
        };

        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, false, default)).ReturnsAsync(storedToken);
        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, true, default)).ReturnsAsync(storedToken);
        _userManagerMock.Setup(u => u.FindByIdAsync("u-10")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.IsLockedOutAsync(user)).ReturnsAsync(false);
        _userManagerMock.Setup(u => u.GetRolesAsync(user)).ReturnsAsync([AppRoles.Employee]);
        _employeeRepoMock.Setup(r => r.GetByUserIdAsync("u-10", false, default)).ReturnsAsync(employee);

        var result = await _authService.RefreshTokenAsync(rawToken, "10.0.0.1");

        result.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        result.RefreshToken.ShouldNotBe(rawToken);
        storedToken.RevokedAt.ShouldNotBeNull();
        storedToken.ReasonRevoked.ShouldBe("Replaced by new token");
        storedToken.ReplacedByToken.ShouldBe(AuthService.HashToken(result.RefreshToken));
        _refreshTokenRepoMock.Verify(r => r.AddAsync(It.IsAny<RefreshToken>(), default), Times.Once);
    }

    [Test]
    public async Task RefreshTokenAsync_WhenTokenAlreadyRevoked_ShouldRevokeAllUserTokensAndThrow()
    {
        var rawToken = "reused-raw-token";
        var tokenHash = AuthService.HashToken(rawToken);
        var revokedToken = new RefreshToken
        {
            Id = 2,
            Token = tokenHash,
            UserId = "u-11",
            ExpiresAt = DateTime.UtcNow.AddDays(5),
            RevokedAt = DateTime.UtcNow.AddMinutes(-5)
        };

        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, false, default)).ReturnsAsync(revokedToken);

        await Should.ThrowAsync<UnauthorizedAccessException>(async () =>
            await _authService.RefreshTokenAsync(rawToken, "10.0.0.2"));

        _refreshTokenRepoMock.Verify(
            r => r.RevokeAllUserTokensAsync("u-11", "10.0.0.2", "Attempted reuse of revoked refresh token", default),
            Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task ChangePasswordAsync_WhenSucceeded_ShouldRevokeAllUserTokens()
    {
        var user = new IdentityUser { Id = "u-12", Email = "cp@attendance.com" };
        _userManagerMock.Setup(u => u.FindByIdAsync("u-12")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.ChangePasswordAsync(user, "OldPass1", "NewPass2"))
            .ReturnsAsync(IdentityResult.Success);

        await _authService.ChangePasswordAsync("u-12", new ChangePasswordDto
        {
            CurrentPassword = "OldPass1",
            NewPassword = "NewPass2",
            ConfirmNewPassword = "NewPass2"
        }, "127.0.0.1");

        _refreshTokenRepoMock.Verify(
            r => r.RevokeAllUserTokensAsync("u-12", "127.0.0.1", "Password changed", default),
            Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task RefreshTokenAsync_WhenTokenNotFound_ShouldThrowUnauthorizedAccessException()
    {
        var rawToken = "missing-raw-token";
        var tokenHash = AuthService.HashToken(rawToken);
        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, false, default))
            .ReturnsAsync((RefreshToken?)null);

        await Should.ThrowAsync<UnauthorizedAccessException>(async () =>
            await _authService.RefreshTokenAsync(rawToken, "127.0.0.1"));
    }

    [Test]
    public async Task RefreshTokenAsync_WhenTokenExpired_ShouldThrowUnauthorizedAccessException()
    {
        var rawToken = "expired-raw-token";
        var tokenHash = AuthService.HashToken(rawToken);
        var expiredToken = new RefreshToken
        {
            Id = 3,
            Token = tokenHash,
            UserId = "u-13",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
        };

        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, false, default))
            .ReturnsAsync(expiredToken);

        await Should.ThrowAsync<UnauthorizedAccessException>(async () =>
            await _authService.RefreshTokenAsync(rawToken, "127.0.0.1"));
    }

    [Test]
    public async Task LogoutAsync_WhenActiveToken_ShouldRevokeTokenAndSave()
    {
        var rawToken = "active-logout-token";
        var tokenHash = AuthService.HashToken(rawToken);
        var storedToken = new RefreshToken
        {
            Id = 4,
            Token = tokenHash,
            UserId = "u-14",
            ExpiresAt = DateTime.UtcNow.AddDays(3)
        };

        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, true, default))
            .ReturnsAsync(storedToken);

        await _authService.LogoutAsync("u-14", new LogoutRequestDto { RefreshToken = rawToken }, "127.0.0.1");

        storedToken.RevokedAt.ShouldNotBeNull();
        storedToken.RevokedByIp.ShouldBe("127.0.0.1");
        storedToken.ReasonRevoked.ShouldBe("Logged out");
        _refreshTokenRepoMock.Verify(r => r.Update(storedToken), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task LogoutAsync_WhenTokenNotFoundOrAlreadyRevoked_ShouldNotThrow()
    {
        var rawToken = "already-revoked-token";
        var tokenHash = AuthService.HashToken(rawToken);
        var revokedToken = new RefreshToken
        {
            Id = 5,
            Token = tokenHash,
            UserId = "u-15",
            ExpiresAt = DateTime.UtcNow.AddDays(3),
            RevokedAt = DateTime.UtcNow.AddMinutes(-10)
        };

        _refreshTokenRepoMock.Setup(r => r.GetByTokenHashAsync(tokenHash, true, default))
            .ReturnsAsync(revokedToken);

        await Should.NotThrowAsync(async () =>
            await _authService.LogoutAsync("u-15", new LogoutRequestDto { RefreshToken = rawToken }, "127.0.0.1"));

        await Should.NotThrowAsync(async () =>
            await _authService.LogoutAsync("u-15", new LogoutRequestDto { RefreshToken = "nonexistent-token" }, "127.0.0.1"));

        _refreshTokenRepoMock.Verify(r => r.Update(It.IsAny<RefreshToken>()), Times.Never);
    }

    [Test]
    public async Task ChangePasswordAsync_WhenIdentityFails_ShouldThrowInvalidOperationExceptionAndNotRevokeTokens()
    {
        var user = new IdentityUser { Id = "u-16", Email = "failcp@attendance.com" };
        _userManagerMock.Setup(u => u.FindByIdAsync("u-16")).ReturnsAsync(user);
        _userManagerMock.Setup(u => u.ChangePasswordAsync(user, "WrongOld1", "NewPass2"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Incorrect password." }));

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await _authService.ChangePasswordAsync("u-16", new ChangePasswordDto
            {
                CurrentPassword = "WrongOld1",
                NewPassword = "NewPass2",
                ConfirmNewPassword = "NewPass2"
            }, "127.0.0.1"));

        _refreshTokenRepoMock.Verify(
            r => r.RevokeAllUserTokensAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), default),
            Times.Never);
    }
}
