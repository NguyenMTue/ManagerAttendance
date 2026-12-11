using AutoMapper;
using ExcelDataReader;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using Microsoft.AspNetCore.Identity;

namespace ManagerAttendance.Services;

public class EmployeeService : IEmployeeService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<EmployeeService> _logger;
    private readonly UserManager<IdentityUser> _userManager;

    public EmployeeService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<EmployeeService> logger,
        UserManager<IdentityUser> userManager)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
        _userManager = userManager;
    }

    public async Task<IEnumerable<EmployeeDto>> GetAllEmployeesAsync()
    {
        var employees = await _unitOfWork.Employees.GetEmployeesWithDetailsAsync();
        return _mapper.Map<IEnumerable<EmployeeDto>>(employees);
    }

    public async Task<PagedResult<EmployeeDto>> GetPagedEmployeesAsync(EmployeeQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.Employees.GetPagedEmployeesAsync(queryParams, cancellationToken);

        return new PagedResult<EmployeeDto>
        {
            Items = _mapper.Map<List<EmployeeDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<EmployeeDto?> GetEmployeeByIdAsync(int id)
    {
        var employee = await _unitOfWork.Employees.GetEmployeeWithDetailsByIdAsync(id);
        if (employee == null) return null;
        return _mapper.Map<EmployeeDto>(employee);
    }

    private async Task<string> EnsureUserCreatedAsync(string email, string roleName, string defaultPassword = "Employee123!")
    {
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            return existingUser.Id;
        }

        var user = new IdentityUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true
        };

        var createRes = await _userManager.CreateAsync(user, defaultPassword);
        if (!createRes.Succeeded)
        {
            var errMsg = string.Join(", ", createRes.Errors.Select(e => e.Description));
            _logger.LogError("Failed to create IdentityUser for {Email}: {Errors}", email, errMsg);
            throw new InvalidOperationException($"Failed to create Identity account for '{email}': {errMsg}");
        }

        var roleRes = await _userManager.AddToRoleAsync(user, roleName);
        if (!roleRes.Succeeded)
        {
            var roleErrMsg = string.Join(", ", roleRes.Errors.Select(e => e.Description));
            _logger.LogError("Failed to assign role {Role} to {Email}: {Errors}", roleName, email, roleErrMsg);
            throw new InvalidOperationException($"Failed to assign role '{roleName}' to '{email}': {roleErrMsg}");
        }

        return user.Id;
    }

    private async Task ValidateOrganizationLinksAsync(
        string? employeeCode,
        int? departmentId,
        int? positionId,
        int? directManagerId,
        int? selfEmployeeId = null)
    {
        if (!string.IsNullOrWhiteSpace(employeeCode))
        {
            var existingByCode = await _unitOfWork.Employees.GetByEmployeeCodeAsync(employeeCode);
            if (existingByCode != null && existingByCode.Id != selfEmployeeId)
            {
                throw new ConflictException($"Employee with code '{employeeCode}' already exists.");
            }
        }

        if (departmentId.HasValue)
        {
            var dept = await _unitOfWork.Departments.GetByIdAsync(departmentId.Value);
            if (dept == null)
            {
                throw new ArgumentException($"Department with Id {departmentId.Value} does not exist.");
            }
        }

        if (positionId.HasValue)
        {
            var pos = await _unitOfWork.Positions.GetByIdAsync(positionId.Value);
            if (pos == null)
            {
                throw new ArgumentException($"Position with Id {positionId.Value} does not exist.");
            }
        }

        if (directManagerId.HasValue)
        {
            if (selfEmployeeId.HasValue && directManagerId.Value == selfEmployeeId.Value)
            {
                throw new ArgumentException("An employee cannot be their own direct manager.");
            }

            var mgr = await _unitOfWork.Employees.GetByIdAsync(directManagerId.Value);
            if (mgr == null)
            {
                throw new ArgumentException($"DirectManager employee with Id {directManagerId.Value} does not exist.");
            }
        }
    }

    private async Task<EmployeeDto> CreateEmployeeWithAccountAsync<TEntity>(
        CreateEmployeeBaseDto dto,
        string roleName,
        Func<string, TEntity> createEntity) where TEntity : Employee
    {
        var existingEmployee = await _unitOfWork.Employees.GetByEmailAsync(dto.Email);
        if (existingEmployee != null)
        {
            throw new ConflictException($"Employee with email '{dto.Email}' already exists.");
        }

        await ValidateOrganizationLinksAsync(dto.EmployeeCode, dto.DepartmentId, dto.PositionId, dto.DirectManagerId);

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            string resolvedUserId;
            if (string.IsNullOrWhiteSpace(dto.UserId))
            {
                resolvedUserId = await EnsureUserCreatedAsync(dto.Email, roleName);
            }
            else
            {
                var existingUser = await _userManager.FindByIdAsync(dto.UserId)
                    ?? throw new ArgumentException($"Identity user with Id '{dto.UserId}' does not exist.");
                resolvedUserId = existingUser.Id;
            }

            var entity = createEntity(resolvedUserId);
            if (entity.EmploymentStatus == EmploymentStatus.Terminated)
            {
                entity.IsActive = false;
            }

            await _unitOfWork.Employees.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Created {EmployeeType} employee with Id: {Id}", typeof(TEntity).Name, entity.Id);
            return _mapper.Map<EmployeeDto>(entity);
        });
    }

    public Task<EmployeeDto> CreateDeveloperAsync(CreateDeveloperDto dto)
    {
        return CreateEmployeeWithAccountAsync(
            dto,
            AppRoles.Employee,
            resolvedUserId =>
            {
                dto.UserId = resolvedUserId;
                return _mapper.Map<Developer>(dto);
            });
    }

    public Task<EmployeeDto> CreateQAAsync(CreateQADto dto)
    {
        return CreateEmployeeWithAccountAsync(
            dto,
            AppRoles.Employee,
            resolvedUserId =>
            {
                dto.UserId = resolvedUserId;
                return _mapper.Map<QA>(dto);
            });
    }

    public Task<EmployeeDto> CreateManagerAsync(CreateManagerDto dto)
    {
        return CreateEmployeeWithAccountAsync(
            dto,
            AppRoles.Manager,
            resolvedUserId =>
            {
                dto.UserId = resolvedUserId;
                return _mapper.Map<Manager>(dto);
            });
    }

    public async Task<bool> UpdateEmployeeAsync(int id, UpdateEmployeeDto dto)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(id);
        if (employee == null)
        {
            _logger.LogWarning("Update failed: Employee with Id {Id} not found.", id);
            return false;
        }

        await ValidateOrganizationLinksAsync(dto.EmployeeCode, dto.DepartmentId, dto.PositionId, dto.DirectManagerId, id);

        if (dto.EmployeeCode != null) employee.EmployeeCode = string.IsNullOrWhiteSpace(dto.EmployeeCode) ? null : dto.EmployeeCode.Trim();
        employee.FirstName = dto.FirstName;
        employee.LastName = dto.LastName;
        employee.PhoneNumber = dto.PhoneNumber;
        employee.DateOfBirth = dto.DateOfBirth;
        employee.Address = dto.Address;
        employee.AvatarUrl = dto.AvatarUrl;
        employee.HireDate = dto.HireDate;
        employee.Gender = dto.Gender;
        employee.Department = dto.Department;
        employee.Band = dto.Band;
        employee.DepartmentId = dto.DepartmentId;
        employee.PositionId = dto.PositionId;
        employee.DirectManagerId = dto.DirectManagerId;
        if (dto.EmploymentStatus.HasValue)
        {
            employee.EmploymentStatus = dto.EmploymentStatus.Value;
            employee.IsActive = dto.EmploymentStatus.Value != EmploymentStatus.Terminated && dto.IsActive;
        }
        else
        {
            employee.IsActive = dto.IsActive;
            if (!dto.IsActive)
            {
                employee.EmploymentStatus = EmploymentStatus.Terminated;
            }
            else if (employee.EmploymentStatus == EmploymentStatus.Terminated)
            {
                employee.EmploymentStatus = EmploymentStatus.Active;
            }
        }
        employee.UpdatedAt = DateTime.UtcNow;

        if (employee is Developer dev)
        {
            if (!string.IsNullOrEmpty(dto.TechnicalDirection)) dev.TechnicalDirection = dto.TechnicalDirection;
            if (!string.IsNullOrEmpty(dto.CodingSkillsFlag)) dev.CodingSkillsFlag = dto.CodingSkillsFlag;
        }
        else if (employee is QA qa)
        {
            if (!string.IsNullOrEmpty(dto.TestingMethodology)) qa.TestingMethodology = dto.TestingMethodology;
            if (dto.AutomationSkills.HasValue) qa.AutomationSkills = dto.AutomationSkills.Value;
        }
        else if (employee is Manager mgr)
        {
            if (dto.ManagerType.HasValue) mgr.ManagerType = dto.ManagerType.Value;
            if (!string.IsNullOrEmpty(dto.ManagedDepartment)) mgr.ManagedDepartment = dto.ManagedDepartment;
        }

        _unitOfWork.Employees.Update(employee);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Updated employee with Id: {Id}", id);
        return true;
    }

    public async Task<bool> PromoteEmployeeAsync(int id, PromoteEmployeeDto dto)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(id);
        if (employee == null)
        {
            _logger.LogWarning("Promote failed: Employee with Id {Id} not found.", id);
            return false;
        }

        employee.Band = dto.Band;
        if (dto.Department.HasValue)
        {
            employee.Department = dto.Department.Value;
        }
        employee.UpdatedAt = DateTime.UtcNow;

        _unitOfWork.Employees.Update(employee);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Promoted employee Id {Id} to Band: {Band}, Department: {Department}", id, employee.Band, employee.Department);
        return true;
    }

    public async Task<bool> UpdateEmployeeStatusAsync(int id, UpdateEmployeeStatusDto dto)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(id);
        if (employee == null)
        {
            _logger.LogWarning("Update status failed: Employee with Id {Id} not found.", id);
            return false;
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (dto.EmploymentStatus.HasValue)
            {
                employee.EmploymentStatus = dto.EmploymentStatus.Value;
                employee.IsActive = dto.EmploymentStatus.Value != EmploymentStatus.Terminated && dto.IsActive;
            }
            else
            {
                employee.IsActive = dto.IsActive;
                employee.EmploymentStatus = dto.IsActive ? EmploymentStatus.Active : EmploymentStatus.Terminated;
            }
            employee.UpdatedAt = DateTime.UtcNow;

            _unitOfWork.Employees.Update(employee);

            if (!employee.IsActive && !string.IsNullOrWhiteSpace(employee.UserId))
            {
                await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(
                    employee.UserId,
                    null,
                    string.IsNullOrWhiteSpace(dto.Reason) ? "Employee deactivated" : dto.Reason,
                    ct);
            }

            await _unitOfWork.SaveChangesAsync(ct);
            _logger.LogInformation("Updated status for employee Id {Id}. IsActive: {IsActive}", id, dto.IsActive);
            return true;
        });
    }

    public async Task<bool> DeleteEmployeeAsync(int id)
    {
        var employee = await _unitOfWork.Employees.GetByIdAsync(id);
        if (employee == null)
        {
            _logger.LogWarning("Delete failed: Employee with Id {Id} not found.", id);
            return false;
        }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            IdentityUser? linkedUser = null;
            if (!string.IsNullOrWhiteSpace(employee.UserId))
            {
                linkedUser = await _userManager.FindByIdAsync(employee.UserId);
            }
            if (linkedUser == null && !string.IsNullOrWhiteSpace(employee.Email))
            {
                linkedUser = await _userManager.FindByEmailAsync(employee.Email);
            }

            _unitOfWork.Employees.Remove(employee);
            await _unitOfWork.SaveChangesAsync(ct);

            if (linkedUser != null)
            {
                await _unitOfWork.RefreshTokens.RevokeAllUserTokensAsync(linkedUser.Id, null, "Employee deleted", ct);
                await _unitOfWork.SaveChangesAsync(ct);

                var deleteUserResult = await _userManager.DeleteAsync(linkedUser);
                if (!deleteUserResult.Succeeded)
                {
                    var errMsg = string.Join("; ", deleteUserResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to delete linked Identity account for employee Id {id}: {errMsg}");
                }
            }

            _logger.LogInformation("Deleted employee with Id: {Id} and synchronized Identity account.", id);
            return true;
        });
    }

    public async Task<ExcelImportResultDto> ImportEmployeesFromExcelAsync(
        Stream excelStream,
        bool isDryRun,
        CancellationToken cancellationToken = default,
        AccessScope? callerScope = null)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

        var result = new ExcelImportResultDto
        {
            IsDryRun = isDryRun
        };

        Employee? scopedManagerEmployee = null;
        Department? scopedDepartmentEntity = null;
        if (callerScope is { IsManagerScoped: true })
        {
            if (callerScope.CallerEmployeeId.HasValue)
            {
                scopedManagerEmployee = await _unitOfWork.Employees.GetByIdAsync(callerScope.CallerEmployeeId.Value, cancellationToken);
            }
            if (callerScope.DepartmentId.HasValue)
            {
                scopedDepartmentEntity = await _unitOfWork.Departments.GetByIdAsync(callerScope.DepartmentId.Value, cancellationToken);
            }
        }

        var existingEmployees = await _unitOfWork.Employees.GetAllAsync(cancellationToken: cancellationToken);
        var existingEmailsInDb = existingEmployees.Select(e => e.Email.ToLowerInvariant()).ToHashSet();

        var emailsInFile = new HashSet<string>();
        var validEntities = new List<(Employee Entity, string Password, string Role)>();

        using var reader = ExcelReaderFactory.CreateReader(excelStream);
        if (!reader.Read())
        {
            result.Errors.Add(new ExcelRowErrorDto
            {
                RowIndex = 0,
                FieldName = "File",
                ErrorMessage = "File Excel rỗng hoặc không có dữ liệu."
            });
            return result;
        }

        var headerMap = new Dictionary<int, string>();
        for (int col = 0; col < reader.FieldCount; col++)
        {
            var headerName = reader.GetValue(col)?.ToString()?.Trim() ?? string.Empty;
            var normalized = NormalizeHeaderKey(headerName);
            if (!string.IsNullOrEmpty(normalized))
            {
                headerMap[col] = normalized;
            }
        }

        int rowIndex = 1;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            rowIndex++;

            var rowValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool hasAnyValue = false;

            for (int col = 0; col < reader.FieldCount; col++)
            {
                if (headerMap.TryGetValue(col, out var key))
                {
                    var rawVal = reader.GetValue(col)?.ToString()?.Trim() ?? string.Empty;
                    rowValues[key] = rawVal;
                    if (!string.IsNullOrEmpty(rawVal)) hasAnyValue = true;
                }
            }

            if (!hasAnyValue) continue;

            result.TotalRows++;
            var rowErrors = new List<ExcelRowErrorDto>();

            rowValues.TryGetValue("FirstName", out var firstName);
            rowValues.TryGetValue("LastName", out var lastName);

            if (string.IsNullOrWhiteSpace(firstName))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "FirstName", ErrorMessage = "Họ và tên đệm không được để trống." });
            }
            if (string.IsNullOrWhiteSpace(lastName))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "LastName", ErrorMessage = "Tên không được để trống." });
            }

            rowValues.TryGetValue("Email", out var email);
            email = email?.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Email", ErrorMessage = "Email không được để trống." });
            }
            else
            {
                var lowerEmail = email.ToLowerInvariant();
                if (!email.Contains('@') || !email.Contains('.'))
                {
                    rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Email", ErrorMessage = "Email không hợp lệ.", RawData = email });
                }
                else if (emailsInFile.Contains(lowerEmail))
                {
                    rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Email", ErrorMessage = "Email trùng lặp trong cùng file Excel.", RawData = email });
                }
                else if (existingEmailsInDb.Contains(lowerEmail))
                {
                    rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Email", ErrorMessage = "Email đã tồn tại trong cơ sở dữ liệu hệ thống.", RawData = email });
                }
                else
                {
                    emailsInFile.Add(lowerEmail);
                }
            }

            rowValues.TryGetValue("Password", out var password);
            password = password?.Trim();
            if (string.IsNullOrWhiteSpace(password))
            {
                password = "Employee123!";
            }
            else if (password.Length < 6)
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Password", ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự.", RawData = password });
            }

            rowValues.TryGetValue("Gender", out var genderStr);
            if (!TryParseGender(genderStr, out GenderType gender))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Gender", ErrorMessage = $"Giới tính '{genderStr}' không hợp lệ (hợp lệ: Male, Female, Other).", RawData = genderStr ?? string.Empty });
            }

            rowValues.TryGetValue("Department", out var deptStr);
            if (!TryParseDepartment(deptStr, out DepartmentType dept))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Department", ErrorMessage = $"Phòng ban '{deptStr}' không hợp lệ.", RawData = deptStr ?? string.Empty });
            }
            else if (callerScope is { IsManagerScoped: true })
            {
                var allowedDepartmentType = ResolveDepartmentTypeForManager(scopedManagerEmployee, scopedDepartmentEntity);
                if (string.IsNullOrWhiteSpace(deptStr))
                {
                    if (allowedDepartmentType.HasValue)
                    {
                        dept = allowedDepartmentType.Value;
                    }
                }
                else if (allowedDepartmentType.HasValue && dept != allowedDepartmentType.Value)
                {
                    rowErrors.Add(new ExcelRowErrorDto
                    {
                        RowIndex = rowIndex,
                        FieldName = "Department",
                        ErrorMessage = "Bạn chỉ có quyền import nhân viên thuộc phòng ban mình quản lý.",
                        RawData = deptStr
                    });
                }
            }

            rowValues.TryGetValue("Band", out var bandStr);
            if (!TryParseBand(bandStr, out BandType band))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "Band", ErrorMessage = $"Cấp bậc '{bandStr}' không hợp lệ.", RawData = bandStr ?? string.Empty });
            }

            rowValues.TryGetValue("EmployeeType", out var empType);
            if (string.IsNullOrWhiteSpace(empType))
            {
                rowErrors.Add(new ExcelRowErrorDto { RowIndex = rowIndex, FieldName = "EmployeeType", ErrorMessage = "Loại nhân viên không được để trống (hợp lệ: Developer, QA, Manager)." });
            }

            if (rowErrors.Any())
            {
                result.Errors.AddRange(rowErrors);
                continue;
            }

            Employee entity;
            string roleName = AppRoles.Employee;

            var empTypeLower = empType!.Trim().ToLowerInvariant();
            if (empTypeLower == "developer" || empTypeLower == "dev")
            {
                rowValues.TryGetValue("TechnicalDirection", out var tech);
                rowValues.TryGetValue("CodingSkillsFlag", out var skills);

                entity = new Developer
                {
                    FirstName = firstName!,
                    LastName = lastName!,
                    Email = email!,
                    Gender = gender,
                    Department = dept,
                    Band = band,
                    IsActive = true,
                    TechnicalDirection = string.IsNullOrWhiteSpace(tech) ? "Backend" : tech,
                    CodingSkillsFlag = string.IsNullOrWhiteSpace(skills) ? "C#" : skills
                };
            }
            else if (empTypeLower == "qa")
            {
                rowValues.TryGetValue("TestingMethodology", out var method);
                rowValues.TryGetValue("AutomationSkills", out var autoStr);

                bool autoSkills = autoStr?.ToLowerInvariant() == "true" || autoStr == "1";

                entity = new QA
                {
                    FirstName = firstName!,
                    LastName = lastName!,
                    Email = email!,
                    Gender = gender,
                    Department = dept,
                    Band = band,
                    IsActive = true,
                    TestingMethodology = string.IsNullOrWhiteSpace(method) ? "Manual" : method,
                    AutomationSkills = autoSkills
                };
            }
            else if (empTypeLower == "manager" || empTypeLower == "mgr")
            {
                rowValues.TryGetValue("ManagerType", out var mgrTypeStr);
                rowValues.TryGetValue("ManagedDepartment", out var managedDept);

                if (!TryParseManagerType(mgrTypeStr, out ManagerType mgrType))
                {
                    mgrType = ManagerType.Technical;
                }

                roleName = AppRoles.Manager;
                entity = new Manager
                {
                    FirstName = firstName!,
                    LastName = lastName!,
                    Email = email!,
                    Gender = gender,
                    Department = dept,
                    Band = band,
                    IsActive = true,
                    ManagerType = mgrType,
                    ManagedDepartment = string.IsNullOrWhiteSpace(managedDept) ? "Software Engineering" : managedDept
                };
            }
            else
            {
                result.Errors.Add(new ExcelRowErrorDto
                {
                    RowIndex = rowIndex,
                    FieldName = "EmployeeType",
                    ErrorMessage = $"Loại nhân viên '{empType}' không hợp lệ (chấp nhận: Developer, QA, Manager).",
                    RawData = empType ?? string.Empty
                });
                continue;
            }

            if (callerScope is { IsManagerScoped: true })
            {
                entity.DepartmentId = callerScope.DepartmentId;
                entity.DirectManagerId = callerScope.CallerEmployeeId;
            }

            validEntities.Add((entity, password!, roleName));
        }

        result.ErrorCount = result.Errors.Select(e => e.RowIndex).Distinct().Count();
        result.SuccessCount = validEntities.Count;

        if (isDryRun)
        {
            _logger.LogInformation("Dry-Run Excel Import completed. Total: {Total}, Valid: {Success}, Errors: {ErrorCount}", result.TotalRows, result.SuccessCount, result.ErrorCount);
            result.ImportedEmployees = validEntities.Select(v => _mapper.Map<EmployeeDto>(v.Entity)).ToList();
            return result;
        }

        if (validEntities.Any())
        {
            var importedDtos = await _unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var dtos = new List<EmployeeDto>();
                foreach (var item in validEntities)
                {
                    ct.ThrowIfCancellationRequested();
                    item.Entity.UserId = await EnsureUserCreatedAsync(item.Entity.Email, item.Role, item.Password);
                    await _unitOfWork.Employees.AddAsync(item.Entity, ct);
                }

                await _unitOfWork.SaveChangesAsync(ct);

                foreach (var item in validEntities)
                {
                    dtos.Add(_mapper.Map<EmployeeDto>(item.Entity));
                }

                return dtos;
            }, cancellationToken);

            result.ImportedEmployees = importedDtos;
            _logger.LogInformation("Successfully bulk imported {Count} employees to database from Excel in transaction.", result.ImportedEmployees.Count);
        }

        return result;
    }

    private static string NormalizeHeaderKey(string header)
    {
        if (string.IsNullOrWhiteSpace(header)) return string.Empty;
        var cleaned = header.Trim().ToLowerInvariant().Replace("_", "").Replace(" ", "").Replace("-", "");

        if (cleaned.Contains("firstname") || cleaned.Contains("họvàtênđệm") || cleaned.Contains("họvàtênlót")) return "FirstName";
        if (cleaned.Contains("lastname") || cleaned == "tên") return "LastName";
        if (cleaned.Contains("email")) return "Email";
        if (cleaned.Contains("password") || cleaned.Contains("mậtkhẩu")) return "Password";
        if (cleaned.Contains("gender") || cleaned.Contains("giớitính")) return "Gender";
        if (cleaned.Contains("department") && !cleaned.Contains("managed")) return "Department";
        if (cleaned == "phòngban") return "Department";
        if (cleaned.Contains("band") || cleaned.Contains("cấpbậc")) return "Band";
        if (cleaned.Contains("employeetype") || cleaned.Contains("loạinhânviên") || cleaned == "role") return "EmployeeType";
        if (cleaned.Contains("managertype") && !cleaned.Contains("title")) return "ManagerType";
        if (cleaned.Contains("technical") || cleaned.Contains("chuyênmôn") || cleaned.Contains("kỹthuật")) return "TechnicalDirection";
        if (cleaned.Contains("coding") || cleaned.Contains("kỹnănglậptrình") || cleaned.Contains("kỹnăngcode")) return "CodingSkillsFlag";
        if (cleaned.Contains("testing") || cleaned.Contains("kiểmthử")) return "TestingMethodology";
        if (cleaned.Contains("automation") || cleaned.Contains("tựđộnghóa")) return "AutomationSkills";
        if (cleaned.Contains("managertitle") || cleaned.Contains("loạiquảnlý")) return "ManagerType";
        if (cleaned.Contains("manageddepartment") || cleaned.Contains("phòngbanquảnlý")) return "ManagedDepartment";

        return string.Empty;
    }

    private static bool TryParseGender(string? val, out GenderType gender)
    {
        gender = GenderType.Male;
        if (string.IsNullOrWhiteSpace(val)) return true;
        if (Enum.TryParse<GenderType>(val, true, out gender)) return true;

        var lower = val.Trim().ToLowerInvariant();
        if (lower.Contains("nam") || lower == "male" || lower == "1") { gender = GenderType.Male; return true; }
        if (lower.Contains("nữ") || lower == "female" || lower == "2") { gender = GenderType.Female; return true; }
        if (lower.Contains("khác") || lower == "other" || lower == "3") { gender = GenderType.Other; return true; }

        return false;
    }

    private static bool TryParseDepartment(string? val, out DepartmentType dept)
    {
        dept = DepartmentType.Development;
        if (string.IsNullOrWhiteSpace(val)) return true;
        if (Enum.TryParse<DepartmentType>(val, true, out dept)) return true;

        var lower = val.Trim().ToLowerInvariant();
        if (lower.Contains("dev") || lower.Contains("phát triển")) { dept = DepartmentType.Development; return true; }
        if (lower.Contains("qa") || lower.Contains("kiểm thử")) { dept = DepartmentType.QA; return true; }
        if (lower.Contains("manage") || lower.Contains("quản lý")) { dept = DepartmentType.Management; return true; }
        if (lower.Contains("hr") || lower.Contains("nhân sự")) { dept = DepartmentType.HR; return true; }
        if (lower.Contains("it") || lower.Contains("công nghệ")) { dept = DepartmentType.IT; return true; }
        if (lower.Contains("finance") || lower.Contains("tài chính")) { dept = DepartmentType.Finance; return true; }
        if (lower.Contains("sales") || lower.Contains("bán hàng")) { dept = DepartmentType.Sales; return true; }
        if (lower.Contains("marketing") || lower.Contains("thị trường")) { dept = DepartmentType.Marketing; return true; }

        return false;
    }

    private static bool TryParseBand(string? val, out BandType band)
    {
        band = BandType.Junior;
        if (string.IsNullOrWhiteSpace(val)) return true;
        if (Enum.TryParse<BandType>(val, true, out band)) return true;

        var lower = val.Trim().ToLowerInvariant();
        if (lower.Contains("intern") || lower == "0") { band = BandType.Junior; return true; }
        if (lower.Contains("junior") || lower == "1") { band = BandType.Junior; return true; }
        if (lower.Contains("mid") || lower == "2") { band = BandType.Mid; return true; }
        if (lower.Contains("senior") || lower == "3") { band = BandType.Senior; return true; }
        if (lower.Contains("lead") || lower == "4") { band = BandType.Lead; return true; }
        if (lower.Contains("principal") || lower == "5") { band = BandType.Principal; return true; }

        return false;
    }

    private static bool TryParseManagerType(string? val, out ManagerType mgrType)
    {
        mgrType = ManagerType.Technical;
        if (string.IsNullOrWhiteSpace(val)) return true;
        if (Enum.TryParse<ManagerType>(val, true, out mgrType)) return true;

        var lower = val.Trim().ToLowerInvariant();
        if (lower.Contains("tech") || lower == "1") { mgrType = ManagerType.Technical; return true; }
        if (lower.Contains("proj") || lower == "2") { mgrType = ManagerType.Project; return true; }
        if (lower.Contains("oper") || lower == "3") { mgrType = ManagerType.Operations; return true; }
        if (lower.Contains("gen") || lower == "4") { mgrType = ManagerType.General; return true; }

        return false;
    }

    private static DepartmentType? ResolveDepartmentTypeForManager(Employee? managerEmployee, Department? departmentEntity)
    {
        if (departmentEntity != null && !string.IsNullOrWhiteSpace(departmentEntity.Code))
        {
            var code = departmentEntity.Code.Trim().ToUpperInvariant();
            return code switch
            {
                "IT" => DepartmentType.IT,
                "DEV" or "DEVELOPMENT" => DepartmentType.Development,
                "QA" => DepartmentType.QA,
                "HR" => DepartmentType.HR,
                "MGMT" or "MANAGEMENT" => DepartmentType.Management,
                "FIN" or "FINANCE" => DepartmentType.Finance,
                "SALES" => DepartmentType.Sales,
                "MKT" or "MARKETING" => DepartmentType.Marketing,
                _ => managerEmployee?.Department
            };
        }

        return managerEmployee?.Department;
    }
}
