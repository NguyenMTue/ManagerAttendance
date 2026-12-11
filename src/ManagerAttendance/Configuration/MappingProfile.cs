using AutoMapper;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;

namespace ManagerAttendance.Configuration;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Employee -> EmployeeDto
        CreateMap<Employee, EmployeeDto>()
            .ForMember(dest => dest.EmployeeType, opt => opt.MapFrom(src => src.GetType().Name))
            .ForMember(dest => dest.DepartmentName, opt => opt.MapFrom(src => src.DepartmentEntity != null ? src.DepartmentEntity.Name : null))
            .ForMember(dest => dest.PositionName, opt => opt.MapFrom(src => src.Position != null ? src.Position.Name : null))
            .ForMember(dest => dest.DirectManagerName, opt => opt.MapFrom(src => src.DirectManager != null ? (src.DirectManager.FirstName + " " + src.DirectManager.LastName).Trim() : null))
            .ForMember(dest => dest.TechnicalDirection, opt => opt.MapFrom(src => src is Developer ? ((Developer)src).TechnicalDirection : null))
            .ForMember(dest => dest.CodingSkillsFlag, opt => opt.MapFrom(src => src is Developer ? ((Developer)src).CodingSkillsFlag : null))
            .ForMember(dest => dest.TestingMethodology, opt => opt.MapFrom(src => src is QA ? ((QA)src).TestingMethodology : null))
            .ForMember(dest => dest.AutomationSkills, opt => opt.MapFrom(src => src is QA ? (bool?)((QA)src).AutomationSkills : null))
            .ForMember(dest => dest.ManagerType, opt => opt.MapFrom(src => src is Manager ? (ManagerType?)((Manager)src).ManagerType : null))
            .ForMember(dest => dest.ManagedDepartment, opt => opt.MapFrom(src => src is Manager ? ((Manager)src).ManagedDepartment : null));

        // Create DTOs -> Entities
        CreateMap<CreateDeveloperDto, Developer>()
            .ForMember(dest => dest.EmploymentStatus, opt => opt.MapFrom(src => src.EmploymentStatus ?? EmploymentStatus.Active));
        CreateMap<CreateQADto, QA>()
            .ForMember(dest => dest.EmploymentStatus, opt => opt.MapFrom(src => src.EmploymentStatus ?? EmploymentStatus.Active));
        CreateMap<CreateManagerDto, Manager>()
            .ForMember(dest => dest.EmploymentStatus, opt => opt.MapFrom(src => src.EmploymentStatus ?? EmploymentStatus.Active));
        CreateMap<UpdateEmployeeDto, Employee>();

        // AttendanceRecord -> AttendanceRecordDto
        CreateMap<AttendanceRecord, AttendanceRecordDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.EmployeeEmail, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.Email : string.Empty))
            .ForMember(dest => dest.WorkShiftName, opt => opt.MapFrom(src => src.WorkShift != null ? src.WorkShift.Name : null))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.Status.ToString()))
            .ForMember(dest => dest.LocationValidationStatus, opt => opt.MapFrom(src => src.LocationValidationStatus.ToString()));

        // Attendance Correction Requests
        CreateMap<AttendanceCorrectionRequest, AttendanceCorrectionRequestDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.EmployeeEmail, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.Email : string.Empty))
            .ForMember(dest => dest.CorrectionType, opt => opt.MapFrom(src => src.CorrectionType.ToString()))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.Status.ToString()))
            .ForMember(dest => dest.ApproverName, opt => opt.MapFrom(src => src.Approver != null ? (src.Approver.FirstName + " " + src.Approver.LastName).Trim() : null));

        // Office Locations
        CreateMap<OfficeLocation, OfficeLocationDto>();
        CreateMap<CreateOfficeLocationDto, OfficeLocation>();
        CreateMap<UpdateOfficeLocationDto, OfficeLocation>();

        CreateMap<CreateAttendanceDto, AttendanceRecord>();
        CreateMap<UpdateAttendanceDto, AttendanceRecord>();

        // Organization
        CreateMap<Department, DepartmentDto>()
            .ForMember(dest => dest.ManagerName, opt => opt.MapFrom(src => src.Manager != null ? (src.Manager.FirstName + " " + src.Manager.LastName).Trim() : null));
        CreateMap<Position, PositionDto>();

        // Shifts & Schedules
        CreateMap<WorkShift, WorkShiftDto>();
        CreateMap<EmployeeSchedule, EmployeeScheduleDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.WorkShiftName, opt => opt.MapFrom(src => src.WorkShift != null ? src.WorkShift.Name : string.Empty))
            .ForMember(dest => dest.ShiftStartTime, opt => opt.MapFrom(src => src.WorkShift != null ? src.WorkShift.StartTime : default))
            .ForMember(dest => dest.ShiftEndTime, opt => opt.MapFrom(src => src.WorkShift != null ? src.WorkShift.EndTime : default));

        // Holidays
        CreateMap<Holiday, HolidayDto>();

        // Leave
        CreateMap<LeaveType, LeaveTypeDto>();
        CreateMap<LeaveBalance, LeaveBalanceDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.LeaveTypeCode, opt => opt.MapFrom(src => src.LeaveType != null ? src.LeaveType.Code : string.Empty))
            .ForMember(dest => dest.LeaveTypeName, opt => opt.MapFrom(src => src.LeaveType != null ? src.LeaveType.Name : string.Empty))
            .ForMember(dest => dest.RemainingDays, opt => opt.MapFrom(src => src.EntitledDays + src.CarriedOverDays - src.UsedDays));

        CreateMap<LeaveRequest, LeaveRequestDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.EmployeeEmail, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.Email : string.Empty))
            .ForMember(dest => dest.LeaveTypeCode, opt => opt.MapFrom(src => src.LeaveType != null ? src.LeaveType.Code : string.Empty))
            .ForMember(dest => dest.LeaveTypeName, opt => opt.MapFrom(src => src.LeaveType != null ? src.LeaveType.Name : string.Empty))
            .ForMember(dest => dest.Session, opt => opt.MapFrom(src => src.Session.ToString()))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.Status.ToString()))
            .ForMember(dest => dest.ManagerApproverName, opt => opt.MapFrom(src => src.ManagerApprover != null ? (src.ManagerApprover.FirstName + " " + src.ManagerApprover.LastName).Trim() : null))
            .ForMember(dest => dest.DirectorApproverName, opt => opt.MapFrom(src => src.DirectorApprover != null ? (src.DirectorApprover.FirstName + " " + src.DirectorApprover.LastName).Trim() : null));

        // Overtime
        CreateMap<OvertimeRequest, OvertimeRequestDto>()
            .ForMember(dest => dest.EmployeeName, opt => opt.MapFrom(src => src.Employee != null ? (src.Employee.FirstName + " " + src.Employee.LastName).Trim() : string.Empty))
            .ForMember(dest => dest.EmployeeEmail, opt => opt.MapFrom(src => src.Employee != null ? src.Employee.Email : string.Empty))
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.Status.ToString()))
            .ForMember(dest => dest.ApproverName, opt => opt.MapFrom(src => src.Approver != null ? (src.Approver.FirstName + " " + src.Approver.LastName).Trim() : null));

        // Notifications & Audit Logs
        CreateMap<Notification, NotificationDto>();
        CreateMap<AuditLog, AuditLogDto>();
    }
}
