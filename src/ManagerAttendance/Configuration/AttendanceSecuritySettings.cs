namespace ManagerAttendance.Configuration;

public class AttendanceSecuritySettings
{
    public const string ModeDisabled = "Disabled";
    public const string ModeWarnOnly = "WarnOnly";
    public const string ModeStrictBlock = "StrictBlock";

    public string EnforcementMode { get; set; } = ModeWarnOnly;
}
