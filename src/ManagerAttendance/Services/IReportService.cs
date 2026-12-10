using ManagerAttendance.DTOs;

namespace ManagerAttendance.Services;

public interface IReportService
{
    Task<DashboardKpiDto> GetDashboardKpiAsync(
        DateOnly? date,
        int? departmentId,
        int? callerEmployeeId,
        bool isManagement,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null);

    Task<MonthlyTimesheetReportDto> GetMonthlyTimesheetAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null);

    Task<ReportExportResult> ExportMonthlyTimesheetExcelAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null);

    Task<ReportExportResult> ExportMonthlyTimesheetCsvAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null);

    Task<ReportExportResult> ExportMonthlyTimesheetPdfAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null);
}
