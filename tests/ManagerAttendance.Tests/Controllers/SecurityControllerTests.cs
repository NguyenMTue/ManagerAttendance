using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Hangfire;
using Hangfire.Dashboard;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.Controllers;
using ManagerAttendance.DTOs;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Controllers;

[TestFixture]
public class SecurityControllerTests
{
    private Mock<IEmployeeService> _employeeServiceMock;
    private Mock<IAttendanceService> _attendanceServiceMock;
    private Mock<IReportService> _reportServiceMock;
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;

    [SetUp]
    public void SetUp()
    {
        _employeeServiceMock = new Mock<IEmployeeService>();
        _attendanceServiceMock = new Mock<IAttendanceService>();
        _reportServiceMock = new Mock<IReportService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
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

    private void SetupManagerProfile(int managerEmpId, int? departmentId)
    {
        _employeeRepoMock.Setup(r => r.GetByIdAsync(managerEmpId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Manager
            {
                Id = managerEmpId,
                DepartmentId = departmentId,
                Email = "manager@attendance.com",
                FirstName = "Mgr",
                LastName = "One"
            });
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
    public async Task EmployeeController_GetById_WhenOrgWideRole_ShouldAllowViewingOtherEmployee(string role)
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
    public async Task EmployeeController_GetById_WhenManagerRequestsSameDepartmentOrDirectSubordinate_ShouldReturnOk()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        _employeeServiceMock.Setup(s => s.GetEmployeeByIdAsync(42))
            .ReturnsAsync(new EmployeeDto { Id = 42, DepartmentId = 2, DirectManagerId = 99 });
        _employeeServiceMock.Setup(s => s.GetEmployeeByIdAsync(43))
            .ReturnsAsync(new EmployeeDto { Id = 43, DepartmentId = 5, DirectManagerId = 10 });

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        (await controller.GetById(42, CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
        (await controller.GetById(43, CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
    }

    [Test]
    public async Task EmployeeController_GetById_WhenManagerRequestsDifferentDepartment_ShouldReturnForbid()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        _employeeServiceMock.Setup(s => s.GetEmployeeByIdAsync(44))
            .ReturnsAsync(new EmployeeDto { Id = 44, DepartmentId = 3, DirectManagerId = 99 });

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetById(44, CancellationToken.None);

        result.ShouldBeOfType<ForbidResult>();
    }

    [Test]
    public async Task EmployeeController_GetAll_WhenManagerRequests_ShouldInjectManagerScope()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        EmployeeQueryParameters? captured = null;
        _employeeServiceMock.Setup(s => s.GetPagedEmployeesAsync(It.IsAny<EmployeeQueryParameters>(), default))
            .Callback<EmployeeQueryParameters, CancellationToken>((q, _) => captured = q)
            .ReturnsAsync(new PagedResult<EmployeeDto>());

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetAll(new EmployeeQueryParameters(), CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        captured.ShouldNotBeNull();
        captured.ScopedManagerId.ShouldBe(10);
        captured.ScopedDepartmentId.ShouldBe(2);
    }

    [Test]
    public async Task EmployeeController_CreateDeveloper_WhenManagerTargetsDifferentDepartment_ShouldReturnForbid()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);

        var controller = new EmployeeController(_employeeServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.CreateDeveloper(new CreateDeveloperDto
        {
            FirstName = "Dev",
            LastName = "Other",
            Email = "dev.other@attendance.com",
            DepartmentId = 99
        });

        result.ShouldBeOfType<ForbidResult>();
        _employeeServiceMock.Verify(s => s.CreateDeveloperAsync(It.IsAny<CreateDeveloperDto>()), Times.Never);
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
    public async Task AttendanceController_GetByEmployeeId_WhenOrgWideRole_ShouldAllowViewingAnyEmployee(string role)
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

    [Test]
    public async Task AttendanceController_GetByEmployeeId_WhenManagerCrossDepartment_ShouldReturnForbid()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        _employeeRepoMock.Setup(r => r.GetByIdAsync(55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Developer { Id = 55, DepartmentId = 4, DirectManagerId = 99 });

        var controller = new AttendanceController(_attendanceServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetByEmployeeId(55, CancellationToken.None);

        result.ShouldBeOfType<ForbidResult>();
        _attendanceServiceMock.Verify(s => s.GetAttendanceByEmployeeIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task AttendanceController_GetByEmployeeId_WhenManagerSameDepartment_ShouldReturnOk()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        _employeeRepoMock.Setup(r => r.GetByIdAsync(55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Developer { Id = 55, DepartmentId = 2 });
        _attendanceServiceMock.Setup(s => s.GetAttendanceByEmployeeIdAsync(55))
            .ReturnsAsync(new List<AttendanceRecordDto>());

        var controller = new AttendanceController(_attendanceServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetByEmployeeId(55, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Test]
    public async Task ReportsController_WhenManagerTargetsOtherDepartment_ShouldReturnForbid()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);

        var controller = new ReportsController(_reportServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetMonthlyTimesheet(2026, 12, departmentId: 3, employeeId: null);

        result.ShouldBeOfType<ForbidResult>();
        _reportServiceMock.Verify(
            s => s.GetMonthlyTimesheetAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<CancellationToken>(), It.IsAny<int?>(), It.IsAny<int?>()),
            Times.Never);
    }

    [Test]
    public async Task ReportsController_GetDashboardKpi_WhenManager_ShouldPassScopedManagerArguments()
    {
        SetupManagerProfile(managerEmpId: 10, departmentId: 2);
        _reportServiceMock
            .Setup(s => s.GetDashboardKpiAsync(null, null, 10, true, default, 10, 2))
            .ReturnsAsync(new DashboardKpiDto { Scope = "Department" });

        var controller = new ReportsController(_reportServiceMock.Object, _unitOfWorkMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = BuildPrincipal(AppRoles.Manager, employeeId: 10) }
            }
        };

        var result = await controller.GetDashboardKpi();

        result.ShouldBeOfType<OkObjectResult>();
        _reportServiceMock.Verify(
            s => s.GetDashboardKpiAsync(null, null, 10, true, default, 10, 2),
            Times.Once);
    }

    [Test]
    public void HangfireAdminAuthorizationFilter_ShouldValidateAdminCookieAndRejectInvalidTokens()
    {
        const string secret = "UnitTestSuperSecretKeyForHangfireCookie123456!";
        const string issuer = "ManagerAttendanceAPI";

        var services = new ServiceCollection();
        services.Configure<JwtSettings>(opts =>
        {
            opts.Secret = secret;
            opts.Issuer = issuer;
            opts.Audience = "ManagerAttendanceClients";
        });
        var provider = services.BuildServiceProvider();

        static string BuildToken(string keyStr, string tokenIssuer, string audience, string role, DateTime expires)
        {
            var notBefore = expires < DateTime.UtcNow ? expires.AddMinutes(-10) : DateTime.UtcNow.AddMinutes(-1);
            var descriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([
                    new Claim(ClaimTypes.NameIdentifier, "admin-1"),
                    new Claim(ClaimTypes.Email, "admin@attendance.com"),
                    new Claim(ClaimTypes.Role, role)
                ]),
                NotBefore = notBefore,
                IssuedAt = notBefore,
                Expires = expires,
                Issuer = tokenIssuer,
                Audience = audience,
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyStr)),
                    SecurityAlgorithms.HmacSha256Signature)
            };
            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateToken(descriptor));
        }

        var filter = new HangfireAdminAuthorizationFilter();
        var storageMock = new Mock<JobStorage>();

        // 1. Valid Admin Hangfire session cookie -> true
        var validToken = BuildToken(secret, issuer, HangfireAdminAuthorizationFilter.HangfireAudience, AppRoles.Admin, DateTime.UtcNow.AddMinutes(10));
        var validHttpContext = new DefaultHttpContext { RequestServices = provider };
        validHttpContext.Request.Headers.Cookie = $"{HangfireAdminAuthorizationFilter.HangfireSessionCookieName}={validToken}";
        filter.Authorize(new AspNetCoreDashboardContext(storageMock.Object, new DashboardOptions(), validHttpContext)).ShouldBeTrue();

        // 2. Wrong audience (normal API access token) -> false
        var wrongAudToken = BuildToken(secret, issuer, "ManagerAttendanceClients", AppRoles.Admin, DateTime.UtcNow.AddMinutes(10));
        var wrongAudContext = new DefaultHttpContext { RequestServices = provider };
        wrongAudContext.Request.Headers.Cookie = $"{HangfireAdminAuthorizationFilter.HangfireSessionCookieName}={wrongAudToken}";
        filter.Authorize(new AspNetCoreDashboardContext(storageMock.Object, new DashboardOptions(), wrongAudContext)).ShouldBeFalse();

        // 3. Non-Admin role -> false
        var nonAdminToken = BuildToken(secret, issuer, HangfireAdminAuthorizationFilter.HangfireAudience, AppRoles.Manager, DateTime.UtcNow.AddMinutes(10));
        var nonAdminContext = new DefaultHttpContext { RequestServices = provider };
        nonAdminContext.Request.Headers.Cookie = $"{HangfireAdminAuthorizationFilter.HangfireSessionCookieName}={nonAdminToken}";
        filter.Authorize(new AspNetCoreDashboardContext(storageMock.Object, new DashboardOptions(), nonAdminContext)).ShouldBeFalse();

        // 4. Expired token -> false
        var expiredToken = BuildToken(secret, issuer, HangfireAdminAuthorizationFilter.HangfireAudience, AppRoles.Admin, DateTime.UtcNow.AddMinutes(-5));
        var expiredContext = new DefaultHttpContext { RequestServices = provider };
        expiredContext.Request.Headers.Cookie = $"{HangfireAdminAuthorizationFilter.HangfireSessionCookieName}={expiredToken}";
        filter.Authorize(new AspNetCoreDashboardContext(storageMock.Object, new DashboardOptions(), expiredContext)).ShouldBeFalse();
    }
}
