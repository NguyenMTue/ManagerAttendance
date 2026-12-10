namespace ManagerAttendance.Enums;

public enum LocationValidationStatus
{
    NotRequired = 0,
    Verified = 1,
    OutsideGeofence = 2,
    UntrustedIp = 3,
    NotProvided = 4
}
