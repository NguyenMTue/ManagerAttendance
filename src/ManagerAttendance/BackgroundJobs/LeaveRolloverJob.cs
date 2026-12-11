using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Services;

namespace ManagerAttendance.BackgroundJobs;

public class LeaveRolloverJob
{
    private readonly ILeaveService _leaveService;
    private readonly ILogger<LeaveRolloverJob> _logger;

    public LeaveRolloverJob(
        ILeaveService leaveService,
        ILogger<LeaveRolloverJob> logger)
    {
        _leaveService = leaveService ?? throw new ArgumentNullException(nameof(leaveService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<LeaveRolloverResultDto> RunAnnualLeaveRolloverAsync(
        int? targetYear = null,
        decimal maxCarryOverDays = 5m,
        CancellationToken cancellationToken = default)
    {
        var effectiveYear = targetYear ?? DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime).Year;
        _logger.LogInformation(
            "Starting annual leave balance rollover for TargetYear={TargetYear} (MaxCarryOver={MaxCarryOver}).",
            effectiveYear,
            maxCarryOverDays);

        var result = await _leaveService.RolloverAnnualLeaveAsync(effectiveYear, maxCarryOverDays, cancellationToken);

        _logger.LogInformation(
            "Completed annual leave rollover for {TargetYear}: Employees={EmployeesProcessed}, Created={BalancesCreated}, Updated={BalancesUpdated}, TotalCarriedOver={TotalCarriedOver}.",
            result.TargetYear,
            result.EmployeesProcessed,
            result.BalancesCreated,
            result.BalancesUpdated,
            result.TotalCarriedOverDays);

        return result;
    }
}
