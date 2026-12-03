using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;

namespace ManagerAttendance.Services;

public class AttendanceService : IAttendanceService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ILogger<AttendanceService> _logger;

    public AttendanceService(
        IUnitOfWork unitOfWork,
        IMapper mapper,
        ILogger<AttendanceService> logger)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<IEnumerable<AttendanceRecordDto>> GetAllAttendanceAsync()
    {
        var records = await _unitOfWork.AttendanceRecords.GetAttendanceWithEmployeeDetailsAsync();
        return _mapper.Map<IEnumerable<AttendanceRecordDto>>(records);
    }

    public async Task<PagedResult<AttendanceRecordDto>> GetPagedAttendanceAsync(AttendanceQueryParameters queryParams, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, queryParams.Page);
        var pageSize = Math.Clamp(queryParams.PageSize, 1, 100);
        var (items, totalCount) = await _unitOfWork.AttendanceRecords.GetPagedAttendanceAsync(queryParams, cancellationToken);

        return new PagedResult<AttendanceRecordDto>
        {
            Items = _mapper.Map<List<AttendanceRecordDto>>(items),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AttendanceRecordDto?> GetAttendanceByIdAsync(int id)
    {
        var record = await _unitOfWork.AttendanceRecords.GetByIdAsync(id);
        if (record == null) return null;
        return _mapper.Map<AttendanceRecordDto>(record);
    }

    public async Task<IEnumerable<AttendanceRecordDto>> GetAttendanceByEmployeeIdAsync(int employeeId)
    {
        var records = await _unitOfWork.AttendanceRecords.GetAttendanceByEmployeeIdAsync(employeeId);
        return _mapper.Map<IEnumerable<AttendanceRecordDto>>(records);
    }

    public async Task<AttendanceRecordDto> CheckInAsync(CheckInDto dto)
    {
        if (!dto.EmployeeId.HasValue || dto.EmployeeId.Value <= 0)
        {
            throw new ArgumentException("Employee ID is required for check-in.");
        }

        var employeeId = dto.EmployeeId.Value;
        var employee = await _unitOfWork.Employees.GetByIdAsync(employeeId);
        if (employee == null)
        {
            throw new ArgumentException($"Employee with Id {employeeId} does not exist.");
        }

        var todayRecord = await _unitOfWork.AttendanceRecords.GetTodayAttendanceByEmployeeIdAsync(employeeId);
        if (todayRecord != null)
        {
            _logger.LogWarning("Employee Id {EmployeeId} has already checked in today.", employeeId);
            var checkInTime = TimeZoneHelper.GetVietnamTime(todayRecord.ArrivalTime).ToString("HH:mm:ss dd/MM/yyyy");
            throw new InvalidOperationException($"Tài khoản của bạn đã thực hiện điểm danh (Check-In) cho ngày hôm nay rồi (Vào lúc {checkInTime}).");
        }

        var now = DateTime.UtcNow;
        var vnTime = TimeZoneHelper.GetVietnamTime(now);
        var status = (vnTime.TimeOfDay > new TimeSpan(9, 0, 0)) 
            ? AttendanceStatus.Late 
            : AttendanceStatus.Present;

        var record = new AttendanceRecord
        {
            EmployeeId = employeeId,
            ArrivalTime = now,
            Status = status,
            Notes = dto.Notes,
            CreatedAt = now
        };

        await _unitOfWork.AttendanceRecords.AddAsync(record);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Employee Id {EmployeeId} checked in at {ArrivalTime} with status {Status}.", employeeId, now, status);

        var savedRecord = await _unitOfWork.AttendanceRecords.GetByIdAsync(record.Id);
        return _mapper.Map<AttendanceRecordDto>(savedRecord ?? record);
    }

    public async Task<AttendanceRecordDto?> CheckOutAsync(CheckOutDto dto)
    {
        if (!dto.EmployeeId.HasValue || dto.EmployeeId.Value <= 0)
        {
            throw new ArgumentException("Employee ID is required for check-out.");
        }

        var employeeId = dto.EmployeeId.Value;
        var todayRecord = await _unitOfWork.AttendanceRecords.GetTodayAttendanceByEmployeeIdAsync(employeeId, trackChanges: true);
        if (todayRecord == null)
        {
            _logger.LogWarning("CheckOut failed: No today's check-in record found for Employee Id {EmployeeId}.", employeeId);
            return null;
        }

        todayRecord.DepartureTime = DateTime.UtcNow;
        if (!string.IsNullOrEmpty(dto.Notes))
        {
            todayRecord.Notes = string.IsNullOrEmpty(todayRecord.Notes) 
                ? dto.Notes 
                : $"{todayRecord.Notes} | CheckOut Note: {dto.Notes}";
        }

        _unitOfWork.AttendanceRecords.Update(todayRecord);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Employee Id {EmployeeId} checked out at {DepartureTime}.", employeeId, todayRecord.DepartureTime);

        return _mapper.Map<AttendanceRecordDto>(todayRecord);
    }

    public async Task<bool> DeleteAttendanceAsync(int id)
    {
        var record = await _unitOfWork.AttendanceRecords.GetByIdAsync(id);
        if (record == null)
        {
            _logger.LogWarning("Delete attendance failed: Record with Id {Id} not found.", id);
            return false;
        }

        _unitOfWork.AttendanceRecords.Remove(record);
        await _unitOfWork.SaveChangesAsync();
        _logger.LogInformation("Deleted attendance record with Id: {Id}", id);
        return true;
    }
}
