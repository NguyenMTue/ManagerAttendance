namespace ManagerAttendance.Common;

public class AccountLockedException : Exception
{
    public DateTimeOffset? LockoutEnd { get; }

    public AccountLockedException(string message, DateTimeOffset? lockoutEnd = null)
        : base(message)
    {
        LockoutEnd = lockoutEnd;
    }
}

public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message)
        : base(message)
    {
    }
}

public class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }
}
