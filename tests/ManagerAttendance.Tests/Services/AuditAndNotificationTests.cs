using System.Security.Claims;
using System.Text.Json;
using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Hubs;
using ManagerAttendance.Interceptors;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class AuditAndNotificationTests
{
    private static ApplicationDbContext CreateAuditedContext(string? userId, string? userEmail, string? forwardedFor = null)
    {
        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            httpContext.Request.Headers["X-Forwarded-For"] = forwardedFor;
        }
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Email, userEmail ?? string.Empty)
                ],
                "TestAuth");
            httpContext.User = new ClaimsPrincipal(identity);
        }

        var accessorMock = new Mock<IHttpContextAccessor>();
        accessorMock.Setup(a => a.HttpContext).Returns(httpContext);

        var interceptor = new AuditSaveChangesInterceptor(accessorMock.Object);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;

        return new ApplicationDbContext(options);
    }

    [Test]
    public async Task AuditInterceptor_CreateUpdateApproveDelete_ShouldPersistJsonLogsWithoutRecursion()
    {
        await using var context = CreateAuditedContext("admin-1", "admin@attendance.com");

        // 1. Create Holiday
        var holiday = new Holiday
        {
            Name = "Liberation Day",
            Date = new DateOnly(2026, 4, 30),
            IsRecurringAnnually = true
        };
        context.Holidays.Add(holiday);
        await context.SaveChangesAsync();

        // 2. Update Holiday
        holiday.Name = "Reunification Day";
        await context.SaveChangesAsync();

        // 3. Approve LeaveRequest
        var leave = new LeaveRequest
        {
            EmployeeId = 1,
            LeaveTypeId = 1,
            StartDate = new DateOnly(2026, 5, 4),
            EndDate = new DateOnly(2026, 5, 5),
            TotalDays = 2m,
            Reason = "Family",
            Status = RequestStatus.Pending
        };
        context.LeaveRequests.Add(leave);
        await context.SaveChangesAsync();

        leave.Status = RequestStatus.Approved;
        await context.SaveChangesAsync();

        // 4. Notification entity must NOT produce recursive AuditLog
        context.Notifications.Add(new Notification
        {
            UserId = "emp-1",
            Title = "Test",
            Message = "Ignored",
            Type = "Info"
        });
        await context.SaveChangesAsync();

        // 5. Delete Holiday
        context.Holidays.Remove(holiday);
        await context.SaveChangesAsync();

        var logs = await context.AuditLogs.OrderBy(a => a.Id).ToListAsync();
        logs.Count.ShouldBe(5);

        logs[0].Action.ShouldBe("Create");
        logs[0].EntityName.ShouldBe(nameof(Holiday));
        logs[0].EntityId.ShouldBe(holiday.Id.ToString());
        logs[0].UserEmail.ShouldBe("admin@attendance.com");
        logs[0].OldValues.ShouldBeNull();
        logs[0].NewValues.ShouldNotBeNull();
        using (var doc = JsonDocument.Parse(logs[0].NewValues!))
        {
            doc.RootElement.GetProperty("name").GetString().ShouldBe("Liberation Day");
        }

        logs[1].Action.ShouldBe("Update");
        logs[1].OldValues.ShouldNotBeNull();
        logs[1].NewValues.ShouldNotBeNull();
        using (var doc = JsonDocument.Parse(logs[1].OldValues!))
        {
            doc.RootElement.GetProperty("name").GetString().ShouldBe("Liberation Day");
        }

        logs[3].Action.ShouldBe("Approve");
        logs[3].EntityName.ShouldBe(nameof(LeaveRequest));
        using (var doc = JsonDocument.Parse(logs[3].NewValues!))
        {
            doc.RootElement.GetProperty("status").GetString().ShouldBe("Approved");
        }

        logs[4].Action.ShouldBe("Delete");
        logs[4].EntityName.ShouldBe(nameof(Holiday));
        logs[4].NewValues.ShouldBeNull();
        logs[4].OldValues.ShouldNotBeNull();

        logs.Any(l => l.EntityName == nameof(Notification) || l.EntityName == nameof(AuditLog)).ShouldBeFalse();
    }

    [Test]
    public async Task AuditInterceptor_TphEmployeeEscalationAndForwardedIp_ShouldNormalizeAndCaptureCorrectly()
    {
        await using var context = CreateAuditedContext("mgr-1", "mgr@attendance.com", "203.0.113.10, 10.0.0.1");

        var dev = new Developer
        {
            FirstName = "Dev",
            LastName = "One",
            Email = "dev1@attendance.com"
        };
        context.Employees.Add(dev);
        await context.SaveChangesAsync();

        dev.FirstName = "DevUpdated";
        await context.SaveChangesAsync();

        var longLeave = new LeaveRequest
        {
            EmployeeId = 1,
            LeaveTypeId = 1,
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2026, 6, 6),
            TotalDays = 5m,
            Reason = "Extended",
            Status = RequestStatus.Pending
        };
        context.LeaveRequests.Add(longLeave);
        await context.SaveChangesAsync();

        longLeave.Status = RequestStatus.PendingExecutive;
        await context.SaveChangesAsync();

        var logs = await context.AuditLogs.OrderBy(a => a.Id).ToListAsync();
        logs.Count.ShouldBe(4);

        logs[0].EntityName.ShouldBe(nameof(Employee));
        logs[0].Action.ShouldBe("Create");
        logs[0].IpAddress.ShouldBe("203.0.113.10");

        logs[1].EntityName.ShouldBe(nameof(Employee));
        logs[1].Action.ShouldBe("Update");
        logs[1].IpAddress.ShouldBe("203.0.113.10");

        logs[3].EntityName.ShouldBe(nameof(LeaveRequest));
        logs[3].Action.ShouldBe("Approve");
        logs[3].IpAddress.ShouldBe("203.0.113.10");
    }

    [Test]
    public async Task NotificationService_NotifyAndBroadcastCheckIn_ShouldPersistAndPushViaSignalR()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var notificationRepoMock = new Mock<INotificationRepository>();
        var hubContextMock = new Mock<IHubContext<NotificationHub>>();
        var clientsMock = new Mock<IHubClients>();
        var userProxyMock = new Mock<IClientProxy>();
        var managementProxyMock = new Mock<IClientProxy>();

        clientsMock.Setup(c => c.Group("user:mgr-1")).Returns(userProxyMock.Object);
        clientsMock.Setup(c => c.Group(NotificationHub.ManagementGroup)).Returns(managementProxyMock.Object);
        hubContextMock.Setup(h => h.Clients).Returns(clientsMock.Object);

        unitOfWorkMock.Setup(u => u.Notifications).Returns(notificationRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), new LoggerFactory()).CreateMapper();
        var service = new NotificationService(
            unitOfWorkMock.Object,
            mapper,
            hubContextMock.Object,
            new Mock<ILogger<NotificationService>>().Object);

        var record = new AttendanceRecordDto
        {
            Id = 77,
            EmployeeId = 12,
            EmployeeName = "Nguyen Van A",
            ArrivalTime = DateTime.UtcNow,
            Status = "Present"
        };

        await service.BroadcastEmployeeCheckInAsync(record, directManagerUserId: "mgr-1");

        notificationRepoMock.Verify(
            r => r.AddAsync(It.Is<Notification>(n => n.UserId == "mgr-1" && n.Type == "EmployeeCheckedIn"), default),
            Times.Once);

        managementProxyMock.Verify(
            p => p.SendCoreAsync("EmployeeCheckedIn", It.Is<object?[]>(args => args.Length == 1), default),
            Times.Once);

        userProxyMock.Verify(
            p => p.SendCoreAsync("ReceiveNotification", It.Is<object?[]>(args => args.Length == 1), default),
            Times.Once);
    }

    [Test]
    public async Task NotificationService_MarkAsReadAsync_WhenDifferentUser_ShouldThrowForbidden()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var notificationRepoMock = new Mock<INotificationRepository>();

        notificationRepoMock.Setup(r => r.GetByIdAsync(5, default))
            .ReturnsAsync(new Notification { Id = 5, UserId = "owner-user", Title = "Alert", Message = "Msg" });
        unitOfWorkMock.Setup(u => u.Notifications).Returns(notificationRepoMock.Object);

        var service = new NotificationService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            new Mock<IHubContext<NotificationHub>>().Object,
            new Mock<ILogger<NotificationService>>().Object);

        await Should.ThrowAsync<ForbiddenAccessException>(() => service.MarkAsReadAsync(5, "other-user"));
    }

    [Test]
    public async Task NotificationService_BroadcastEmployeeCheckInAsync_WithDepartmentId_ShouldPushToDepartmentManagementGroup()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var hubContextMock = new Mock<IHubContext<NotificationHub>>();
        var clientsMock = new Mock<IHubClients>();
        var managementProxyMock = new Mock<IClientProxy>();
        var deptManagementProxyMock = new Mock<IClientProxy>();

        clientsMock.Setup(c => c.Group(NotificationHub.ManagementGroup)).Returns(managementProxyMock.Object);
        clientsMock.Setup(c => c.Group(NotificationHub.DepartmentManagementGroup(4))).Returns(deptManagementProxyMock.Object);
        hubContextMock.Setup(h => h.Clients).Returns(clientsMock.Object);

        var service = new NotificationService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            hubContextMock.Object,
            new Mock<ILogger<NotificationService>>().Object);

        var record = new AttendanceRecordDto
        {
            Id = 88,
            EmployeeId = 15,
            EmployeeName = "Le Thi C",
            ArrivalTime = DateTime.UtcNow,
            Status = "Present"
        };

        await service.BroadcastEmployeeCheckInAsync(record, directManagerUserId: null, departmentId: 4);

        managementProxyMock.Verify(
            p => p.SendCoreAsync("EmployeeCheckedIn", It.Is<object?[]>(args => args.Length == 1), default),
            Times.Once);

        deptManagementProxyMock.Verify(
            p => p.SendCoreAsync("EmployeeCheckedIn", It.Is<object?[]>(args => args.Length == 1), default),
            Times.Once);
    }
}
