using ManagerAttendance.Common;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ManagerAttendance;

public static class DatabaseSeeder
{
    public static async Task SeedDataAsync(
        ApplicationDbContext dbContext,
        UserManager<IdentityUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        // 1. Seed Roles
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Ensure Accounts for Each Role
        // 2.1 Admin Role Account
        var adminEmail = "admin@attendance.com";
        var adminUser = await userManager.FindByEmailAsync(adminEmail);
        if (adminUser == null)
        {
            adminUser = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
            var result = await userManager.CreateAsync(adminUser, "Admin123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, AppRoles.Admin);
            }
        }

        // 2.1b Director Role Account
        var directorEmail = "director@attendance.com";
        var directorUser = await userManager.FindByEmailAsync(directorEmail);
        if (directorUser == null)
        {
            directorUser = new IdentityUser { UserName = directorEmail, Email = directorEmail, EmailConfirmed = true };
            var result = await userManager.CreateAsync(directorUser, "Director123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(directorUser, AppRoles.Director);
            }
        }

        // 2.1c HR Role Account
        var hrEmail = "hr@attendance.com";
        var hrUser = await userManager.FindByEmailAsync(hrEmail);
        if (hrUser == null)
        {
            hrUser = new IdentityUser { UserName = hrEmail, Email = hrEmail, EmailConfirmed = true };
            var result = await userManager.CreateAsync(hrUser, "Hr123456!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(hrUser, AppRoles.HR);
            }
        }

        // 2.2 Manager Role Account (IT Department Manager)
        var managerEmail = "manager.it@attendance.com";
        var managerUser = await userManager.FindByEmailAsync(managerEmail);
        if (managerUser == null)
        {
            managerUser = new IdentityUser { UserName = managerEmail, Email = managerEmail, EmailConfirmed = true };
            var result = await userManager.CreateAsync(managerUser, "Manager123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(managerUser, "Manager");
            }
        }

        // 2.3 Regular Employee Role Accounts (IT Department Staff)
        var itEmployeeSeedData = new[]
        {
            new { Email = "dev.backend@attendance.com", Password = "Employee123!", FirstName = "Nguyen", LastName = "Van A", Type = "Developer", Tech = "C# / ASP.NET Core", Skills = "C#, EF Core, SQL Server", Band = BandType.Senior },
            new { Email = "dev.frontend@attendance.com", Password = "Employee123!", FirstName = "Tran", LastName = "Thi B", Type = "Developer", Tech = "React / TypeScript", Skills = "React, Redux, Tailwind", Band = BandType.Mid },
            new { Email = "dev.fullstack@attendance.com", Password = "Employee123!", FirstName = "Le", LastName = "Van C", Type = "Developer", Tech = "Fullstack (.NET + Vue)", Skills = "ASP.NET Core, Vue.js, Docker", Band = BandType.Senior },
            new { Email = "qa.automation@attendance.com", Password = "Employee123!", FirstName = "Pham", LastName = "Thi D", Type = "QA", Tech = "Playwright / Selenium", Skills = "C#, Playwright, CI/CD", Band = BandType.Mid },
            new { Email = "qa.manual@attendance.com", Password = "Employee123!", FirstName = "Hoang", LastName = "Van E", Type = "QA", Tech = "API & UI Manual Testing", Skills = "Postman, Swagger, TestRail", Band = BandType.Junior }
        };

        var createdUserMap = new Dictionary<string, IdentityUser>();

        foreach (var empSeed in itEmployeeSeedData)
        {
            var user = await userManager.FindByEmailAsync(empSeed.Email);
            if (user == null)
            {
                user = new IdentityUser { UserName = empSeed.Email, Email = empSeed.Email, EmailConfirmed = true };
                var result = await userManager.CreateAsync(user, empSeed.Password);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(user, "Employee");
                }
            }
            createdUserMap[empSeed.Email] = user;
        }

        // 3. Seed Executive & HR Employees (Idempotent per email)
        if (directorUser != null && !await dbContext.Employees.AnyAsync(e => e.Email == directorEmail))
        {
            await dbContext.Employees.AddAsync(new Manager
            {
                UserId = directorUser.Id,
                FirstName = "Le",
                LastName = "Minh Director",
                Email = directorEmail,
                Gender = GenderType.Male,
                Department = DepartmentType.Management,
                Band = BandType.Principal,
                IsActive = true,
                ManagerType = ManagerType.General,
                ManagedDepartment = "Executive Board"
            });
            await dbContext.SaveChangesAsync();
        }

