using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Hangfire.Dashboard;
using ManagerAttendance.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ManagerAttendance.Configuration;

public class HangfireAdminAuthorizationFilter : IDashboardAuthorizationFilter
{
    public const string HangfireSessionCookieName = "ma_hangfire_session";
    public const string HangfireAudience = "HangfireDashboard";

    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        if (httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole(AppRoles.Admin))
        {
            return true;
        }

        if (!httpContext.Request.Cookies.TryGetValue(HangfireSessionCookieName, out var sessionToken)
            || string.IsNullOrWhiteSpace(sessionToken))
        {
            return false;
        }

        var jwtSettings = httpContext.RequestServices?.GetService<IOptions<JwtSettings>>()?.Value;
        if (jwtSettings == null
            || string.IsNullOrWhiteSpace(jwtSettings.Secret)
            || Encoding.UTF8.GetByteCount(jwtSettings.Secret) < 32
            || string.IsNullOrWhiteSpace(jwtSettings.Issuer))
        {
            return false;
        }

        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(jwtSettings.Secret);
            var validationParams = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidateAudience = true,
                ValidAudience = HangfireAudience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            };

            var principal = tokenHandler.ValidateToken(sessionToken, validationParams, out _);
            return principal.IsInRole(AppRoles.Admin);
        }
        catch
        {
            return false;
        }
    }
}
