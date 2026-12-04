using System.Linq.Expressions;
using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class CacheAndLockServiceTests
{
    private static RedisCacheService CreateMemoryBackedCacheService()
    {
        IDistributedCache distributedCache = new MemoryDistributedCache(
            Options.Create(new MemoryDistributedCacheOptions()));
        var logger = new Mock<ILogger<RedisCacheService>>().Object;
        return new RedisCacheService(distributedCache, logger);
    }

    [Test]
    public async Task RedisCacheService_GetOrCreateAndInvalidate_ShouldHitCacheThenEvict()
    {
        var cacheService = CreateMemoryBackedCacheService();
        var calls = 0;

        var first = await cacheService.GetOrCreateAsync(
            "test:key:1",
            _ =>
            {
                calls++;
                return Task.FromResult(new List<string> { "alpha", "beta" });
            },
            TimeSpan.FromMinutes(5));

        var second = await cacheService.GetOrCreateAsync(
            "test:key:1",
            _ =>
            {
                calls++;
                return Task.FromResult(new List<string> { "gamma" });
            },
            TimeSpan.FromMinutes(5));

        first.ShouldBe(["alpha", "beta"]);
        second.ShouldBe(["alpha", "beta"]);
        calls.ShouldBe(1);

        await cacheService.RemoveAsync("test:key:1");

        var third = await cacheService.GetOrCreateAsync(
            "test:key:1",
            _ =>
            {
                calls++;
                return Task.FromResult(new List<string> { "gamma" });
            },
            TimeSpan.FromMinutes(5));

        third.ShouldBe(["gamma"]);
        calls.ShouldBe(2);
    }

    [Test]
    public async Task DepartmentService_GetAllAndCreate_ShouldCacheReadsAndInvalidateOnWrite()
    {
        var cacheService = CreateMemoryBackedCacheService();
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var deptRepoMock = new Mock<IDepartmentRepository>();
        var mapperMock = new Mock<IMapper>();

        var entities = new List<Department>
        {
            new() { Id = 1, Code = "ENG", Name = "Engineering", IsActive = true }
        };

        deptRepoMock.Setup(r => r.GetAllWithManagerAsync(false, default)).ReturnsAsync(entities);
        deptRepoMock.Setup(r => r.GetByCodeAsync("HR", default)).ReturnsAsync((Department?)null);
        deptRepoMock.Setup(r => r.GetByIdWithManagerAsync(It.IsAny<int>(), default))
            .ReturnsAsync((int id, CancellationToken _) => new Department { Id = id, Code = "HR", Name = "Human Resources" });

        unitOfWorkMock.Setup(u => u.Departments).Returns(deptRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        mapperMock.Setup(m => m.Map<List<DepartmentDto>>(It.IsAny<IReadOnlyList<Department>>()))
            .Returns((IReadOnlyList<Department> list) =>
                list.Select(d => new DepartmentDto { Id = d.Id, Code = d.Code, Name = d.Name, IsActive = d.IsActive }).ToList());
        mapperMock.Setup(m => m.Map<DepartmentDto>(It.IsAny<Department>()))
            .Returns((Department d) => new DepartmentDto { Id = d.Id, Code = d.Code, Name = d.Name, IsActive = d.IsActive });

        var service = new DepartmentService(unitOfWorkMock.Object, mapperMock.Object, cacheService);

        var firstRead = await service.GetAllAsync();
        var secondRead = await service.GetAllAsync();

        firstRead.Count.ShouldBe(1);
        secondRead.Count.ShouldBe(1);
        deptRepoMock.Verify(r => r.GetAllWithManagerAsync(false, default), Times.Once);

        await service.CreateAsync(new CreateDepartmentDto { Code = "hr", Name = "Human Resources" });
        await service.GetAllAsync();

        deptRepoMock.Verify(r => r.GetAllWithManagerAsync(false, default), Times.Exactly(2));
    }

    [Test]
    public async Task HolidayService_UpdateDateAcrossYears_ShouldInvalidateBothYears()
    {
        var cacheService = CreateMemoryBackedCacheService();
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var holidayRepoMock = new Mock<IHolidayRepository>();
        var mapperMock = new Mock<IMapper>();

        var holiday = new Holiday { Id = 10, Name = "Year End", Date = new DateOnly(2026, 12, 31) };
        holidayRepoMock.Setup(r => r.GetByYearAsync(2026, default)).ReturnsAsync([holiday]);
        holidayRepoMock.Setup(r => r.GetByYearAsync(2027, default)).ReturnsAsync([]);
        holidayRepoMock.Setup(r => r.GetByIdAsync(10, default)).ReturnsAsync(holiday);
        holidayRepoMock.Setup(r => r.GetByDateAsync(new DateOnly(2027, 1, 1), default)).ReturnsAsync((Holiday?)null);

        unitOfWorkMock.Setup(u => u.Holidays).Returns(holidayRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        mapperMock.Setup(m => m.Map<List<HolidayDto>>(It.IsAny<IReadOnlyList<Holiday>>()))
            .Returns((IReadOnlyList<Holiday> src) => src.Select(h => new HolidayDto { Id = h.Id, Name = h.Name, Date = h.Date }).ToList());

        var service = new HolidayService(unitOfWorkMock.Object, mapperMock.Object, cacheService);

        await service.GetByYearAsync(2026);
        await service.GetByYearAsync(2027);

        await service.UpdateAsync(10, new UpdateHolidayDto
        {
            Name = "New Year",
            Date = new DateOnly(2027, 1, 1),
            IsRecurringAnnually = true
        });

        await service.GetByYearAsync(2026);
        await service.GetByYearAsync(2027);

        holidayRepoMock.Verify(r => r.GetByYearAsync(2026, default), Times.Exactly(2));
        holidayRepoMock.Verify(r => r.GetByYearAsync(2027, default), Times.Exactly(2));
    }

    [Test]
    public async Task RedisDistributedLockService_FallbackInMemory_ShouldPreventConcurrentLockAndAllowAfterDispose()
    {
        var lockService = new RedisDistributedLockService();
        var key = "lock:test:employee:1";

        await using (var firstLock = await lockService.AcquireLockAsync(key, TimeSpan.FromSeconds(10)))
        {
            firstLock.ShouldNotBeNull();

            var secondLock = await lockService.AcquireLockAsync(key, TimeSpan.FromSeconds(10));
            secondLock.ShouldBeNull();
        }

        await using var thirdLock = await lockService.AcquireLockAsync(key, TimeSpan.FromSeconds(10));
        thirdLock.ShouldNotBeNull();
    }

    [Test]
    public async Task AttendanceService_CheckInAsync_WhenLockBusy_ShouldThrowConflictException()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var empRepoMock = new Mock<IEmployeeRepository>();
        var lockServiceMock = new Mock<IDistributedLockService>();

        empRepoMock.Setup(r => r.GetByIdAsync(1, default))
            .ReturnsAsync(new Developer { Id = 1, FirstName = "A", LastName = "B", Email = "ab@attendance.com" });
        unitOfWorkMock.Setup(u => u.Employees).Returns(empRepoMock.Object);

        lockServiceMock
            .Setup(l => l.AcquireLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);

        var service = new AttendanceService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            new Mock<ILogger<AttendanceService>>().Object,
            lockServiceMock.Object);

        await Should.ThrowAsync<ConflictException>(() => service.CheckInAsync(new CheckInDto { EmployeeId = 1 }));
    }

    [Test]
    public async Task LeaveService_ApproveRequestAsync_WhenLockBusy_ShouldThrowConflictException()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var lockServiceMock = new Mock<IDistributedLockService>();

        lockServiceMock
            .Setup(l => l.AcquireLockAsync("lock:leave:approve:42", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);

        var service = new LeaveService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            lockServiceMock.Object);

        await Should.ThrowAsync<ConflictException>(() =>
            service.ApproveRequestAsync(42, approverEmployeeId: 2, isDirectorOrAdmin: false));
    }

    [Test]
    public async Task HolidayService_CreateRecurringHoliday_ShouldInvalidateMultiYearCaches()
    {
        var cacheService = CreateMemoryBackedCacheService();
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var holidayRepoMock = new Mock<IHolidayRepository>();
        var mapperMock = new Mock<IMapper>();

        var currentYear = TimeZoneHelper.CurrentVietnamTime.Year;
        var nextYear = currentYear + 1;

        holidayRepoMock.Setup(r => r.GetByYearAsync(currentYear, default)).ReturnsAsync([]);
        holidayRepoMock.Setup(r => r.GetByYearAsync(nextYear, default)).ReturnsAsync([]);
        holidayRepoMock.Setup(r => r.GetByDateAsync(new DateOnly(currentYear, 5, 1), default)).ReturnsAsync((Holiday?)null);

        unitOfWorkMock.Setup(u => u.Holidays).Returns(holidayRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        mapperMock.Setup(m => m.Map<List<HolidayDto>>(It.IsAny<IReadOnlyList<Holiday>>()))
            .Returns((IReadOnlyList<Holiday> src) => src.Select(h => new HolidayDto { Id = h.Id, Name = h.Name, Date = h.Date }).ToList());
        mapperMock.Setup(m => m.Map<HolidayDto>(It.IsAny<Holiday>()))
            .Returns((Holiday h) => new HolidayDto { Id = h.Id, Name = h.Name, Date = h.Date, IsRecurringAnnually = h.IsRecurringAnnually });

        var service = new HolidayService(unitOfWorkMock.Object, mapperMock.Object, cacheService);

        await service.GetByYearAsync(currentYear);
        await service.GetByYearAsync(nextYear);

        await service.CreateAsync(new CreateHolidayDto
        {
            Name = "May Day",
            Date = new DateOnly(currentYear, 5, 1),
            IsRecurringAnnually = true
        });

        await service.GetByYearAsync(currentYear);
        await service.GetByYearAsync(nextYear);

        holidayRepoMock.Verify(r => r.GetByYearAsync(currentYear, default), Times.Exactly(2));
        holidayRepoMock.Verify(r => r.GetByYearAsync(nextYear, default), Times.Exactly(2));
    }

    [Test]
    public async Task AttendanceService_CheckOutAsync_WhenLockBusy_ShouldThrowConflictException()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var lockServiceMock = new Mock<IDistributedLockService>();

        lockServiceMock
            .Setup(l => l.AcquireLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);

        var service = new AttendanceService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            new Mock<ILogger<AttendanceService>>().Object,
            lockServiceMock.Object);

        await Should.ThrowAsync<ConflictException>(() => service.CheckOutAsync(new CheckOutDto { EmployeeId = 1 }));
    }

    [Test]
    public async Task LeaveAndOvertimeService_CancelRequestAsync_WhenLockBusy_ShouldThrowConflictException()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var lockServiceMock = new Mock<IDistributedLockService>();

        lockServiceMock
            .Setup(l => l.AcquireLockAsync("lock:leave:approve:42", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);
        lockServiceMock
            .Setup(l => l.AcquireLockAsync("lock:overtime:approve:77", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAsyncDisposable?)null);

        var leaveService = new LeaveService(unitOfWorkMock.Object, new Mock<IMapper>().Object, lockServiceMock.Object);
        var overtimeService = new OvertimeService(unitOfWorkMock.Object, new Mock<IMapper>().Object, lockServiceMock.Object);

        await Should.ThrowAsync<ConflictException>(() =>
            leaveService.CancelRequestAsync(42, callerEmployeeId: 1, isPrivilegedAdmin: false));
        await Should.ThrowAsync<ConflictException>(() =>
            overtimeService.CancelRequestAsync(77, callerEmployeeId: 1, isPrivilegedAdmin: false));
    }

    [Test]
    public async Task AttendanceService_ProcessDailyAbsencesAsync_WhenAbsencesMarked_ShouldInvalidateDashboardKpiCaches()
    {
        var workDate = new DateOnly(2026, 12, 2); // Wednesday
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var holidayRepoMock = new Mock<IHolidayRepository>();
        var employeeRepoMock = new Mock<IEmployeeRepository>();
        var attendanceRepoMock = new Mock<IAttendanceRepository>();
        var leaveRepoMock = new Mock<ILeaveRepository>();
        var workShiftRepoMock = new Mock<IWorkShiftRepository>();
        var scheduleRepoMock = new Mock<IEmployeeScheduleRepository>();
        var cacheServiceMock = new Mock<ICacheService>();

        holidayRepoMock.Setup(r => r.IsHolidayAsync(workDate, default)).ReturnsAsync(false);
        employeeRepoMock.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Employee, bool>>>(), false, default))
            .ReturnsAsync([new Developer { Id = 9, DepartmentId = 3, IsActive = true, EmploymentStatus = EmploymentStatus.Active }]);
        attendanceRepoMock.Setup(r => r.GetEmployeeIdsWithAttendanceOnDateAsync(workDate, default)).ReturnsAsync([]);
        leaveRepoMock.Setup(r => r.GetApprovedLeaveEmployeeIdsForDateAsync(workDate, default)).ReturnsAsync([]);
        workShiftRepoMock.Setup(r => r.GetDefaultShiftAsync(default)).ReturnsAsync(new WorkShift { Id = 1 });
        scheduleRepoMock.Setup(r => r.GetEffectiveSchedulesForDateAsync(workDate, default))
            .ReturnsAsync(new Dictionary<int, EmployeeSchedule>());

        unitOfWorkMock.Setup(u => u.Holidays).Returns(holidayRepoMock.Object);
        unitOfWorkMock.Setup(u => u.Employees).Returns(employeeRepoMock.Object);
        unitOfWorkMock.Setup(u => u.AttendanceRecords).Returns(attendanceRepoMock.Object);
        unitOfWorkMock.Setup(u => u.Leave).Returns(leaveRepoMock.Object);
        unitOfWorkMock.Setup(u => u.WorkShifts).Returns(workShiftRepoMock.Object);
        unitOfWorkMock.Setup(u => u.EmployeeSchedules).Returns(scheduleRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        var service = new AttendanceService(
            unitOfWorkMock.Object,
            new Mock<IMapper>().Object,
            new Mock<ILogger<AttendanceService>>().Object,
            cacheService: cacheServiceMock.Object);

        var result = await service.ProcessDailyAbsencesAsync(workDate);

        result.MarkedAbsentCount.ShouldBe(1);
        cacheServiceMock.Verify(
            c => c.RemoveManyAsync(
                It.Is<IEnumerable<string>>(keys =>
                    keys.Contains(CacheKeys.DashboardKpi("org", workDate)) &&
                    keys.Contains(CacheKeys.DashboardKpi("emp:9", workDate)) &&
                    keys.Contains(CacheKeys.DashboardKpi("dept:3", workDate))),
                default),
            Times.Once);
    }
}
