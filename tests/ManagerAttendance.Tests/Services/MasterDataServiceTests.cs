using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class MasterDataServiceTests
{
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IDepartmentRepository> _departmentRepoMock;
    private Mock<IPositionRepository> _positionRepoMock;
    private Mock<IWorkShiftRepository> _workShiftRepoMock;
    private Mock<IHolidayRepository> _holidayRepoMock;
    private Mock<IMapper> _mapperMock;

    [SetUp]
    public void SetUp()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _departmentRepoMock = new Mock<IDepartmentRepository>();
        _positionRepoMock = new Mock<IPositionRepository>();
        _workShiftRepoMock = new Mock<IWorkShiftRepository>();
        _holidayRepoMock = new Mock<IHolidayRepository>();
        _mapperMock = new Mock<IMapper>();

        _unitOfWorkMock.Setup(u => u.Departments).Returns(_departmentRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Positions).Returns(_positionRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.WorkShifts).Returns(_workShiftRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Holidays).Returns(_holidayRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<WorkShiftDto>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<WorkShiftDto>>, CancellationToken>((op, ct) => op(ct));

        _mapperMock.Setup(m => m.Map<WorkShiftDto>(It.IsAny<WorkShift>()))
            .Returns((WorkShift w) => new WorkShiftDto { Id = w.Id, Code = w.Code, Name = w.Name, IsDefault = w.IsDefault });
        _mapperMock.Setup(m => m.Map<PositionDto>(It.IsAny<Position>()))
            .Returns((Position p) => new PositionDto { Id = p.Id, Code = p.Code, Name = p.Name, Level = p.Level });
        _mapperMock.Setup(m => m.Map<HolidayDto>(It.IsAny<Holiday>()))
            .Returns((Holiday h) => new HolidayDto { Id = h.Id, Name = h.Name, Date = h.Date });
    }

    [Test]
    public async Task DepartmentService_CreateAsync_WhenDuplicateCode_ShouldThrowConflictException()
    {
        var service = new DepartmentService(_unitOfWorkMock.Object, _mapperMock.Object);
        _departmentRepoMock.Setup(r => r.GetByCodeAsync("IT", default))
            .ReturnsAsync(new Department { Id = 1, Code = "IT", Name = "IT Dept" });

        await Should.ThrowAsync<ConflictException>(async () =>
            await service.CreateAsync(new CreateDepartmentDto { Code = "it", Name = "IT" }));
    }

    [Test]
    public async Task DepartmentService_DeleteAsync_WhenHasActiveEmployees_ShouldThrowConflictException()
    {
        var service = new DepartmentService(_unitOfWorkMock.Object, _mapperMock.Object);
        _departmentRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(new Department { Id = 1, Code = "IT" });
        _departmentRepoMock.Setup(r => r.HasActiveEmployeesAsync(1, default)).ReturnsAsync(true);

        await Should.ThrowAsync<ConflictException>(async () => await service.DeleteAsync(1));
        _departmentRepoMock.Verify(r => r.Remove(It.IsAny<Department>()), Times.Never);
    }

    [Test]
    public async Task PositionService_CreateAsync_ShouldNormalizeCodeAndPersist()
    {
        var service = new PositionService(_unitOfWorkMock.Object, _mapperMock.Object);
        _positionRepoMock.Setup(r => r.GetByCodeAsync("SE", default)).ReturnsAsync((Position?)null);

        var result = await service.CreateAsync(new CreatePositionDto { Code = " se ", Name = "Software Engineer", Level = 2 });

        result.Code.ShouldBe("SE");
        _positionRepoMock.Verify(r => r.AddAsync(It.Is<Position>(p => p.Code == "SE"), default), Times.Once);
    }

    [Test]
    public async Task HolidayService_CreateAsync_WhenDuplicateDate_ShouldThrowConflictException()
    {
        var service = new HolidayService(_unitOfWorkMock.Object, _mapperMock.Object);
        var date = new DateOnly(2026, 9, 2);
        _holidayRepoMock.Setup(r => r.GetByDateAsync(date, default)).ReturnsAsync(new Holiday { Id = 1, Date = date });

        await Should.ThrowAsync<ConflictException>(async () =>
            await service.CreateAsync(new CreateHolidayDto { Name = "National Day", Date = date }));
    }

    [Test]
    public async Task WorkShiftService_CreateShiftAsync_WhenIsDefaultTrue_ShouldClearPreviousDefaults()
    {
        var service = new WorkShiftService(_unitOfWorkMock.Object, _mapperMock.Object);
        _workShiftRepoMock.Setup(r => r.GetByCodeAsync("SHIFT-B", default)).ReturnsAsync((WorkShift?)null);

        var result = await service.CreateShiftAsync(new CreateWorkShiftDto
        {
            Code = "shift-b",
            Name = "Shift B",
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0),
            GracePeriodMinutes = 15,
            IsDefault = true
        });

        result.Code.ShouldBe("SHIFT-B");
        result.IsDefault.ShouldBeTrue();
        _workShiftRepoMock.Verify(r => r.ClearDefaultShiftFlagsAsync(null, default), Times.Once);
    }
}
