namespace ManagerAttendance.Common;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Director = "Director";
    public const string HR = "HR";
    public const string Manager = "Manager";
    public const string Employee = "Employee";

    public static readonly string[] All = [Admin, Director, HR, Manager, Employee];
}

public static class AuthorizationPolicies
{
    public const string RequireAdmin = "RequireAdmin";
    public const string RequireExecutive = "RequireExecutive";
    public const string RequireAdminOrHR = "RequireAdminOrHR";
    public const string RequireManagement = "RequireManagement";
    public const string CanManageEmployees = "CanManageEmployees";
    public const string CanViewAllAttendance = "CanViewAllAttendance";

    public static IServiceCollection AddAppAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(RequireAdmin, policy => policy.RequireRole(AppRoles.Admin))
            .AddPolicy(RequireExecutive, policy => policy.RequireRole(AppRoles.Admin, AppRoles.Director))
            .AddPolicy(RequireAdminOrHR, policy => policy.RequireRole(AppRoles.Admin, AppRoles.HR))
            .AddPolicy(RequireManagement, policy => policy.RequireRole(AppRoles.Admin, AppRoles.Director, AppRoles.HR, AppRoles.Manager))
            .AddPolicy(CanManageEmployees, policy => policy.RequireRole(AppRoles.Admin, AppRoles.HR, AppRoles.Manager))
            .AddPolicy(CanViewAllAttendance, policy => policy.RequireRole(AppRoles.Admin, AppRoles.Director, AppRoles.HR, AppRoles.Manager));

        return services;
    }
}
