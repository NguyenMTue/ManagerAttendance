using System.Security.Claims;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    private string? GetClientIpAddress() => HttpContext?.Connection.RemoteIpAddress?.ToString();

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [SwaggerOperation(Summary = "User Login", Description = "Authenticates user credentials and returns JWT Bearer and Refresh tokens.")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status423Locked)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken cancellationToken)
    {
        var result = await _authService.LoginAsync(dto, GetClientIpAddress(), cancellationToken);
        if (result == null)
        {
            return Unauthorized(ApiResponse<object>.Fail("Invalid email or password."));
        }

        return Ok(ApiResponse<AuthResponseDto>.Ok(result, "Login successful."));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [SwaggerOperation(Summary = "Public User Registration", Description = "Registers a new Employee account with strict Employee role enforcement.")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto, CancellationToken cancellationToken)
    {
        var result = await _authService.RegisterAsync(dto, GetClientIpAddress(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<AuthResponseDto>.Ok(result, "Registration successful."));
    }

    [HttpPost("admin/create-user")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdminOrHR)]
    [SwaggerOperation(Summary = "Admin/HR Create User", Description = "Creates an internal user account with an explicit role (HR cannot assign Admin or Director).")]
    [ProducesResponseType(typeof(ApiResponse<CurrentUserDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AdminCreateUser([FromBody] AdminCreateUserDto dto, CancellationToken cancellationToken)
    {
        var isCallerAdmin = User.IsInRole(AppRoles.Admin);
        var result = await _authService.AdminCreateUserAsync(dto, isCallerAdmin, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CurrentUserDto>.Ok(result, "User created successfully."));
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    [SwaggerOperation(Summary = "Refresh Access Token", Description = "Rotates an active refresh token and returns a new JWT Bearer and Refresh token pair.")]
    [ProducesResponseType(typeof(ApiResponse<AuthResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequestDto dto, CancellationToken cancellationToken)
    {
        var result = await _authService.RefreshTokenAsync(dto.RefreshToken, GetClientIpAddress(), cancellationToken);
        return Ok(ApiResponse<AuthResponseDto>.Ok(result, "Token refreshed successfully."));
    }

    [HttpPost("logout")]
    [Authorize]
    [SwaggerOperation(Summary = "Logout", Description = "Revokes the provided refresh token or all active sessions for the current user.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LogoutRequestDto? dto, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User is not authenticated."));
        }

        await _authService.LogoutAsync(userId, dto, GetClientIpAddress(), cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { loggedOut = true }, "Logged out successfully."));
    }

    [HttpPost("change-password")]
    [Authorize]
    [SwaggerOperation(Summary = "Change Password", Description = "Changes the current user's password and revokes active refresh tokens.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User is not authenticated."));
        }

        await _authService.ChangePasswordAsync(userId, dto, GetClientIpAddress(), cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { passwordChanged = true }, "Password changed successfully."));
    }

    [HttpGet("me")]
    [Authorize]
    [SwaggerOperation(Summary = "Get Current User Profile", Description = "Returns the authenticated user's roles and linked employee profile.")]
    [ProducesResponseType(typeof(ApiResponse<CurrentUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User is not authenticated."));
        }

        var currentUser = await _authService.GetCurrentUserAsync(userId, cancellationToken);
        if (currentUser == null)
        {
            return NotFound(ApiResponse<object>.Fail("User account not found."));
        }

        return Ok(ApiResponse<CurrentUserDto>.Ok(currentUser, "Current user retrieved successfully."));
    }

    [HttpPost("hangfire-session")]
    [Authorize(Policy = AuthorizationPolicies.RequireAdmin)]
    [SwaggerOperation(Summary = "Create Hangfire Dashboard Session", Description = "Issues a short-lived Admin-only HttpOnly session cookie scoped to /hangfire for browser access.")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult CreateHangfireSession()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Fail("User is not authenticated."));
        }

        var (sessionToken, expiresAt) = _authService.GenerateHangfireSessionToken(userId, email);

        Response.Cookies.Append(
            HangfireAdminAuthorizationFilter.HangfireSessionCookieName,
            sessionToken,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Path = "/hangfire",
                Expires = new DateTimeOffset(expiresAt)
            });

        return Ok(ApiResponse<object>.Ok(
            new
            {
                url = "/hangfire",
                expiresAt,
                sessionToken
            },
            "Hangfire dashboard session created."));
    }
}