        if (hrUser != null && !await dbContext.Employees.AnyAsync(e => e.Email == hrEmail))
        {
            await dbContext.Employees.AddAsync(new Manager
            {
                UserId = hrUser.Id,
                FirstName = "Nguyen",
                LastName = "Thi HR",
                Email = hrEmail,
                Gender = GenderType.Female,
                Department = DepartmentType.HR,
                Band = BandType.Lead,
                IsActive = true,
                ManagerType = ManagerType.Operations,
                ManagedDepartment = "Human Resources"
            });
            await dbContext.SaveChangesAsync();
        }

        // 3.1 Seed IT Department Employees (Domain Entities)
        if (!await dbContext.Employees.AnyAsync(e => e.Department == DepartmentType.IT))
        {
            // Seed IT Manager Entity
            var itManagerEntity = new Manager
            {
                UserId = managerUser?.Id ?? string.Empty,
                FirstName = "Trinh",
                LastName = "Quoc Truong",
                Email = managerEmail,
                Gender = GenderType.Male,
                Department = DepartmentType.IT,
                Band = BandType.Lead,
                IsActive = true,
                ManagerType = ManagerType.Technical,
                ManagedDepartment = "IT Department"
            };
            await dbContext.Employees.AddAsync(itManagerEntity);

            // Seed IT Regular Employee Entities
            foreach (var seed in itEmployeeSeedData)
            {
                var user = createdUserMap[seed.Email];
                Employee empEntity;

                if (seed.Type == "Developer")
                {
                    empEntity = new Developer
                    {
                        UserId = user.Id,
                        FirstName = seed.FirstName,
                        LastName = seed.LastName,
                        Email = seed.Email,
                        Gender = seed.FirstName.Contains("Thi") ? GenderType.Female : GenderType.Male,
                        Department = DepartmentType.IT,
                        Band = seed.Band,
                        IsActive = true,
                        TechnicalDirection = seed.Tech,
                        CodingSkillsFlag = seed.Skills
                    };
                }
                else
                {
                    empEntity = new QA
                    {
                        UserId = user.Id,
                        FirstName = seed.FirstName,
                        LastName = seed.LastName,
                        Email = seed.Email,
                        Gender = seed.FirstName.Contains("Thi") ? GenderType.Female : GenderType.Male,
                        Department = DepartmentType.IT,
                        Band = seed.Band,
                        IsActive = true,
                        TestingMethodology = seed.Tech,
                        AutomationSkills = seed.Tech.Contains("Playwright")
                    };
                }

                await dbContext.Employees.AddAsync(empEntity);
            }

            await dbContext.SaveChangesAsync();
        }

        // 4. Seed Sample Attendance Records (Idempotent - only when AttendanceRecords is empty)
        if (!await dbContext.AttendanceRecords.AnyAsync())
        {
            var yesterday = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(-1), DateTimeKind.Utc);
            var itEmployees = await dbContext.Employees
                .Where(e => e.Department == DepartmentType.IT)
                .ToListAsync();

            foreach (var emp in itEmployees)
            {
                var isLate = emp.Id % 2 == 0;
                var arrivalTime = isLate
                    ? yesterday.AddHours(9).AddMinutes(15)  // 9:15 AM (Late)
                    : yesterday.AddHours(8).AddMinutes(30); // 8:30 AM (Present)

                var departureTime = yesterday.AddHours(17).AddMinutes(30); // 5:30 PM

                var attendanceRecord = new AttendanceRecord
                {
                    EmployeeId = emp.Id,
                    ArrivalTime = DateTime.SpecifyKind(arrivalTime, DateTimeKind.Utc),
                    DepartureTime = DateTime.SpecifyKind(departureTime, DateTimeKind.Utc),
                    Status = isLate ? AttendanceStatus.Late : AttendanceStatus.Present,
                    Notes = isLate ? "Check-in 15m late due to traffic." : "Full day worked. Checked out on time.",
                    CreatedAt = yesterday
                };

                await dbContext.AttendanceRecords.AddAsync(attendanceRecord);
            }

