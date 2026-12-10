using System.Globalization;
using System.Text;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using MiniExcelLibs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ManagerAttendance.Services;

public class ReportService : IReportService
{
    static ReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
    }

    private readonly ApplicationDbContext _context;
    private readonly ICacheService? _cacheService;

    public ReportService(ApplicationDbContext context, ICacheService? cacheService = null)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public async Task<DashboardKpiDto> GetDashboardKpiAsync(
        DateOnly? date,
        int? departmentId,
        int? callerEmployeeId,
        bool isManagement,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        var targetDate = date ?? DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        var scopeKey = !isManagement
            ? $"emp:{callerEmployeeId ?? 0}"
            : scopedManagerId.HasValue
                ? $"mgr:{scopedManagerId.Value}:dept:{scopedDepartmentId ?? 0}"
                : departmentId.HasValue
                    ? $"dept:{departmentId.Value}"
                    : "org";

        if (_cacheService == null)
        {
            return await BuildDashboardKpiAsync(targetDate, departmentId, callerEmployeeId, isManagement, cancellationToken, scopedManagerId, scopedDepartmentId);
        }

        if (!isManagement)
        {
            return await _cacheService.GetOrCreateAsync(
                CacheKeys.DashboardKpi(scopeKey, targetDate),
                ct => BuildDashboardKpiAsync(targetDate, departmentId, callerEmployeeId, false, ct, scopedManagerId, scopedDepartmentId),
                TimeSpan.FromSeconds(60),
                cancellationToken);
        }

        var sharedOrgKpi = await _cacheService.GetOrCreateAsync(
            CacheKeys.DashboardKpi(scopeKey, targetDate),
            ct => BuildDashboardKpiAsync(targetDate, departmentId, callerEmployeeId: null, true, ct, scopedManagerId, scopedDepartmentId),
            TimeSpan.FromSeconds(60),
            cancellationToken);

        if (!callerEmployeeId.HasValue)
        {
            return sharedOrgKpi;
        }

        var result = new DashboardKpiDto
        {
            Date = sharedOrgKpi.Date,
            Scope = sharedOrgKpi.Scope,
            TotalActiveEmployees = sharedOrgKpi.TotalActiveEmployees,
            PresentToday = sharedOrgKpi.PresentToday,
            LateToday = sharedOrgKpi.LateToday,
            LeftEarlyToday = sharedOrgKpi.LeftEarlyToday,
            AbsentToday = sharedOrgKpi.AbsentToday,
            OnLeaveToday = sharedOrgKpi.OnLeaveToday,
            NotCheckedInToday = sharedOrgKpi.NotCheckedInToday,
            PendingLeaveRequests = sharedOrgKpi.PendingLeaveRequests,
            PendingOvertimeRequests = sharedOrgKpi.PendingOvertimeRequests,
            AttendanceRatePercent = sharedOrgKpi.AttendanceRatePercent,
            AverageWorkingHoursToday = sharedOrgKpi.AverageWorkingHoursToday
        };

        var (dayStartUtc, dayEndUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue));
        await PopulatePersonalStatsAsync(result, callerEmployeeId.Value, targetDate, dayStartUtc, dayEndUtc, false, cancellationToken);
        return result;
    }

    public async Task<MonthlyTimesheetReportDto> GetMonthlyTimesheetAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        if (year < 2000 || year > 2100)
        {
            throw new ArgumentException("Year must be between 2000 and 2100.", nameof(year));
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentException("Month must be between 1 and 12.", nameof(month));
        }

        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var (startUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(monthStart.ToDateTime(TimeOnly.MinValue));
        var (_, endUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(monthEnd.ToDateTime(TimeOnly.MinValue));

        var employeesQuery = _context.Employees.AsNoTracking()
            .Include(e => e.DepartmentEntity)
            .Include(e => e.Position)
            .Where(e => e.IsActive && e.EmploymentStatus != EmploymentStatus.Terminated);

        if (scopedManagerId.HasValue)
        {
            var mgrId = scopedManagerId.Value;
            if (scopedDepartmentId.HasValue)
            {
                var mgrDeptId = scopedDepartmentId.Value;
                employeesQuery = employeesQuery.Where(e =>
                    e.Id == mgrId || e.DirectManagerId == mgrId || e.DepartmentId == mgrDeptId);
            }
            else
            {
                employeesQuery = employeesQuery.Where(e =>
                    e.Id == mgrId || e.DirectManagerId == mgrId);
            }
        }

        if (departmentId.HasValue)
        {
            var deptId = departmentId.Value;
            employeesQuery = employeesQuery.Where(e => e.DepartmentId == deptId);
        }

        if (employeeId.HasValue)
        {
            var empId = employeeId.Value;
            employeesQuery = employeesQuery.Where(e => e.Id == empId);
        }

        var employees = await employeesQuery
            .OrderBy(e => e.DepartmentEntity != null ? e.DepartmentEntity.Name : e.Department.ToString())
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ToListAsync(cancellationToken);

        var empIds = employees.Select(e => e.Id).ToList();

        var records = empIds.Count == 0
            ? new List<AttendanceRecord>()
            : await _context.AttendanceRecords.AsNoTracking()
                .Where(a => empIds.Contains(a.EmployeeId) && a.ArrivalTime >= startUtc && a.ArrivalTime < endUtc)
                .ToListAsync(cancellationToken);

        var approvedLeaves = empIds.Count == 0
            ? new List<LeaveRequest>()
            : await _context.LeaveRequests.AsNoTracking()
                .Where(lr => empIds.Contains(lr.EmployeeId)
                             && lr.Status == RequestStatus.Approved
                             && lr.StartDate <= monthEnd
                             && lr.EndDate >= monthStart)
                .ToListAsync(cancellationToken);

        var holidayRecords = empIds.Count == 0
            ? new List<Holiday>()
            : await _context.Holidays.AsNoTracking()
                .Where(h => (h.Date >= monthStart && h.Date <= monthEnd) || h.IsRecurringAnnually)
                .ToListAsync(cancellationToken);

        var holidayDates = new HashSet<DateOnly>();
        if (holidayRecords.Count > 0)
        {
            for (var d = monthStart; d <= monthEnd; d = d.AddDays(1))
            {
                if (holidayRecords.Any(h => h.Date == d || (h.IsRecurringAnnually && h.Date.Month == d.Month && h.Date.Day == d.Day)))
                {
                    holidayDates.Add(d);
                }
            }
        }

        var recordsByEmp = records.GroupBy(r => r.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());
        var leavesByEmp = approvedLeaves.GroupBy(l => l.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());

        var rows = new List<MonthlyTimesheetRowDto>(employees.Count);
        foreach (var emp in employees)
        {
            recordsByEmp.TryGetValue(emp.Id, out var empRecords);
            leavesByEmp.TryGetValue(emp.Id, out var empLeaves);

            empRecords ??= [];
            empLeaves ??= [];

            var presentDays = empRecords.Count(r => r.Status != AttendanceStatus.Absent);
            var lateDays = empRecords.Count(r => r.Status == AttendanceStatus.Late || r.LateMinutes > 0);
            var leftEarlyDays = empRecords.Count(r => r.Status == AttendanceStatus.LeftEarly || r.EarlyLeaveMinutes > 0);
            var absentDays = empRecords.Count(r => r.Status == AttendanceStatus.Absent);
            var leaveDays = CountLeaveWorkingDaysInPeriod(empLeaves, monthStart, monthEnd, holidayDates);

            rows.Add(new MonthlyTimesheetRowDto
            {
                EmployeeId = emp.Id,
                EmployeeCode = emp.EmployeeCode,
                EmployeeName = $"{emp.FirstName} {emp.LastName}".Trim(),
                Email = emp.Email,
                DepartmentName = emp.DepartmentEntity?.Name ?? emp.Department.ToString(),
                PositionName = emp.Position?.Name,
                PresentDays = presentDays,
                LateDays = lateDays,
                LeftEarlyDays = leftEarlyDays,
                AbsentDays = absentDays,
                LeaveDays = leaveDays,
                TotalLateMinutes = empRecords.Sum(r => r.LateMinutes),
                TotalEarlyLeaveMinutes = empRecords.Sum(r => r.EarlyLeaveMinutes),
                TotalWorkingHours = Math.Round(empRecords.Sum(r => r.WorkingHours), 2, MidpointRounding.AwayFromZero),
                TotalOvertimeHours = Math.Round(empRecords.Sum(r => r.OvertimeHours), 2, MidpointRounding.AwayFromZero)
            });
        }

        return new MonthlyTimesheetReportDto
        {
            Year = year,
            Month = month,
            DepartmentId = departmentId,
            GeneratedAtUtc = DateTime.UtcNow,
            Rows = rows
        };
    }

    public async Task<ReportExportResult> ExportMonthlyTimesheetExcelAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        var report = await GetMonthlyTimesheetAsync(year, month, departmentId, employeeId, cancellationToken, scopedManagerId, scopedDepartmentId);
        var exportRows = report.Rows.Select(r => new TimesheetExportRow
        {
            EmployeeCode = r.EmployeeCode ?? $"EMP-{r.EmployeeId:D4}",
            EmployeeName = r.EmployeeName,
            Email = r.Email,
            Department = r.DepartmentName ?? string.Empty,
            Position = r.PositionName ?? string.Empty,
            PresentDays = r.PresentDays,
            LateDays = r.LateDays,
            LeftEarlyDays = r.LeftEarlyDays,
            AbsentDays = r.AbsentDays,
            LeaveDays = r.LeaveDays,
            TotalLateMinutes = r.TotalLateMinutes,
            TotalEarlyLeaveMinutes = r.TotalEarlyLeaveMinutes,
            TotalWorkingHours = r.TotalWorkingHours,
            TotalOvertimeHours = r.TotalOvertimeHours
        }).ToList();

        var stream = new MemoryStream();
        await stream.SaveAsAsync(exportRows, sheetName: $"Timesheet_{year}_{month:D2}", cancellationToken: cancellationToken);
        stream.Position = 0;

        return new ReportExportResult
        {
            Content = stream,
            ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FileName = $"timesheet_{year}_{month:D2}.xlsx"
        };
    }

    public async Task<ReportExportResult> ExportMonthlyTimesheetCsvAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        var report = await GetMonthlyTimesheetAsync(year, month, departmentId, employeeId, cancellationToken, scopedManagerId, scopedDepartmentId);
        var stream = new MemoryStream();
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

        await using (var writer = new StreamWriter(stream, encoding, bufferSize: 4096, leaveOpen: true))
        {
            await writer.WriteLineAsync(
                "EmployeeCode,EmployeeName,Email,Department,Position,PresentDays,LateDays,LeftEarlyDays,AbsentDays,LeaveDays,TotalLateMinutes,TotalEarlyLeaveMinutes,TotalWorkingHours,TotalOvertimeHours");

            foreach (var r in report.Rows)
            {
                var line = string.Join(",",
                    EscapeCsv(r.EmployeeCode ?? $"EMP-{r.EmployeeId:D4}"),
                    EscapeCsv(r.EmployeeName),
                    EscapeCsv(r.Email),
                    EscapeCsv(r.DepartmentName),
                    EscapeCsv(r.PositionName),
                    r.PresentDays.ToString(CultureInfo.InvariantCulture),
                    r.LateDays.ToString(CultureInfo.InvariantCulture),
                    r.LeftEarlyDays.ToString(CultureInfo.InvariantCulture),
                    r.AbsentDays.ToString(CultureInfo.InvariantCulture),
                    r.LeaveDays.ToString("0.##", CultureInfo.InvariantCulture),
                    r.TotalLateMinutes.ToString(CultureInfo.InvariantCulture),
                    r.TotalEarlyLeaveMinutes.ToString(CultureInfo.InvariantCulture),
                    r.TotalWorkingHours.ToString("0.##", CultureInfo.InvariantCulture),
                    r.TotalOvertimeHours.ToString("0.##", CultureInfo.InvariantCulture));

                await writer.WriteLineAsync(line);
            }

            await writer.FlushAsync(cancellationToken);
        }

        stream.Position = 0;
        return new ReportExportResult
        {
            Content = stream,
            ContentType = "text/csv; charset=utf-8",
            FileName = $"timesheet_{year}_{month:D2}.csv"
        };
    }

    public async Task<ReportExportResult> ExportMonthlyTimesheetPdfAsync(
        int year,
        int month,
        int? departmentId = null,
        int? employeeId = null,
        CancellationToken cancellationToken = default,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        var report = await GetMonthlyTimesheetAsync(year, month, departmentId, employeeId, cancellationToken, scopedManagerId, scopedDepartmentId);
        var stream = new MemoryStream();
        var generatedVn = TimeZoneHelper.GetVietnamTime(report.GeneratedAtUtc);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(8.5f));

                page.Header().Column(col =>
                {
                    col.Item().Text($"MONTHLY ATTENDANCE & TIMESHEET REPORT ({month:D2}/{year})")
                        .FontSize(14).Bold().FontColor(Colors.Blue.Darken3);
                    col.Item().Text($"Generated: {generatedVn:dd/MM/yyyy HH:mm} (UTC+7) | Total Employees: {report.Rows.Count}")
                        .FontSize(9).FontColor(Colors.Grey.Darken2);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                });

                page.Content().PaddingVertical(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(60); // Code
                        columns.RelativeColumn(2.0f); // Name
                        columns.RelativeColumn(1.4f); // Department
                        columns.ConstantColumn(42); // Present
                        columns.ConstantColumn(36); // Late
                        columns.ConstantColumn(44); // Early
                        columns.ConstantColumn(42); // Absent
                        columns.ConstantColumn(40); // Leave
                        columns.ConstantColumn(52); // Late (m)
                        columns.ConstantColumn(54); // Work (h)
                        columns.ConstantColumn(48); // OT (h)
                    });

                    table.Header(header =>
                    {
                        static void HeaderCell(IContainer cell, string text)
                        {
                            cell.Background(Colors.Blue.Darken3)
                                .Padding(4)
                                .Text(text)
                                .FontColor(Colors.White)
                                .Bold()
                                .FontSize(8);
                        }

                        header.Cell().Element(c => HeaderCell(c, "Code"));
                        header.Cell().Element(c => HeaderCell(c, "Employee"));
                        header.Cell().Element(c => HeaderCell(c, "Department"));
                        header.Cell().Element(c => HeaderCell(c, "Present"));
                        header.Cell().Element(c => HeaderCell(c, "Late"));
                        header.Cell().Element(c => HeaderCell(c, "Early"));
                        header.Cell().Element(c => HeaderCell(c, "Absent"));
                        header.Cell().Element(c => HeaderCell(c, "Leave"));
                        header.Cell().Element(c => HeaderCell(c, "Late (m)"));
                        header.Cell().Element(c => HeaderCell(c, "Work (h)"));
                        header.Cell().Element(c => HeaderCell(c, "OT (h)"));
                    });

                    for (var i = 0; i < report.Rows.Count; i++)
                    {
                        var row = report.Rows[i];
                        var bg = i % 2 == 0 ? Colors.White : Colors.Grey.Lighten4;

                        void DataCell(IContainer cell, string value, bool alignRight = false)
                        {
                            var styled = cell.Background(bg)
                                .BorderBottom(0.5f)
                                .BorderColor(Colors.Grey.Lighten2)
                                .Padding(4);

                            if (alignRight)
                            {
                                styled.AlignRight().Text(value);
                            }
                            else
                            {
                                styled.Text(value);
                            }
                        }

                        table.Cell().Element(c => DataCell(c, row.EmployeeCode ?? $"EMP-{row.EmployeeId:D4}"));
                        table.Cell().Element(c => DataCell(c, row.EmployeeName));
                        table.Cell().Element(c => DataCell(c, row.DepartmentName ?? "-"));
                        table.Cell().Element(c => DataCell(c, row.PresentDays.ToString(CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.LateDays.ToString(CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.LeftEarlyDays.ToString(CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.AbsentDays.ToString(CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.LeaveDays.ToString("0.##", CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.TotalLateMinutes.ToString(CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.TotalWorkingHours.ToString("0.##", CultureInfo.InvariantCulture), true));
                        table.Cell().Element(c => DataCell(c, row.TotalOvertimeHours.ToString("0.##", CultureInfo.InvariantCulture), true));
                    }
                });

                page.Footer().AlignRight().Text(text =>
                {
                    text.Span("Page ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.Span(" / ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.TotalPages().FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf(stream);

        stream.Position = 0;
        return new ReportExportResult
        {
            Content = stream,
            ContentType = "application/pdf",
            FileName = $"timesheet_{year}_{month:D2}.pdf"
        };
    }

    private async Task<DashboardKpiDto> BuildDashboardKpiAsync(
        DateOnly targetDate,
        int? departmentId,
        int? callerEmployeeId,
        bool isManagement,
        CancellationToken cancellationToken,
        int? scopedManagerId = null,
        int? scopedDepartmentId = null)
    {
        var (dayStartUtc, dayEndUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue));

        var kpi = new DashboardKpiDto
        {
            Date = targetDate,
            Scope = !isManagement
                ? "Personal"
                : (departmentId.HasValue || scopedManagerId.HasValue)
                    ? "Department"
                    : "Organization"
        };

        if (isManagement)
        {
            var employeesQuery = _context.Employees.AsNoTracking()
                .Where(e => e.IsActive && e.EmploymentStatus != EmploymentStatus.Terminated);

            if (scopedManagerId.HasValue)
            {
                var mgrId = scopedManagerId.Value;
                if (scopedDepartmentId.HasValue)
                {
                    var mgrDeptId = scopedDepartmentId.Value;
                    employeesQuery = employeesQuery.Where(e =>
                        e.Id == mgrId || e.DirectManagerId == mgrId || e.DepartmentId == mgrDeptId);
                }
                else
                {
                    employeesQuery = employeesQuery.Where(e =>
                        e.Id == mgrId || e.DirectManagerId == mgrId);
                }
            }

            if (departmentId.HasValue)
            {
                var deptId = departmentId.Value;
                employeesQuery = employeesQuery.Where(e => e.DepartmentId == deptId);
            }

            var activeEmployeeIds = await employeesQuery.Select(e => e.Id).ToListAsync(cancellationToken);
            kpi.TotalActiveEmployees = activeEmployeeIds.Count;

            if (activeEmployeeIds.Count > 0)
            {
                var todayRecords = await _context.AttendanceRecords.AsNoTracking()
                    .Where(a => activeEmployeeIds.Contains(a.EmployeeId)
                                && a.ArrivalTime >= dayStartUtc
                                && a.ArrivalTime < dayEndUtc)
                    .ToListAsync(cancellationToken);

                var approvedLeaveEmpIds = (await _context.LeaveRequests.AsNoTracking()
                    .Where(lr => activeEmployeeIds.Contains(lr.EmployeeId)
                                 && lr.Status == RequestStatus.Approved
                                 && lr.StartDate <= targetDate
                                 && lr.EndDate >= targetDate)
                    .Select(lr => lr.EmployeeId)
                    .Distinct()
                    .ToListAsync(cancellationToken)).ToHashSet();

                var recordedEmpIds = todayRecords.Select(r => r.EmployeeId).ToHashSet();
                var checkedInRecords = todayRecords.Where(r => r.Status != AttendanceStatus.Absent).ToList();

                kpi.PresentToday = checkedInRecords.Count;
                kpi.LateToday = checkedInRecords.Count(r => r.Status == AttendanceStatus.Late || r.LateMinutes > 0);
                kpi.LeftEarlyToday = checkedInRecords.Count(r => r.Status == AttendanceStatus.LeftEarly || r.EarlyLeaveMinutes > 0);
                kpi.AbsentToday = todayRecords.Count(r => r.Status == AttendanceStatus.Absent);
                kpi.OnLeaveToday = approvedLeaveEmpIds.Count;

                var onLeaveWithoutRecord = approvedLeaveEmpIds.Count(id => !recordedEmpIds.Contains(id));
                kpi.NotCheckedInToday = Math.Max(0, activeEmployeeIds.Count - recordedEmpIds.Count - onLeaveWithoutRecord);

                kpi.PendingLeaveRequests = await _context.LeaveRequests.AsNoTracking()
                    .CountAsync(lr => activeEmployeeIds.Contains(lr.EmployeeId)
                                      && (lr.Status == RequestStatus.Pending || lr.Status == RequestStatus.PendingExecutive),
                        cancellationToken);

                kpi.PendingOvertimeRequests = await _context.OvertimeRequests.AsNoTracking()
                    .CountAsync(ot => activeEmployeeIds.Contains(ot.EmployeeId) && ot.Status == RequestStatus.Pending,
                        cancellationToken);

                kpi.AttendanceRatePercent = Math.Round(
                    (decimal)kpi.PresentToday / activeEmployeeIds.Count * 100m,
                    1,
                    MidpointRounding.AwayFromZero);

                var completedHours = checkedInRecords.Where(r => r.WorkingHours > 0m).ToList();
                kpi.AverageWorkingHoursToday = completedHours.Count > 0
                    ? Math.Round(completedHours.Average(r => r.WorkingHours), 2, MidpointRounding.AwayFromZero)
                    : 0m;
            }
        }

        if (callerEmployeeId.HasValue)
        {
            await PopulatePersonalStatsAsync(kpi, callerEmployeeId.Value, targetDate, dayStartUtc, dayEndUtc, !isManagement, cancellationToken);
        }

        return kpi;
    }

    private async Task PopulatePersonalStatsAsync(
        DashboardKpiDto kpi,
        int employeeId,
        DateOnly targetDate,
        DateTime dayStartUtc,
        DateTime dayEndUtc,
        bool populateTopLevelSummary,
        CancellationToken cancellationToken)
    {
        var monthStart = new DateOnly(targetDate.Year, targetDate.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var (monthStartUtc, _) = TimeZoneHelper.GetDayRangeUtcInVietnam(monthStart.ToDateTime(TimeOnly.MinValue));
        var (_, monthEndUtc) = TimeZoneHelper.GetDayRangeUtcInVietnam(monthEnd.ToDateTime(TimeOnly.MinValue));

        var monthRecords = await _context.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.ArrivalTime >= monthStartUtc && a.ArrivalTime < monthEndUtc)
            .ToListAsync(cancellationToken);

        var todayRecord = monthRecords.FirstOrDefault(a => a.ArrivalTime >= dayStartUtc && a.ArrivalTime < dayEndUtc)
            ?? await _context.AttendanceRecords.AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId && a.ArrivalTime >= dayStartUtc && a.ArrivalTime < dayEndUtc, cancellationToken);

        var isOnApprovedLeaveToday = await _context.LeaveRequests.AsNoTracking()
            .AnyAsync(lr => lr.EmployeeId == employeeId
                            && lr.Status == RequestStatus.Approved
                            && lr.StartDate <= targetDate
                            && lr.EndDate >= targetDate,
                cancellationToken);

        kpi.MyCheckInTime = todayRecord?.ArrivalTime;
        kpi.MyCheckOutTime = todayRecord?.DepartureTime;
        kpi.MyTodayStatus = todayRecord != null
            ? todayRecord.Status.ToString()
            : isOnApprovedLeaveToday
                ? "OnLeave"
                : "NotCheckedIn";

        kpi.MyPresentDaysThisMonth = monthRecords.Count(r => r.Status != AttendanceStatus.Absent);
        kpi.MyLateDaysThisMonth = monthRecords.Count(r => r.Status == AttendanceStatus.Late || r.LateMinutes > 0);
        kpi.MyTotalWorkingHoursThisMonth = Math.Round(monthRecords.Sum(r => r.WorkingHours), 2, MidpointRounding.AwayFromZero);

        var balances = await _context.LeaveBalances.AsNoTracking()
            .Where(lb => lb.EmployeeId == employeeId && lb.Year == targetDate.Year)
            .ToListAsync(cancellationToken);

        kpi.MyRemainingLeaveDays = balances.Sum(b => Math.Max(0m, b.EntitledDays + b.CarriedOverDays - b.UsedDays));

        if (!populateTopLevelSummary)
        {
            return;
        }

        kpi.TotalActiveEmployees = 1;
        kpi.PresentToday = todayRecord != null && todayRecord.Status != AttendanceStatus.Absent ? 1 : 0;
        kpi.LateToday = todayRecord != null && (todayRecord.Status == AttendanceStatus.Late || todayRecord.LateMinutes > 0) ? 1 : 0;
        kpi.LeftEarlyToday = todayRecord != null && (todayRecord.Status == AttendanceStatus.LeftEarly || todayRecord.EarlyLeaveMinutes > 0) ? 1 : 0;
        kpi.AbsentToday = todayRecord != null && todayRecord.Status == AttendanceStatus.Absent ? 1 : 0;
        kpi.OnLeaveToday = isOnApprovedLeaveToday ? 1 : 0;
        kpi.NotCheckedInToday = todayRecord == null && !isOnApprovedLeaveToday ? 1 : 0;
        kpi.AttendanceRatePercent = kpi.PresentToday * 100m;
        kpi.AverageWorkingHoursToday = todayRecord?.WorkingHours ?? 0m;

        kpi.PendingLeaveRequests = await _context.LeaveRequests.AsNoTracking()
            .CountAsync(lr => lr.EmployeeId == employeeId
                              && (lr.Status == RequestStatus.Pending || lr.Status == RequestStatus.PendingExecutive),
                cancellationToken);

        kpi.PendingOvertimeRequests = await _context.OvertimeRequests.AsNoTracking()
            .CountAsync(ot => ot.EmployeeId == employeeId && ot.Status == RequestStatus.Pending,
                cancellationToken);
    }

    private static decimal CountLeaveWorkingDaysInPeriod(
        List<LeaveRequest> leaves,
        DateOnly periodStart,
        DateOnly periodEnd,
        HashSet<DateOnly> holidayDates)
    {
        if (leaves.Count == 0)
        {
            return 0m;
        }

        var dayTotals = new Dictionary<DateOnly, decimal>();
        foreach (var leave in leaves)
        {
            var isHalfDay = leave.Session != LeaveSession.FullDay && leave.StartDate == leave.EndDate;
            var increment = isHalfDay ? 0.5m : 1m;
            var from = leave.StartDate > periodStart ? leave.StartDate : periodStart;
            var to = leave.EndDate < periodEnd ? leave.EndDate : periodEnd;
            for (var d = from; d <= to; d = d.AddDays(1))
            {
                if (d.DayOfWeek != DayOfWeek.Saturday &&
                    d.DayOfWeek != DayOfWeek.Sunday &&
                    !holidayDates.Contains(d))
                {
                    dayTotals[d] = Math.Min(1m, dayTotals.GetValueOrDefault(d) + increment);
                }
            }
        }

        return dayTotals.Values.Sum();
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = value;
        if (sanitized[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            sanitized = "'" + sanitized;
        }

        if (sanitized.Contains(',') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
        {
            return $"\"{sanitized.Replace("\"", "\"\"")}\"";
        }

        return sanitized;
    }

    private sealed class TimesheetExportRow
    {
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
        public int PresentDays { get; set; }
        public int LateDays { get; set; }
        public int LeftEarlyDays { get; set; }
        public int AbsentDays { get; set; }
        public decimal LeaveDays { get; set; }
        public int TotalLateMinutes { get; set; }
        public int TotalEarlyLeaveMinutes { get; set; }
        public decimal TotalWorkingHours { get; set; }
        public decimal TotalOvertimeHours { get; set; }
    }
}
