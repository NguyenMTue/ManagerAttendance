using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ManagerAttendance.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;
    private readonly IUnitOfWork _unitOfWork;

    public ReportsController(IReportService reportService, IUnitOfWork unitOfWork)
    {
        _reportService = reportService;
        _unitOfWork = unitOfWork;
    }

    [HttpGet("dashboard")]
    [Produces("application/json")]
    [SwaggerOperation(Summary = "Get Role-Aware Dashboard KPI Summary")]
    [ProducesResponseType(typeof(ApiResponse<DashboardKpiDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboardKpi(
        [FromQuery] DateOnly? date = null,
        [FromQuery] int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var isManagement = User.IsPrivilegedViewer();
        var callerEmployeeId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);

        int? scopedManagerId = null;
        int? scopedDepartmentId = null;

        if (!isManagement)
        {
            departmentId = null;
        }
        else if (User.IsScopedManager())
        {
            var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
            if (!scope.IsManagerScoped)
            {
                return Forbid();
            }

            if (departmentId.HasValue && departmentId.Value != scope.DepartmentId)
            {
                return Forbid();
            }

            scopedManagerId = scope.CallerEmployeeId;
            scopedDepartmentId = scope.DepartmentId;
        }

        var kpi = await _reportService.GetDashboardKpiAsync(
            date,
            departmentId,
            callerEmployeeId,
            isManagement,
            cancellationToken,
            scopedManagerId,
            scopedDepartmentId);

        return Ok(ApiResponse<DashboardKpiDto>.Ok(kpi, "Dashboard KPI retrieved successfully."));
    }

    [HttpGet("monthly-timesheet")]
    [Produces("application/json")]
    [SwaggerOperation(Summary = "Get Monthly Attendance Timesheet Report")]
    [ProducesResponseType(typeof(ApiResponse<MonthlyTimesheetReportDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMonthlyTimesheet(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var (targetYear, targetMonth) = ResolvePeriod(year, month);

        int? scopedManagerId = null;
        int? scopedDepartmentId = null;

        if (!User.IsPrivilegedViewer())
        {
            var callerEmployeeId = await User.ResolveEmployeeIdAsync(_unitOfWork, cancellationToken);
            if (!callerEmployeeId.HasValue)
            {
                return Forbid();
            }

            employeeId = callerEmployeeId.Value;
            departmentId = null;
        }
        else
        {
            var scopeCheck = await ResolveManagerReportScopeAsync(departmentId, employeeId, cancellationToken);
            if (scopeCheck.ErrorResult != null)
            {
                return scopeCheck.ErrorResult;
            }
            scopedManagerId = scopeCheck.ScopedManagerId;
            scopedDepartmentId = scopeCheck.ScopedDepartmentId;
        }

        var report = await _reportService.GetMonthlyTimesheetAsync(
            targetYear,
            targetMonth,
            departmentId,
            employeeId,
            cancellationToken,
            scopedManagerId,
            scopedDepartmentId);

        return Ok(ApiResponse<MonthlyTimesheetReportDto>.Ok(report, "Monthly timesheet retrieved successfully."));
    }

    [HttpGet("export/excel")]
    [Authorize(Policy = AuthorizationPolicies.CanViewAllAttendance)]
    [SwaggerOperation(Summary = "Stream Monthly Timesheet Export as Excel (.xlsx)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ResolveManagerReportScopeAsync(departmentId, employeeId, cancellationToken);
        if (scopeCheck.ErrorResult != null)
        {
            return scopeCheck.ErrorResult;
        }

        var (targetYear, targetMonth) = ResolvePeriod(year, month);
        var export = await _reportService.ExportMonthlyTimesheetExcelAsync(
            targetYear,
            targetMonth,
            departmentId,
            employeeId,
            cancellationToken,
            scopeCheck.ScopedManagerId,
            scopeCheck.ScopedDepartmentId);

        return File(export.Content, export.ContentType, export.FileName);
    }

    [HttpGet("export/csv")]
    [Authorize(Policy = AuthorizationPolicies.CanViewAllAttendance)]
    [SwaggerOperation(Summary = "Stream Monthly Timesheet Export as CSV (.csv)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ResolveManagerReportScopeAsync(departmentId, employeeId, cancellationToken);
        if (scopeCheck.ErrorResult != null)
        {
            return scopeCheck.ErrorResult;
        }

        var (targetYear, targetMonth) = ResolvePeriod(year, month);
        var export = await _reportService.ExportMonthlyTimesheetCsvAsync(
            targetYear,
            targetMonth,
            departmentId,
            employeeId,
            cancellationToken,
            scopeCheck.ScopedManagerId,
            scopeCheck.ScopedDepartmentId);

        return File(export.Content, export.ContentType, export.FileName);
    }

    [HttpGet("export/pdf")]
    [Authorize(Policy = AuthorizationPolicies.CanViewAllAttendance)]
    [SwaggerOperation(Summary = "Stream Monthly Timesheet Export as PDF (.pdf)")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportPdf(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var scopeCheck = await ResolveManagerReportScopeAsync(departmentId, employeeId, cancellationToken);
        if (scopeCheck.ErrorResult != null)
        {
            return scopeCheck.ErrorResult;
        }

        var (targetYear, targetMonth) = ResolvePeriod(year, month);
        var export = await _reportService.ExportMonthlyTimesheetPdfAsync(
            targetYear,
            targetMonth,
            departmentId,
            employeeId,
            cancellationToken,
            scopeCheck.ScopedManagerId,
            scopeCheck.ScopedDepartmentId);

        return File(export.Content, export.ContentType, export.FileName);
    }

    private async Task<(IActionResult? ErrorResult, int? ScopedManagerId, int? ScopedDepartmentId)> ResolveManagerReportScopeAsync(
        int? requestedDepartmentId,
        int? requestedEmployeeId,
        CancellationToken cancellationToken)
    {
        if (!User.IsScopedManager())
        {
            return (null, null, null);
        }

        var scope = await User.ResolveAccessScopeAsync(_unitOfWork, cancellationToken);
        if (!scope.IsManagerScoped)
        {
            return (Forbid(), null, null);
        }

        if (requestedDepartmentId.HasValue && requestedDepartmentId.Value != scope.DepartmentId)
        {
            return (Forbid(), null, null);
        }

        if (requestedEmployeeId.HasValue && requestedEmployeeId.Value != scope.CallerEmployeeId)
        {
            var target = await _unitOfWork.Employees.GetByIdAsync(requestedEmployeeId.Value, cancellationToken);
            if (target == null || !scope.CanAccessEmployee(target.Id, target.DepartmentId, target.DirectManagerId))
            {
                return (Forbid(), null, null);
            }
        }

        return (null, scope.CallerEmployeeId, scope.DepartmentId);
    }

    private static (int Year, int Month) ResolvePeriod(int? year, int? month)
    {
        var vnNow = TimeZoneHelper.CurrentVietnamTime;
        return (year ?? vnNow.Year, month ?? vnNow.Month);
    }
}
