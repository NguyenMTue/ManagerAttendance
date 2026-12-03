using System.Security.Claims;
using ManagerAttendance.Common;
using ManagerAttendance.Controllers;
using ManagerAttendance.DTOs;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Controllers;

[TestFixture]
public class SecurityControllerTests
{
    private Mock<IEmployeeService> _employeeServiceMock;
    private Mock<IAttendanceService> _attendanceServiceMock;
    private Mock<IUnitOfWork> _unitOfWorkMock;

    [SetUp]
    public void SetUp()
    {
        _employeeServiceMock = new Mock<IEmployeeService>();
        _attendanceServiceMock = new Mock<IAttendanceService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
    }

    private static ClaimsPrincipal BuildPrincipal(string role, int? employeeId = null, string userId = "user-1")
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };

        if (employeeId.HasValue)
        {
            claims.Add(new Claim("EmployeeId", employeeId.Value.ToString()));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Test]
    public async Task EmployeeController_GetById_WhenEmployeeRequestsAnotherEmployee_ShouldReturnForbid()
    {
        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Employee, employeeId: 5) }
            }
        };

        var result = await controller.GetById(99, CancellationToken.None);

        result.ShouldBeOfType<ForbidResult>();
        _employeeServiceMock.Verify(s => s.GetEmployeeByIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task EmployeeController_GetById_WhenEmployeeRequestsOwnId_ShouldReturnOk()
    {
        var dto = new EmployeeDto { Id = 5, FirstName = "Self", LastName = "User", Email = "self@attendance.com" };
        _employeeServiceMock.Setup(s => s.GetEmployeeByIdAsync(5)).ReturnsAsync(dto);

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Employee, employeeId: 5) }
            }
        };

        var result = await controller.GetById(5, CancellationToken.None);

        var okResult = result.ShouldBeOfType<OkObjectResult>();
        var response = okResult.Value.ShouldBeOfType<ApiResponse<EmployeeDto>>();
        response.Success.ShouldBeTrue();
        response.Data.ShouldNotBeNull();
        response.Data.Id.ShouldBe(5);
    }

    [TestCase(AppRoles.Admin)]
    [TestCase(AppRoles.Director)]
    [TestCase(AppRoles.HR)]
    [TestCase(AppRoles.Manager)]
    public async Task EmployeeController_GetById_WhenPrivilegedRole_ShouldAllowViewingOtherEmployee(string role)
    {
        var dto = new EmployeeDto { Id = 42, FirstName = "Target", LastName = "Emp", Email = "target@attendance.com" };
        _employeeServiceMock.Setup(s => s.GetEmployeeByIdAsync(42)).ReturnsAsync(dto);

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(role, employeeId: 1) }
            }
        };

        var result = await controller.GetById(42, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Test]
    public async Task AttendanceController_GetByEmployeeId_WhenEmployeeRequestsAnotherEmployee_ShouldReturnForbid()
    {
        var controller = new AttendanceController(_attendanceServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Employee, employeeId: 7) }
            }
        };

        var result = await controller.GetByEmployeeId(88, CancellationToken.None);

        result.ShouldBeOfType<ForbidResult>();
        _attendanceServiceMock.Verify(s => s.GetAttendanceByEmployeeIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task AttendanceController_GetByEmployeeId_WhenEmployeeRequestsOwnId_ShouldReturnOk()
    {
        var records = new List<AttendanceRecordDto>
        {
            new() { Id = 1, EmployeeId = 7, Status = "Present" }
        };
        _attendanceServiceMock.Setup(s => s.GetAttendanceByEmployeeIdAsync(7)).ReturnsAsync(records);

        var controller = new AttendanceController(_attendanceServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Employee, employeeId: 7) }
            }
        };

        var result = await controller.GetByEmployeeId(7, CancellationToken.None);

        var okResult = result.ShouldBeOfType<OkObjectResult>();
        var response = okResult.Value.ShouldBeOfType<ApiResponse<IEnumerable<AttendanceRecordDto>>>();
        response.Success.ShouldBeTrue();
        response.Data.ShouldNotBeNull();
        response.Data.Count().ShouldBe(1);
    }

    [TestCase(AppRoles.Admin)]
    [TestCase(AppRoles.Director)]
    [TestCase(AppRoles.HR)]
    [TestCase(AppRoles.Manager)]
    public async Task AttendanceController_GetByEmployeeId_WhenPrivilegedRole_ShouldAllowViewingAnyEmployee(string role)
    {
        _attendanceServiceMock.Setup(s => s.GetAttendanceByEmployeeIdAsync(55))
            .ReturnsAsync(new List<AttendanceRecordDto>());

        var controller = new AttendanceController(_attendanceServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(role, employeeId: 1) }
            }
        };

        var result = await controller.GetByEmployeeId(55, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }
}
