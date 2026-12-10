using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;

namespace ManagerAttendance.BackgroundJobs;

/// <summary>
/// Recurring daily job executed at 23:59 (Vietnam time):
/// 1) Evaluates absent employees excluding holidays and approved leave.
/// 2) Alerts employees who checked in today without checking out.
/// </summary>
public class AttendanceRecurringJobs
{
    private readonly IAttendanceService _attendanceService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notificationService;
    private readonly ILogger<AttendanceRecurringJobs> _logger;

    public AttendanceRecurringJobs(
        IAttendanceService attendanceService,
        IUnitOfWork unitOfWork,
        INotificationService notificationService,
        ILogger<AttendanceRecurringJobs> logger)
    {
        _attendanceService = attendanceService;
        _unitOfWork = unitOfWork;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<DailyEndOfDaySummaryDto> RunDailyEndOfDayProcessingAsync(
        DateOnly? targetDate = null,
        CancellationToken cancellationToken = default)
    {
        var date = targetDate ?? DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        _logger.LogInformation("Starting daily end-of-day attendance job for {Date}.", date);

        var absenceResult = await _attendanceService.ProcessDailyAbsencesAsync(date, cancellationToken);
        var uncheckedOutRecords = await _unitOfWork.AttendanceRecords.GetUncheckedOutRecordsForDateAsync(date, cancellationToken);

        int forgotCheckOutAlerts = 0;
        foreach (var record in uncheckedOutRecords)
        {
            if (record.WorkShift?.IsOvernight == true)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(record.Employee?.UserId))
            {
                continue;
            }

            if (_unitOfWork.Notifications != null &&
                await _unitOfWork.Notifications.ExistsAsync(
                    record.Employee.UserId,
                    "ForgotCheckOut",
                    "AttendanceRecord",
                    record.Id,
                    cancellationToken))
            {
                continue;
            }

            try
            {
                var arrivalVn = TimeZoneHelper.GetVietnamTime(record.ArrivalTime);
                await _notificationService.NotifyUserAsync(
                    record.Employee.UserId,
                    "Nhắc nhở quên Check-out",
                    $"Bạn đã Check-in lúc {arrivalVn:HH:mm} ngày {date:dd/MM/yyyy} nhưng chưa thực hiện Check-out.",
                    "ForgotCheckOut",
                    "AttendanceRecord",
                    record.Id,
                    cancellationToken);

                forgotCheckOutAlerts++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send forgot-checkout alert for Employee {EmployeeId} on {Date}.", record.EmployeeId, date);
            }
        }

        _logger.LogInformation(
            "Daily end-of-day attendance job completed for {Date}: MarkedAbsent={MarkedAbsent}, ForgotCheckOutAlerts={Alerts}.",
            date, absenceResult.MarkedAbsentCount, forgotCheckOutAlerts);

        return new DailyEndOfDaySummaryDto
        {
            Date = date,
            AbsenceResult = absenceResult,
            ForgotCheckOutAlertCount = forgotCheckOutAlerts
        };
    }
}
