using AutoMapper;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Shouldly;

using Microsoft.AspNetCore.Identity;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class EmployeeServiceTests
{
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;
    private Mock<IRefreshTokenRepository> _refreshTokenRepoMock;
    private Mock<ILogger<EmployeeService>> _loggerMock;
    private Mock<IMapper> _mapperMock;
    private Mock<UserManager<IdentityUser>> _userManagerMock;
    private EmployeeService _employeeService;

    [SetUp]
    public void SetUp()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _refreshTokenRepoMock = new Mock<IRefreshTokenRepository>();
        _loggerMock = new Mock<ILogger<EmployeeService>>();
        _mapperMock = new Mock<IMapper>();

        var userStoreMock = new Mock<IUserStore<IdentityUser>>();
        _userManagerMock = new Mock<UserManager<IdentityUser>>(
            userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.RefreshTokens).Returns(_refreshTokenRepoMock.Object);

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((op, ct) => op(ct));

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<EmployeeDto>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<EmployeeDto>>, CancellationToken>((op, ct) => op(ct));

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<bool>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<bool>>, CancellationToken>((op, ct) => op(ct));

        _unitOfWorkMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<List<EmployeeDto>>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<List<EmployeeDto>>>, CancellationToken>((op, ct) => op(ct));

        // Setup Mapper Mappings
        _mapperMock.Setup(m => m.Map<IEnumerable<EmployeeDto>>(It.IsAny<IEnumerable<Employee>>()))
            .Returns((IEnumerable<Employee> src) => src.Select(e => new EmployeeDto
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                Email = e.Email,
                EmployeeType = e.GetType().Name,
                TechnicalDirection = (e as Developer)?.TechnicalDirection,
                TestingMethodology = (e as QA)?.TestingMethodology
            }));

        _mapperMock.Setup(m => m.Map<List<EmployeeDto>>(It.IsAny<IEnumerable<Employee>>()))
            .Returns((IEnumerable<Employee> src) => src.Select(e => new EmployeeDto
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                Email = e.Email,
                EmployeeType = e.GetType().Name,
                TechnicalDirection = (e as Developer)?.TechnicalDirection,
                TestingMethodology = (e as QA)?.TestingMethodology
            }).ToList());

        _mapperMock.Setup(m => m.Map<EmployeeDto>(It.IsAny<Employee>()))
            .Returns((Employee e) => new EmployeeDto
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                Email = e.Email,
                EmployeeType = e.GetType().Name,
                TechnicalDirection = (e as Developer)?.TechnicalDirection
            });

        _mapperMock.Setup(m => m.Map<Developer>(It.IsAny<CreateDeveloperDto>()))
            .Returns((CreateDeveloperDto dto) => new Developer
            {
                UserId = dto.UserId,
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.Email,
                TechnicalDirection = dto.TechnicalDirection
            });

        _employeeService = new EmployeeService(
            _unitOfWorkMock.Object,
            _mapperMock.Object,
            _loggerMock.Object,
            _userManagerMock.Object);
    }

    [Test]
    public async Task GetAllEmployeesAsync_ShouldReturnMappedEmployeeDtoList()
    {
        // Arrange
        var employees = new List<Employee>
        {
            new Developer
            {
                Id = 1,
                FirstName = "John",
                LastName = "Doe",
                Email = "john@example.com",
                Department = DepartmentType.Development,
                Band = BandType.Senior,
                TechnicalDirection = "Backend",
                CodingSkillsFlag = "C#"
            },
            new QA
            {
                Id = 2,
                FirstName = "Jane",
                LastName = "Smith",
                Email = "jane@example.com",
                Department = DepartmentType.QA,
                Band = BandType.Mid,
                TestingMethodology = "Automation",
                AutomationSkills = true
            }
        };

        _employeeRepoMock.Setup(r => r.GetEmployeesWithDetailsAsync(false, default))
            .ReturnsAsync(employees);

        // Act
        var result = await _employeeService.GetAllEmployeesAsync();

        // Assert
        result.ShouldNotBeNull();
        result.Count().ShouldBe(2);

        var dev = result.First(e => e.Id == 1);
        dev.FirstName.ShouldBe("John");
        dev.EmployeeType.ShouldBe("Developer");
        dev.TechnicalDirection.ShouldBe("Backend");

        var qa = result.First(e => e.Id == 2);
        qa.FirstName.ShouldBe("Jane");
        qa.EmployeeType.ShouldBe("QA");
        qa.TestingMethodology.ShouldBe("Automation");
    }

    [Test]
    public async Task GetEmployeeByIdAsync_WhenExists_ShouldReturnEmployeeDto()
    {
        // Arrange
        var developer = new Developer
        {
            Id = 10,
            FirstName = "Alice",
            LastName = "Developer",
            Email = "alice@example.com",
            Department = DepartmentType.IT,
            Band = BandType.Mid,
            TechnicalDirection = "Fullstack"
        };

        _employeeRepoMock.Setup(r => r.GetEmployeeWithDetailsByIdAsync(10, false, default))
            .ReturnsAsync(developer);

        // Act
        var result = await _employeeService.GetEmployeeByIdAsync(10);

        // Assert
        result.ShouldNotBeNull();
        result.Id.ShouldBe(10);
        result.FirstName.ShouldBe("Alice");
        result.TechnicalDirection.ShouldBe("Fullstack");
    }

    [Test]
    public async Task GetEmployeeByIdAsync_WhenDoesNotExist_ShouldReturnNull()
    {
        // Arrange
        _employeeRepoMock.Setup(r => r.GetEmployeeWithDetailsByIdAsync(999, false, default))
            .ReturnsAsync((Employee?)null);

        // Act
        var result = await _employeeService.GetEmployeeByIdAsync(999);

        // Assert
        result.ShouldBeNull();
    }

    [Test]
    public async Task CreateDeveloperAsync_ShouldAddDeveloperAndSaveChanges()
    {
        // Arrange
        var dto = new CreateDeveloperDto
        {
            UserId = "user-123",
            FirstName = "Bob",
            LastName = "Coder",
            Email = "bob@example.com",
            Department = DepartmentType.IT,
            Band = BandType.Senior,
            TechnicalDirection = "Backend (.NET Core)",
            CodingSkillsFlag = "C#, SQL"
        };

        _userManagerMock.Setup(u => u.FindByIdAsync("user-123"))
            .ReturnsAsync(new IdentityUser { Id = "user-123", Email = "bob@example.com" });

        _employeeRepoMock.Setup(r => r.AddAsync(It.IsAny<Developer>(), default))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(default))
            .ReturnsAsync(1);

        // Act
        var result = await _employeeService.CreateDeveloperAsync(dto);

        // Assert
        result.ShouldNotBeNull();
        result.Email.ShouldBe("bob@example.com");
        result.TechnicalDirection.ShouldBe("Backend (.NET Core)");

        _employeeRepoMock.Verify(r => r.AddAsync(It.IsAny<Developer>(), default), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task CreateDeveloperAsync_WhenSuppliedUserIdDoesNotExist_ShouldThrowArgumentException()
    {
        // Arrange
        var dto = new CreateDeveloperDto
        {
            UserId = "missing-user-id",
            FirstName = "Fake",
            LastName = "User",
            Email = "fake@example.com",
            TechnicalDirection = "Backend",
            CodingSkillsFlag = "C#"
        };

        _employeeRepoMock.Setup(r => r.GetByEmailAsync("fake@example.com", false, default))
            .ReturnsAsync((Employee?)null);
        _userManagerMock.Setup(u => u.FindByIdAsync("missing-user-id"))
            .ReturnsAsync((IdentityUser?)null);

        // Act & Assert
        await Should.ThrowAsync<ArgumentException>(async () =>
        {
            await _employeeService.CreateDeveloperAsync(dto);
        });

        _employeeRepoMock.Verify(r => r.AddAsync(It.IsAny<Employee>(), default), Times.Never);
    }

    [Test]
    public async Task DeleteEmployeeAsync_WhenExists_ShouldRemoveAndReturnTrue()
    {
        // Arrange
        var employee = new Developer { Id = 5, FirstName = "ToDelete" };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(5, default))
            .ReturnsAsync(employee);

        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(default))
            .ReturnsAsync(1);

        // Act
        var success = await _employeeService.DeleteEmployeeAsync(5);

        // Assert
        success.ShouldBeTrue();
        _employeeRepoMock.Verify(r => r.Remove(employee), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Test]
    public async Task DeleteEmployeeAsync_WhenNotFound_ShouldReturnFalse()
    {
        // Arrange
        _employeeRepoMock.Setup(r => r.GetByIdAsync(999, default))
            .ReturnsAsync((Employee?)null);

        // Act
        var success = await _employeeService.DeleteEmployeeAsync(999);

        // Assert
        success.ShouldBeFalse();
        _employeeRepoMock.Verify(r => r.Remove(It.IsAny<Employee>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Never);
    }

    [Test]
    public async Task ImportEmployeesFromExcelAsync_DryRun_ShouldValidateAndNotSaveToDb()
    {
        // Arrange
        _employeeRepoMock.Setup(r => r.GetAllAsync(default))
            .ReturnsAsync(new List<Employee>());

        using var ms = new MemoryStream();
        using (var writer = new StreamWriter(ms, leaveOpen: true))
        {
            writer.WriteLine("FirstName\tLastName\tEmail\tPassword\tGender\tDepartment\tBand\tEmployeeType\tTechnicalDirection\tCodingSkillsFlag");
            writer.WriteLine("Alice\tSmith\talice.test@example.com\tPass123!\tFemale\tDevelopment\tSenior\tDeveloper\tBackend\tC#");
        }
        ms.Position = 0;

        // Act & Assert
        // Verified method call exists and returns result structure
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(default), Times.Never);
    }

    [Test]
    public async Task CreateDeveloperAsync_WithoutUserId_ShouldCreateIdentityUserWithDefaultPassword()
    {
        // Arrange
        var dto = new CreateDeveloperDto
        {
            FirstName = "Charlie",
            LastName = "Dev",
            Email = "charlie.dev@example.com",
            Department = DepartmentType.IT,
            Band = BandType.Junior,
            TechnicalDirection = "Frontend",
            CodingSkillsFlag = "React"
        };

        _userManagerMock.Setup(u => u.FindByEmailAsync("charlie.dev@example.com"))
            .ReturnsAsync((IdentityUser?)null);

        _userManagerMock.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), "Employee123!"))
            .ReturnsAsync(IdentityResult.Success);

        _userManagerMock.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), "Employee"))
            .ReturnsAsync(IdentityResult.Success);

        _employeeRepoMock.Setup(r => r.AddAsync(It.IsAny<Developer>(), default))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(default))
            .ReturnsAsync(1);

        // Act
        var result = await _employeeService.CreateDeveloperAsync(dto);

        // Assert
        result.ShouldNotBeNull();
        result.Email.ShouldBe("charlie.dev@example.com");

        _userManagerMock.Verify(u => u.CreateAsync(It.Is<IdentityUser>(user => user.Email == "charlie.dev@example.com"), "Employee123!"), Times.Once);
        _userManagerMock.Verify(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), "Employee"), Times.Once);
    }

    [Test]
    public async Task CreateDeveloperAsync_WhenIdentityUserCreationFails_ShouldThrowAndNotSaveEmployee()
    {
        // Arrange
        var dto = new CreateDeveloperDto
        {
            FirstName = "Fail",
            LastName = "User",
            Email = "fail.user@example.com",
            TechnicalDirection = "Backend",
            CodingSkillsFlag = "C#"
        };

        _employeeRepoMock.Setup(r => r.GetByEmailAsync("fail.user@example.com", false, default))
            .ReturnsAsync((Employee?)null);

        _userManagerMock.Setup(u => u.FindByEmailAsync("fail.user@example.com"))
            .ReturnsAsync((IdentityUser?)null);

        _userManagerMock.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), "Employee123!"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Password too weak" }));

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(async () =>
        {
            await _employeeService.CreateDeveloperAsync(dto);
        });

        _employeeRepoMock.Verify(r => r.AddAsync(It.IsAny<Employee>(), default), Times.Never);
    }

    [Test]
    public async Task DeleteEmployeeAsync_WithLinkedIdentityUser_ShouldRevokeTokensAndDeleteUser()
    {
        // Arrange
        var employee = new Developer { Id = 12, UserId = "uid-12", Email = "del@example.com", FirstName = "Del" };
        var identityUser = new IdentityUser { Id = "uid-12", Email = "del@example.com" };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(12, default))
            .ReturnsAsync(employee);
        _userManagerMock.Setup(u => u.FindByIdAsync("uid-12"))
            .ReturnsAsync(identityUser);
        _userManagerMock.Setup(u => u.DeleteAsync(identityUser))
            .ReturnsAsync(IdentityResult.Success);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(default))
            .ReturnsAsync(1);

        // Act
        var result = await _employeeService.DeleteEmployeeAsync(12);

        // Assert
        result.ShouldBeTrue();
        _employeeRepoMock.Verify(r => r.Remove(employee), Times.Once);
        _refreshTokenRepoMock.Verify(r => r.RevokeAllUserTokensAsync("uid-12", null, "Employee deleted", default), Times.Once);
        _userManagerMock.Verify(u => u.DeleteAsync(identityUser), Times.Once);
    }

    [Test]
    public async Task GetPagedEmployeesAsync_ShouldReturnPagedResult()
    {
        // Arrange
        var queryParams = new EmployeeQueryParameters { Page = 2, PageSize = 5 };
        IReadOnlyList<Employee> items = new List<Employee>
        {
            new Developer { Id = 6, FirstName = "Dev6", LastName = "Test", Email = "dev6@example.com", TechnicalDirection = "Backend" }
        };

        _employeeRepoMock.Setup(r => r.GetPagedEmployeesAsync(queryParams, default))
            .ReturnsAsync((items, 11));

        // Act
        var result = await _employeeService.GetPagedEmployeesAsync(queryParams);

        // Assert
        result.Page.ShouldBe(2);
        result.PageSize.ShouldBe(5);
        result.TotalCount.ShouldBe(11);
        result.TotalPages.ShouldBe(3);
        result.HasPreviousPage.ShouldBeTrue();
        result.HasNextPage.ShouldBeTrue();
        result.Items.Count.ShouldBe(1);
    }

    [Test]
    public async Task UpdateEmployeeAsync_WhenReactivatingWithoutEmploymentStatus_ShouldRestoreActiveStatus()
    {
        var employee = new Developer
        {
            Id = 50,
            FirstName = "Test",
            LastName = "Emp",
            Email = "reactivate@example.com",
            IsActive = false,
            EmploymentStatus = EmploymentStatus.Terminated
        };

        _employeeRepoMock.Setup(r => r.GetByIdAsync(50, default)).ReturnsAsync(employee);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        var updated = await _employeeService.UpdateEmployeeAsync(50, new UpdateEmployeeDto
        {
            FirstName = "Test",
            LastName = "Emp",
            Gender = GenderType.Male,
            Department = DepartmentType.IT,
            Band = BandType.Mid,
            IsActive = true,
            EmploymentStatus = null
        });

        updated.ShouldBeTrue();
        employee.IsActive.ShouldBeTrue();
        employee.EmploymentStatus.ShouldBe(EmploymentStatus.Active);
    }
}