            await dbContext.SaveChangesAsync();
        }

        // 5. Seed HRMS Master Data (Departments, Positions, WorkShifts, LeaveTypes, Holidays, LeaveBalances)
        await SeedHrmsMasterDataAsync(dbContext);
    }

    private static async Task SeedHrmsMasterDataAsync(ApplicationDbContext dbContext)
    {
        var defaultDepartments = new[]
        {
            new Department { Code = "IT", Name = "IT Department", Description = "Information Technology & Engineering", IsActive = true },
            new Department { Code = "DEV", Name = "Software Development", Description = "Product Engineering", IsActive = true },
            new Department { Code = "QA", Name = "Quality Assurance", Description = "Testing & Release Quality", IsActive = true },
            new Department { Code = "HR", Name = "Human Resources", Description = "People Operations & Recruitment", IsActive = true },
            new Department { Code = "MGMT", Name = "Executive Management", Description = "Company Leadership", IsActive = true }
        };

        foreach (var dept in defaultDepartments)
        {
            if (!await dbContext.Departments.AnyAsync(d => d.Code == dept.Code))
            {
                await dbContext.Departments.AddAsync(dept);
            }
        }

        var defaultPositions = new[]
        {
            new Position { Code = "JR", Name = "Junior Engineer", Level = 1, IsActive = true },
            new Position { Code = "MID", Name = "Mid-Level Engineer", Level = 2, IsActive = true },
            new Position { Code = "SR", Name = "Senior Engineer", Level = 3, IsActive = true },
            new Position { Code = "LEAD", Name = "Tech / Team Lead", Level = 4, IsActive = true },
            new Position { Code = "PRIN", Name = "Principal / Architect", Level = 5, IsActive = true },
            new Position { Code = "MGR", Name = "Department Manager", Level = 6, IsActive = true },
            new Position { Code = "DIR", Name = "Director", Level = 7, IsActive = true }
        };

        foreach (var pos in defaultPositions)
        {
            if (!await dbContext.Positions.AnyAsync(p => p.Code == pos.Code))
            {
                await dbContext.Positions.AddAsync(pos);
            }
        }

        if (!await dbContext.WorkShifts.AnyAsync())
        {
            await dbContext.WorkShifts.AddRangeAsync(
                new WorkShift
                {
                    Code = "STD-OFFICE",
                    Name = "Standard Office Shift (08:30 - 17:30)",
                    StartTime = new TimeOnly(8, 30),
                    EndTime = new TimeOnly(17, 30),
                    BreakStart = new TimeOnly(12, 0),
                    BreakEnd = new TimeOnly(13, 0),
                    GracePeriodMinutes = 15,
                    IsDefault = true,
                    IsActive = true
                },
                new WorkShift
                {
                    Code = "MORNING-EARLY",
                    Name = "Early Office Shift (08:00 - 17:00)",
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(17, 0),
                    BreakStart = new TimeOnly(12, 0),
                    BreakEnd = new TimeOnly(13, 0),
                    GracePeriodMinutes = 15,
                    IsDefault = false,
                    IsActive = true
                });
        }

        if (!await dbContext.WorkShifts.AnyAsync(w => w.Code == "NIGHT-SHIFT"))
        {
            await dbContext.WorkShifts.AddAsync(new WorkShift
            {
                Code = "NIGHT-SHIFT",
                Name = "Overnight Shift (22:00 - 06:00)",
                StartTime = new TimeOnly(22, 0),
                EndTime = new TimeOnly(6, 0),
                BreakStart = new TimeOnly(2, 0),
                BreakEnd = new TimeOnly(3, 0),
                GracePeriodMinutes = 15,
                IsOvernight = true,
                IsDefault = false,
                IsActive = true
            });
        }

        if (!await dbContext.OfficeLocations.AnyAsync())
        {
            await dbContext.OfficeLocations.AddAsync(new OfficeLocation
            {
                Name = "Head Office (Ho Chi Minh)",
                Address = "District 1, Ho Chi Minh City",
                Latitude = 10.776889,
                Longitude = 106.700806,
                AllowedRadiusMeters = 500,
                AllowedIpCidrs = "127.0.0.1,::1",
                IsActive = true
            });
        }

        var defaultLeaveTypes = new[]
        {
            new LeaveType { Code = "ANNUAL", Name = "Annual Leave", Description = "Paid annual vacation leave", DefaultDaysPerYear = 12, IsPaid = true, RequiresBalance = true, IsActive = true },
            new LeaveType { Code = "SICK", Name = "Sick Leave", Description = "Medical / sick leave", DefaultDaysPerYear = 30, IsPaid = true, RequiresBalance = true, IsActive = true },
            new LeaveType { Code = "UNPAID", Name = "Unpaid Leave", Description = "Personal unpaid leave", DefaultDaysPerYear = 0, IsPaid = false, RequiresBalance = false, IsActive = true }
        };

        foreach (var lt in defaultLeaveTypes)
        {
            if (!await dbContext.LeaveTypes.AnyAsync(x => x.Code == lt.Code))
            {
                await dbContext.LeaveTypes.AddAsync(lt);
            }
        }

        var currentYear = TimeZoneHelper.CurrentVietnamTime.Year;
        var defaultHolidays = new[]
        {
            new Holiday { Name = "New Year's Day", Date = new DateOnly(currentYear, 1, 1), IsRecurringAnnually = true, Description = "Public Holiday" },
            new Holiday { Name = "Reunification Day", Date = new DateOnly(currentYear, 4, 30), IsRecurringAnnually = true, Description = "Public Holiday" },
            new Holiday { Name = "International Workers' Day", Date = new DateOnly(currentYear, 5, 1), IsRecurringAnnually = true, Description = "Public Holiday" },
            new Holiday { Name = "National Day", Date = new DateOnly(currentYear, 9, 2), IsRecurringAnnually = true, Description = "Public Holiday" }
        };

        foreach (var h in defaultHolidays)
        {
            if (!await dbContext.Holidays.AnyAsync(x => x.Date == h.Date))
            {
                await dbContext.Holidays.AddAsync(h);
            }
        }

        await dbContext.SaveChangesAsync();

        // Backfill EmployeeCode, DepartmentId, PositionId, HireDate and LeaveBalances idempotently
        var departmentsByCode = await dbContext.Departments.ToDictionaryAsync(d => d.Code);
        var positionsByCode = await dbContext.Positions.ToDictionaryAsync(p => p.Code);
        var allEmployees = await dbContext.Employees.OrderBy(e => e.Id).ToListAsync();
        var leaveTypes = await dbContext.LeaveTypes.Where(lt => lt.RequiresBalance && lt.IsActive).ToListAsync();

        bool employeesUpdated = false;
        foreach (var emp in allEmployees)
        {
            if (string.IsNullOrWhiteSpace(emp.EmployeeCode))
            {
                emp.EmployeeCode = $"EMP-{emp.Id:D4}";
                employeesUpdated = true;
            }

            if (!emp.HireDate.HasValue)
            {
                emp.HireDate = DateOnly.FromDateTime(emp.CreatedAt == default ? DateTime.UtcNow : emp.CreatedAt);
                employeesUpdated = true;
            }

            if (!emp.DepartmentId.HasValue)
            {
                var deptCode = emp.Department switch
                {
                    DepartmentType.IT => "IT",
                    DepartmentType.Development => "DEV",
                    DepartmentType.QA => "QA",
                    DepartmentType.HR => "HR",
                    DepartmentType.Management => "MGMT",
                    _ => "IT"
                };

                if (departmentsByCode.TryGetValue(deptCode, out var dept))
                {
                    emp.DepartmentId = dept.Id;
                    employeesUpdated = true;
                }
            }

            if (!emp.PositionId.HasValue)
            {
                var posCode = emp is Manager
                    ? (emp.Department == DepartmentType.Management ? "DIR" : "MGR")
                    : emp.Band switch
                    {
                        BandType.Junior => "JR",
                        BandType.Mid => "MID",
                        BandType.Senior => "SR",
                        BandType.Lead => "LEAD",
                        BandType.Principal => "PRIN",
                        _ => "JR"
                    };

                if (positionsByCode.TryGetValue(posCode, out var pos))
                {
                    emp.PositionId = pos.Id;
                    employeesUpdated = true;
                }
            }

            foreach (var lt in leaveTypes)
            {
                var hasBalance = await dbContext.LeaveBalances.AnyAsync(
                    lb => lb.EmployeeId == emp.Id && lb.LeaveTypeId == lt.Id && lb.Year == currentYear);
                if (!hasBalance)
                {
                    await dbContext.LeaveBalances.AddAsync(new LeaveBalance
                    {
                        EmployeeId = emp.Id,
                        LeaveTypeId = lt.Id,
                        Year = currentYear,
                        EntitledDays = lt.DefaultDaysPerYear,
                        UsedDays = 0m,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
            }
        }

        if (employeesUpdated)
        {
            dbContext.Employees.UpdateRange(allEmployees);
        }

        await dbContext.SaveChangesAsync();
    }
}
