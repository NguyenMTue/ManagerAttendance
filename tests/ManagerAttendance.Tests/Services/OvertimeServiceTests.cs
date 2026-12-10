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
public class OvertimeServiceTests
{
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;
    private Mock<IOvertimeRepository> _overtimeRepoMock;
    private Mock<IMapper> _mapperMock;
    private OvertimeService _overtimeService;

    [SetUp]
    public void SetUp()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _overtimeRepoMock = new Mock<IOvertimeRepository>();
        _mapperMock = new Mock<IMapper>();

        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Overtime).Returns(_overtimeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _mapperMock.Setup(m => m.Map<OvertimeRequestDto>(It.IsAny<OvertimeRequest>()))
            .Returns((OvertimeRequest ot) => new OvertimeRequestDto
            {
                Id = ot.Id,
                EmployeeId = ot.EmployeeId,
                WorkDate = ot.WorkDate,
                StartTime = ot.StartTime,
                EndTime = ot.EndTime,
                PlannedHours = ot.PlannedHours,
                Status = ot.Status.ToString(),
                ApproverId = ot.ApproverId
            });

        _overtimeService = new OvertimeService(_unitOfWorkMock.Object, _mapperMock.Object);
    }

    [Test]
    public async Task CreateRequestAsync_ShouldComputePlannedHoursAndSave()
    {
        var dto = new CreateOvertimeRequestDto
        {
            WorkDate = new DateOnly(2026, 12, 3),
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(20, 30),
            Reason = "Release deployment"
        };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(10, default)).ReturnsAsync(new Developer { Id = 10, IsActive = true });
        _overtimeRepoMock.Setup(r => r.HasOverlappingRequestAsync(10, dto.WorkDate, dto.StartTime, dto.EndTime, null, default)).ReturnsAsync(false);

        OvertimeRequest? saved = null;
        _overtimeRepoMock.Setup(r => r.AddAsync(It.IsAny<OvertimeRequest>(), default))
            .Callback<OvertimeRequest, CancellationToken>((req, _) =>
            {
                req.Id = 77;
                saved = req;
            })
            .Returns(Task.CompletedTask);
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(77, false, default)).ReturnsAsync(() => saved);

        var result = await _overtimeService.CreateRequestAsync(10, dto);

        result.PlannedHours.ShouldBe(2.50m);
        result.Status.ShouldBe(RequestStatus.Pending.ToString());
    }

    [Test]
    public async Task CreateRequestAsync_WhenOverlapping_ShouldThrowConflictException()
    {
        var dto = new CreateOvertimeRequestDto
        {
            WorkDate = new DateOnly(2026, 12, 3),
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(20, 0),
            Reason = "Overlap"
        };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(10, default)).ReturnsAsync(new Developer { Id = 10, IsActive = true });
        _overtimeRepoMock.Setup(r => r.HasOverlappingRequestAsync(10, dto.WorkDate, dto.StartTime, dto.EndTime, null, default)).ReturnsAsync(true);

        await Should.ThrowAsync<ConflictException>(async () =>
            await _overtimeService.CreateRequestAsync(10, dto));
    }

    [Test]
    public async Task ApproveRequestAsync_ShouldSetApprovedStatus()
    {
        var request = new OvertimeRequest { Id = 15, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(15, true, default)).ReturnsAsync(request);
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(15, false, default)).ReturnsAsync(request);

        var result = await _overtimeService.ApproveRequestAsync(15, approverEmployeeId: 2, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "OK" });

        result.Status.ShouldBe(RequestStatus.Approved.ToString());
        result.ApproverId.ShouldBe(2);
    }

    [Test]
    public async Task CancelRequestAsync_WhenOwnerPending_ShouldSetCancelled()
    {
        var request = new OvertimeRequest { Id = 16, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(16, true, default)).ReturnsAsync(request);
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(16, false, default)).ReturnsAsync(request);

        var result = await _overtimeService.CancelRequestAsync(16, callerEmployeeId: 10, isPrivilegedAdmin: false);

        result.Status.ShouldBe(RequestStatus.Cancelled.ToString());
    }

    [Test]
    public async Task ApproveRequestAsync_WhenAdminHasNoEmployeeProfile_ShouldSucceed()
    {
        var request = new OvertimeRequest { Id = 17, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(17, true, default)).ReturnsAsync(request);
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(17, false, default)).ReturnsAsync(request);

        var result = await _overtimeService.ApproveRequestAsync(17, approverEmployeeId: null, isDirectorOrAdmin: true, new ReviewRequestDto { Notes = "Admin approved" });

        result.Status.ShouldBe(RequestStatus.Approved.ToString());
        result.ApproverId.ShouldBeNull();
    }

    [Test]
    public async Task ApproveRequestAsync_WhenApproverIsRequester_ShouldThrowForbiddenAccessException()
    {
        var request = new OvertimeRequest { Id = 18, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(18, true, default)).ReturnsAsync(request);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _overtimeService.ApproveRequestAsync(18, approverEmployeeId: 10, isDirectorOrAdmin: false));
    }

    [Test]
    public async Task RejectRequestAsync_WhenPending_ShouldSetRejectedAndSaveNotes()
    {
        var request = new OvertimeRequest { Id = 19, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(19, true, default)).ReturnsAsync(request);
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(19, false, default)).ReturnsAsync(request);

        var result = await _overtimeService.RejectRequestAsync(19, approverEmployeeId: 2, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "Not scheduled" });

        result.Status.ShouldBe(RequestStatus.Rejected.ToString());
        request.ApproverNotes.ShouldBe("Not scheduled");
        result.ApproverId.ShouldBe(2);
    }

    [Test]
    public async Task CancelRequestAsync_WhenNonOwnerNonAdmin_ShouldThrowForbiddenAccessException()
    {
        var request = new OvertimeRequest { Id = 20, EmployeeId = 10, Status = RequestStatus.Pending };
        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(20, true, default)).ReturnsAsync(request);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _overtimeService.CancelRequestAsync(20, callerEmployeeId: 99, isPrivilegedAdmin: false));
    }

    [Test]
    public async Task ApproveRequestAsync_WhenScopedManagerReviewsOtherDepartment_ShouldThrowForbiddenAccessException()
    {
        var request = new OvertimeRequest
        {
            Id = 21,
            EmployeeId = 30,
            Employee = new QA { Id = 30, DepartmentId = 4, DirectManagerId = 88 },
            Status = RequestStatus.Pending
        };

        _overtimeRepoMock.Setup(r => r.GetByIdWithDetailsAsync(21, true, default)).ReturnsAsync(request);

        var managerScope = AccessScope.ManagerScoped(managerEmployeeId: 2, departmentId: 1);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await _overtimeService.ApproveRequestAsync(
                21,
                approverEmployeeId: 2,
                isDirectorOrAdmin: false,
                approverScope: managerScope));
    }
}
