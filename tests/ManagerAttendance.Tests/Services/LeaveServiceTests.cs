using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class LeaveServiceTests
{
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;
    private Mock<ILeaveRepository> _leaveRepoMock;
    private Mock<IHolidayRepository> _holidayRepoMock;
    private Mock<IMapper> _mapperMock;
    private LeaveService _leaveService;

    [SetUp]
    public void SetUp()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _leaveRepoMock = new Mock<ILeaveRepository>();
        _holidayRepoMock = new Mock<IHolidayRepository>();
        _mapperMock = new Mock<IMapper>();

        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Leave).Returns(_leaveRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Holidays).Returns(_holidayRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<int>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<int>>, CancellationToken>((op, ct) => op(ct));

        _mapperMock.Setup(m => m.Map<LeaveRequestDto>(It.IsAny<LeaveRequest>()))
            .Returns((LeaveRequest lr) => new LeaveRequestDto
            {
                Id = lr.Id,
                EmployeeId = lr.EmployeeId,
                LeaveTypeId = lr.LeaveTypeId,
                StartDate = lr.StartDate,
                EndDate = lr.EndDate,
                TotalDays = lr.TotalDays,
                Reason = lr.Reason,
                Status = lr.Status.ToString(),
                ManagerApproverId = lr.ManagerApproverId,
                DirectorApproverId = lr.DirectorApproverId,
                ApproverNotes = lr.ApproverNotes
            });

        _leaveService = new LeaveService(_unitOfWorkMock.Object, _mapperMock.Object);
    }

    [Test]
    public async Task CreateRequestAsync_ShouldExcludeWeekendsAndHolidays()
    {
        // 2026-12-04 (Fri) to 2026-12-08 (Tue): Sat 5 & Sun 6 excluded; Mon 7 is Holiday -> 2 working days
        var start = new DateOnly(2026, 12, 4);
        var end = new DateOnly(2026, 12, 8);
        var employee = new Developer { Id = 1, IsActive = true };
        var leaveType = new LeaveType { Id = 1, Code = "ANNUAL", DefaultDaysPerYear = 12, RequiresBalance = true, IsActive = true };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(employee);
        _leaveRepoMock.Setup(r => r.GetLeaveTypeByIdAsync(1, default)).ReturnsAsync(leaveType);
        _holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(start, end, default))
            .ReturnsAsync([new DateOnly(2026, 12, 7)]);
        _leaveRepoMock.Setup(r => r.HasOverlappingRequestAsync(1, start, end, null, default)).ReturnsAsync(false);
        _leaveRepoMock.Setup(r => r.GetBalanceAsync(1, 1, 2026, false, default))
            .ReturnsAsync(new LeaveBalance { EmployeeId = 1, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 0m });

        LeaveRequest? captured = null;
        _leaveRepoMock.Setup(r => r.AddRequestAsync(It.IsAny<LeaveRequest>(), default))
            .Callback<LeaveRequest, CancellationToken>((req, _) =>
            {
                req.Id = 50;
                captured = req;
            })
            .Returns(Task.CompletedTask);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(50, false, default))
            .ReturnsAsync(() => captured);

        var result = await _leaveService.CreateRequestAsync(1, new CreateLeaveRequestDto
        {
            LeaveTypeId = 1,
            StartDate = start,
            EndDate = end,
            Reason = "Family trip"
        });

        result.TotalDays.ShouldBe(2m);
        result.Status.ShouldBe(RequestStatus.Pending.ToString());
    }

    [Test]
    public async Task CreateRequestAsync_WhenOverlapping_ShouldThrowConflictException()
    {
        var start = new DateOnly(2026, 12, 7);
        var end = new DateOnly(2026, 12, 8);

        _employeeRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(new Developer { Id = 1, IsActive = true });
        _leaveRepoMock.Setup(r => r.GetLeaveTypeByIdAsync(1, default)).ReturnsAsync(new LeaveType { Id = 1, IsActive = true });
        _holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(start, end, default)).ReturnsAsync([]);
        _leaveRepoMock.Setup(r => r.HasOverlappingRequestAsync(1, start, end, null, default)).ReturnsAsync(true);

        await Should.ThrowAsync<ConflictException>(async () =>
            await _leaveService.CreateRequestAsync(1, new CreateLeaveRequestDto
            {
                LeaveTypeId = 1,
                StartDate = start,
                EndDate = end,
                Reason = "Overlap"
            }));
    }

    [Test]
    public async Task ApproveRequestAsync_ShortLeave_ManagerApprovesDirectlyAndDeductsBalance()
    {
        var leaveType = new LeaveType { Id = 1, RequiresBalance = true, DefaultDaysPerYear = 12 };
        var balance = new LeaveBalance { Id = 10, EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 2m };
        var request = new LeaveRequest
        {
            Id = 100,
            EmployeeId = 5,
            LeaveTypeId = 1,
            LeaveType = leaveType,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 11),
            TotalDays = 2m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(100, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(100, false, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2026, default)).ReturnsAsync(balance);

        var result = await _leaveService.ApproveRequestAsync(100, approverEmployeeId: 2, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "Approved by manager" });

        result.Status.ShouldBe(RequestStatus.Approved.ToString());
        result.ManagerApproverId.ShouldBe(2);
        balance.UsedDays.ShouldBe(4m);
        balance.RemainingDays.ShouldBe(8m);
    }

    [Test]
    public async Task ApproveRequestAsync_LongLeave_RequiresManagerThenDirectorTwoStepApproval()
    {
        var leaveType = new LeaveType { Id = 1, RequiresBalance = true, DefaultDaysPerYear = 12 };
        var balance = new LeaveBalance { Id = 11, EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 0m };
        var request = new LeaveRequest
        {
            Id = 101,
            EmployeeId = 5,
            LeaveTypeId = 1,
            LeaveType = leaveType,
            StartDate = new DateOnly(2026, 12, 14),
            EndDate = new DateOnly(2026, 12, 18),
            TotalDays = 5m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(101, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(101, false, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2026, default)).ReturnsAsync(balance);

        // Step 1: Manager approves -> moves to PendingExecutive without deducting balance
        var step1 = await _leaveService.ApproveRequestAsync(101, approverEmployeeId: 2, isDirectorOrAdmin: false);
        step1.Status.ShouldBe(RequestStatus.PendingExecutive.ToString());
        balance.UsedDays.ShouldBe(0m);

        // Manager cannot perform final executive approval
        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _leaveService.ApproveRequestAsync(101, approverEmployeeId: 2, isDirectorOrAdmin: false));

        // Step 2: Director completes approval -> Approved + deducts 5 days
        var step2 = await _leaveService.ApproveRequestAsync(101, approverEmployeeId: 1, isDirectorOrAdmin: true, new ReviewRequestDto { Notes = "Director approved" });
        step2.Status.ShouldBe(RequestStatus.Approved.ToString());
        step2.DirectorApproverId.ShouldBe(1);
        balance.UsedDays.ShouldBe(5m);
    }

    [Test]
    public async Task ApproveRequestAsync_WhenInsufficientBalance_ShouldThrowInvalidOperationException()
    {
        var leaveType = new LeaveType { Id = 1, RequiresBalance = true, DefaultDaysPerYear = 12 };
        var balance = new LeaveBalance { Id = 12, EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 2m, UsedDays = 1m };
        var request = new LeaveRequest
        {
            Id = 102,
            EmployeeId = 5,
            LeaveTypeId = 1,
            LeaveType = leaveType,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 11),
            TotalDays = 2m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(102, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2026, default)).ReturnsAsync(balance);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await _leaveService.ApproveRequestAsync(102, approverEmployeeId: 2, isDirectorOrAdmin: false));
    }

    [Test]
    public async Task ApproveRequestAsync_WhenManagerApprovesOwnRequest_ShouldThrowForbiddenAccessException()
    {
        var request = new LeaveRequest
        {
            Id = 103,
            EmployeeId = 2,
            LeaveTypeId = 1,
            TotalDays = 1m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(103, true, default)).ReturnsAsync(request);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _leaveService.ApproveRequestAsync(103, approverEmployeeId: 2, isDirectorOrAdmin: false));
    }

    [Test]
    public async Task ApproveRequestAsync_WhenAdminHasNoEmployeeProfile_ShouldStillSucceed()
    {
        var leaveType = new LeaveType { Id = 1, RequiresBalance = true, DefaultDaysPerYear = 12 };
        var balance = new LeaveBalance { Id = 13, EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 0m };
        var request = new LeaveRequest
        {
            Id = 104,
            EmployeeId = 5,
            LeaveTypeId = 1,
            LeaveType = leaveType,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 11),
            TotalDays = 2m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(104, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(104, false, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2026, default)).ReturnsAsync(balance);

        var result = await _leaveService.ApproveRequestAsync(104, approverEmployeeId: null, isDirectorOrAdmin: true, new ReviewRequestDto { Notes = "Admin approved" });

        result.Status.ShouldBe(RequestStatus.Approved.ToString());
        result.DirectorApproverId.ShouldBeNull();
        balance.UsedDays.ShouldBe(2m);
    }

    [Test]
    public async Task ApproveRequestAsync_CrossYearLeave_ShouldDeductBalancesPerCalendarYear()
    {
        // 2026-12-30 (Wed), 2026-12-31 (Thu) => 2 days in 2026
        // 2027-01-01 (Fri - Holiday), 2027-01-02 (Sat), 2027-01-03 (Sun), 2027-01-04 (Mon) => 1 day in 2027
        var start = new DateOnly(2026, 12, 30);
        var end = new DateOnly(2027, 1, 4);
        var leaveType = new LeaveType { Id = 1, RequiresBalance = true, DefaultDaysPerYear = 12 };
        var balance2026 = new LeaveBalance { Id = 21, EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 10m };
        var balance2027 = new LeaveBalance { Id = 22, EmployeeId = 5, LeaveTypeId = 1, Year = 2027, EntitledDays = 12m, UsedDays = 0m };
        var request = new LeaveRequest
        {
            Id = 105,
            EmployeeId = 5,
            LeaveTypeId = 1,
            LeaveType = leaveType,
            StartDate = start,
            EndDate = end,
            TotalDays = 3m,
            Status = RequestStatus.Pending
        };

        _holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(start, end, default))
            .ReturnsAsync([new DateOnly(2027, 1, 1)]);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(105, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(105, false, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2026, default)).ReturnsAsync(balance2026);
        _leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, 2027, default)).ReturnsAsync(balance2027);

        var result = await _leaveService.ApproveRequestAsync(105, approverEmployeeId: 2, isDirectorOrAdmin: false);

        result.Status.ShouldBe(RequestStatus.Approved.ToString());
        balance2026.UsedDays.ShouldBe(12m);
        balance2027.UsedDays.ShouldBe(1m);
    }

    [Test]
    public async Task CreateRequestAsync_WhenOnlyWeekendsAndHolidays_ShouldThrowArgumentException()
    {
        // Sat Dec 5 & Sun Dec 6, plus Mon Dec 7 holiday => 0 working days
        var start = new DateOnly(2026, 12, 5);
        var end = new DateOnly(2026, 12, 7);

        _employeeRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(new Developer { Id = 1, IsActive = true });
        _leaveRepoMock.Setup(r => r.GetLeaveTypeByIdAsync(1, default))
            .ReturnsAsync(new LeaveType { Id = 1, IsActive = true, RequiresBalance = true, DefaultDaysPerYear = 12 });
        _holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(start, end, default))
            .ReturnsAsync([new DateOnly(2026, 12, 7)]);

        await Should.ThrowAsync<ArgumentException>(async () =>
            await _leaveService.CreateRequestAsync(1, new CreateLeaveRequestDto
            {
                LeaveTypeId = 1,
                StartDate = start,
                EndDate = end,
                Reason = "Weekend only"
            }));
    }

    [Test]
    public async Task RejectRequestAsync_WhenPending_ShouldSetRejectedAndNotDeductBalance()
    {
        var request = new LeaveRequest
        {
            Id = 106,
            EmployeeId = 5,
            LeaveTypeId = 1,
            TotalDays = 2m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(106, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(106, false, default)).ReturnsAsync(request);

        var result = await _leaveService.RejectRequestAsync(106, approverEmployeeId: 2, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "Peak sprint" });

        result.Status.ShouldBe(RequestStatus.Rejected.ToString());
        result.ApproverNotes.ShouldBe("Peak sprint");
        result.ManagerApproverId.ShouldBe(2);
        _leaveRepoMock.Verify(r => r.GetBalanceForUpdateAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), default), Times.Never);
    }

    [Test]
    public async Task RejectRequestAsync_WhenPendingExecutiveByNonDirector_ShouldThrowForbiddenAccessException()
    {
        var request = new LeaveRequest
        {
            Id = 107,
            EmployeeId = 5,
            LeaveTypeId = 1,
            TotalDays = 5m,
            Status = RequestStatus.PendingExecutive
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(107, true, default)).ReturnsAsync(request);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _leaveService.RejectRequestAsync(107, approverEmployeeId: 2, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "Manager override" }));
    }

    [Test]
    public async Task CancelRequestAsync_WhenPendingExecutiveByOwner_ShouldSetCancelled()
    {
        var request = new LeaveRequest
        {
            Id = 108,
            EmployeeId = 5,
            LeaveTypeId = 1,
            TotalDays = 5m,
            Status = RequestStatus.PendingExecutive
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(108, true, default)).ReturnsAsync(request);
        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(108, false, default)).ReturnsAsync(request);

        var result = await _leaveService.CancelRequestAsync(108, callerEmployeeId: 5, isPrivilegedAdmin: false);

        result.Status.ShouldBe(RequestStatus.Cancelled.ToString());
        _leaveRepoMock.Verify(r => r.UpdateRequest(request), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task CancelRequestAsync_WhenApproved_ShouldThrowInvalidOperationException()
    {
        var request = new LeaveRequest
        {
            Id = 109,
            EmployeeId = 5,
            LeaveTypeId = 1,
            TotalDays = 2m,
            Status = RequestStatus.Approved
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(109, true, default)).ReturnsAsync(request);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await _leaveService.CancelRequestAsync(109, callerEmployeeId: 5, isPrivilegedAdmin: false));
    }

    [Test]
    public async Task ApproveRequestAsync_WhenLockAcquisitionFails_ShouldThrowConflictException()
    {
        var lockMock = new Mock<IDistributedLockService>();
        lockMock.Setup(l => l.AcquireLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), default))
            .ReturnsAsync((IAsyncDisposable?)null);

        var svc = new LeaveService(_unitOfWorkMock.Object, _mapperMock.Object, lockMock.Object);

        await Should.ThrowAsync<ConflictException>(async () =>
            await svc.ApproveRequestAsync(110, approverEmployeeId: 2, isDirectorOrAdmin: false));
    }

    [Test]
    public async Task ApproveRequestAsync_WhenScopedManagerReviewsOtherDepartment_ShouldThrowForbiddenAccessException()
    {
        var request = new LeaveRequest
        {
            Id = 111,
            EmployeeId = 20,
            Employee = new Developer { Id = 20, DepartmentId = 5, DirectManagerId = 99 },
            LeaveTypeId = 1,
            TotalDays = 1m,
            Status = RequestStatus.Pending
        };

        _leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(111, true, default)).ReturnsAsync(request);

        var managerScope = AccessScope.ManagerScoped(managerEmployeeId: 2, departmentId: 1);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _leaveService.ApproveRequestAsync(
                111,
                approverEmployeeId: 2,
                isDirectorOrAdmin: false,
                approverScope: managerScope));
    }
}
