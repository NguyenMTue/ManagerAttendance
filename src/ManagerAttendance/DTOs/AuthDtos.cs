using ManagerAttendance.Enums;

namespace ManagerAttendance.DTOs;

public class LoginDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class RegisterDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public GenderType Gender { get; set; } = GenderType.Male;
    public DepartmentType Department { get; set; } = DepartmentType.Development;
    public BandType Band { get; set; } = BandType.Junior;
    public string EmployeeType { get; set; } = "Developer";
}

public class AdminCreateUserDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public RoleType Role { get; set; } = RoleType.Employee;
    public GenderType Gender { get; set; } = GenderType.Male;
    public DepartmentType Department { get; set; } = DepartmentType.Development;
    public BandType Band { get; set; } = BandType.Junior;
    public string? EmployeeType { get; set; }
    public bool CreateEmployeeProfile { get; set; } = true;
}

public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public DateTime Expiration { get; set; }
    public DateTime RefreshTokenExpiration { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int? EmployeeId { get; set; }
}

public class RefreshTokenRequestDto
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class LogoutRequestDto
{
    public string? RefreshToken { get; set; }
    public bool RevokeAll { get; set; }
}

public class ChangePasswordDto
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

public class CurrentUserDto
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    public int? EmployeeId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Department { get; set; }
    public string? Band { get; set; }
    public string? EmployeeType { get; set; }
    public bool IsActive { get; set; } = true;
}
