export type RoleType = 'Admin' | 'Director' | 'HR' | 'Manager' | 'Employee';

export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T;
  errors?: string[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export type AttendanceStatus = 'Present' | 'Late' | 'LeftEarly' | 'Absent';
export type LocationValidationStatus = 'NotRequired' | 'Verified' | 'OutsideGeofence' | 'UntrustedIp' | 'NotProvided';
export type CorrectionType = 'ForgotCheckIn' | 'ForgotCheckOut' | 'WrongTime' | 'MissingRecord';
export type LeaveSession = 'FullDay' | 'Morning' | 'Afternoon';
export type EmploymentStatus = 'Active' | 'Probation' | 'Terminated';
export type RequestStatus = 'Pending' | 'PendingExecutive' | 'Approved' | 'Rejected' | 'Cancelled';
export type BandType = 'Junior' | 'Mid' | 'Senior' | 'Lead' | 'Principal';
export type DepartmentType = 'Development' | 'QA' | 'Management' | 'HR' | 'IT' | 'Finance' | 'Sales' | 'Marketing';
export type GenderType = 'Male' | 'Female' | 'Other';
export type ManagerType = 'Technical' | 'Project' | 'Operations' | 'General';
export type DayOfWeekName = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface User {
  id: string;
  email: string;
  role: RoleType;
  roles?: string[];
  employeeId?: number;
  firstName?: string;
  lastName?: string;
}

export interface CurrentUserDto {
  userId: string;
  email: string;
  role: RoleType | string;
  roles: string[];
  employeeId?: number | null;
  firstName?: string | null;
  lastName?: string | null;
  department?: string | null;
  band?: string | null;
  employeeType?: string | null;
  isActive: boolean;
}

export interface AuthResponseDto {
  token: string;
  refreshToken: string;
  email: string;
  role: RoleType | string;
  roles: string[];
  expiration: string;
  refreshTokenExpiration: string;
  userId: string;
  employeeId?: number | null;
}

export interface LoginDto {
  email: string;
  password: string;
}

export interface RegisterDto {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
  gender?: GenderType;
  department?: DepartmentType;
  band?: BandType;
  employeeType?: 'Developer' | 'QA';
}

export interface ChangePasswordDto {
  currentPassword: string;
  newPassword: string;
  confirmNewPassword: string;
}

export interface AttendanceRecordDto {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeEmail: string;
  workShiftId?: number | null;
  workShiftName?: string | null;
  arrivalTime: string;
  departureTime?: string | null;
  status: AttendanceStatus | string;
  lateMinutes: number;
  earlyLeaveMinutes: number;
  workingHours: number;
  overtimeHours: number;
  notes?: string | null;
  checkInIp?: string | null;
  checkInLatitude?: number | null;
  checkInLongitude?: number | null;
  checkOutIp?: string | null;
  checkOutLatitude?: number | null;
  checkOutLongitude?: number | null;
  locationValidationStatus: LocationValidationStatus | string;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CheckInDto {
  employeeId?: number;
  notes?: string;
  latitude?: number;
  longitude?: number;
  deviceInfo?: string;
}

export interface CheckOutDto {
  employeeId?: number;
  notes?: string;
  latitude?: number;
  longitude?: number;
  deviceInfo?: string;
}

export interface UpdateAttendanceDto {
  arrivalTime: string;
  departureTime?: string | null;
  status?: AttendanceStatus | null;
  workShiftId?: number | null;
  notes?: string;
  auditReason?: string;
  recalculateMetrics: boolean;
}

export interface OfficeLocationDto {
  id: number;
  name: string;
  address?: string | null;
  latitude: number;
  longitude: number;
  allowedRadiusMeters: number;
  allowedIpCidrs?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateOfficeLocationDto {
  name: string;
  address?: string;
  latitude: number;
  longitude: number;
  allowedRadiusMeters: number;
  allowedIpCidrs?: string;
}

export interface UpdateOfficeLocationDto extends CreateOfficeLocationDto {
  isActive: boolean;
}

export interface AttendanceCorrectionRequestDto {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeEmail: string;
  attendanceRecordId?: number | null;
  targetDate: string;
  requestedArrivalTime?: string | null;
  requestedDepartureTime?: string | null;
  correctionType: CorrectionType | string;
  reason: string;
  status: RequestStatus | string;
  approverId?: number | null;
  approverName?: string | null;
  approvedAt?: string | null;
  approverNotes?: string | null;
  createdAt: string;
}

export interface CreateAttendanceCorrectionDto {
  targetDate: string;
  correctionType: CorrectionType;
  requestedArrivalTime?: string | null;
  requestedDepartureTime?: string | null;
  reason: string;
}

export interface AttendanceCorrectionQueryParameters {
  page?: number;
  pageSize?: number;
  employeeId?: number;
  status?: RequestStatus | '';
  correctionType?: CorrectionType | '';
  fromDate?: string;
  toDate?: string;
}

export interface AttendanceQueryParameters {
  page?: number;
  pageSize?: number;
  search?: string;
  employeeId?: number;
  status?: AttendanceStatus | '';
  fromDate?: string;
  toDate?: string;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
}

export interface AbsenceEvaluationResultDto {
  date: string;
  isHoliday: boolean;
  markedAbsentCount: number;
  exemptOnLeaveCount: number;
  alreadyRecordedCount: number;
}

export interface EmployeeDto {
  id: number;
  userId: string;
  employeeCode?: string | null;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string | null;
  dateOfBirth?: string | null;
  address?: string | null;
  avatarUrl?: string | null;
  hireDate?: string | null;
  gender: GenderType | string;
  department: DepartmentType | string;
  band: BandType | string;
  departmentId?: number | null;
  departmentName?: string | null;
  positionId?: number | null;
  positionName?: string | null;
  directManagerId?: number | null;
  directManagerName?: string | null;
  employmentStatus: EmploymentStatus | string;
  isActive: boolean;
  createdAt: string;
  employeeType: string;
  technicalDirection?: string | null;
  codingSkillsFlag?: string | null;
  testingMethodology?: string | null;
  automationSkills?: boolean | null;
  managerType?: ManagerType | string | null;
  managedDepartment?: string | null;
}

export interface CreateEmployeeBaseDto {
  userId?: string;
  employeeCode?: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string;
  dateOfBirth?: string;
  address?: string;
  hireDate?: string;
  gender?: GenderType;
  department?: DepartmentType;
  band?: BandType;
  departmentId?: number | null;
  positionId?: number | null;
  directManagerId?: number | null;
  employmentStatus?: EmploymentStatus;
}

export interface CreateDeveloperDto extends CreateEmployeeBaseDto {
  technicalDirection: string;
  codingSkillsFlag: string;
}

export interface CreateQADto extends CreateEmployeeBaseDto {
  testingMethodology: string;
  automationSkills: boolean;
}

export interface CreateManagerDto extends CreateEmployeeBaseDto {
  managerType: ManagerType;
  managedDepartment: string;
}

export interface UpdateEmployeeDto {
  employeeCode?: string | null;
  firstName: string;
  lastName: string;
  phoneNumber?: string | null;
  dateOfBirth?: string | null;
  address?: string | null;
  avatarUrl?: string | null;
  hireDate?: string | null;
  gender: GenderType;
  department: DepartmentType;
  band: BandType;
  departmentId?: number | null;
  positionId?: number | null;
  directManagerId?: number | null;
  employmentStatus?: EmploymentStatus;
  isActive: boolean;
  technicalDirection?: string | null;
  codingSkillsFlag?: string | null;
  testingMethodology?: string | null;
  automationSkills?: boolean | null;
  managerType?: ManagerType | null;
  managedDepartment?: string | null;
}

export interface PromoteEmployeeDto {
  band: BandType;
  department?: DepartmentType;
}

export interface UpdateEmployeeStatusDto {
  isActive: boolean;
  employmentStatus?: EmploymentStatus;
  reason?: string;
}

export interface EmployeeQueryParameters {
  page?: number;
  pageSize?: number;
  search?: string;
  department?: DepartmentType | '';
  departmentId?: number;
  positionId?: number;
  band?: BandType | '';
  employmentStatus?: EmploymentStatus | '';
  isActive?: boolean;
  employeeType?: string;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
}

export interface ExcelRowErrorDto {
  rowIndex: number;
  fieldName: string;
  errorMessage: string;
  rawData?: string;
}

export interface ExcelImportResultDto {
  isDryRun: boolean;
  totalRows: number;
  successCount: number;
  errorCount: number;
  importedEmployees: EmployeeDto[];
  errors: ExcelRowErrorDto[];
}

export interface DepartmentDto {
  id: number;
  code: string;
  name: string;
  description?: string | null;
  managerId?: number | null;
  managerName?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateDepartmentDto {
  code: string;
  name: string;
  description?: string;
  managerId?: number | null;
}

export interface UpdateDepartmentDto {
  name: string;
  description?: string;
  managerId?: number | null;
  isActive: boolean;
}

export interface PositionDto {
  id: number;
  code: string;
  name: string;
  level: number;
  description?: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreatePositionDto {
  code: string;
  name: string;
  level: number;
  description?: string;
}

export interface UpdatePositionDto {
  name: string;
  level: number;
  description?: string;
  isActive: boolean;
}

export interface WorkShiftDto {
  id: number;
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  breakStart?: string | null;
  breakEnd?: string | null;
  gracePeriodMinutes: number;
  isOvernight: boolean;
  isDefault: boolean;
  isActive: boolean;
  createdAt: string;
}

export interface CreateWorkShiftDto {
  code: string;
  name: string;
  startTime: string;
  endTime: string;
  breakStart?: string | null;
  breakEnd?: string | null;
  gracePeriodMinutes: number;
  isOvernight: boolean;
  isDefault: boolean;
}

export interface UpdateWorkShiftDto {
  name: string;
  startTime: string;
  endTime: string;
  breakStart?: string | null;
  breakEnd?: string | null;
  gracePeriodMinutes: number;
  isOvernight: boolean;
  isDefault: boolean;
  isActive: boolean;
}

export interface EmployeeScheduleDto {
  id: number;
  employeeId: number;
  employeeName: string;
  workShiftId: number;
  workShiftName: string;
  shiftStartTime: string;
  shiftEndTime: string;
  effectiveFrom: string;
  effectiveTo?: string | null;
  dayOfWeek?: DayOfWeekName | number | null;
  isWorkingDay: boolean;
  notes?: string | null;
}

export interface CreateEmployeeScheduleDto {
  employeeId: number;
  workShiftId: number;
  effectiveFrom: string;
  effectiveTo?: string | null;
  dayOfWeek?: DayOfWeekName | null;
  isWorkingDay: boolean;
  notes?: string;
}

export interface HolidayDto {
  id: number;
  name: string;
  date: string;
  isRecurringAnnually: boolean;
  description?: string | null;
  createdAt: string;
}

export interface CreateHolidayDto {
  name: string;
  date: string;
  isRecurringAnnually: boolean;
  description?: string;
}

export interface UpdateHolidayDto {
  name: string;
  date: string;
  isRecurringAnnually: boolean;
  description?: string;
}

export interface LeaveTypeDto {
  id: number;
  code: string;
  name: string;
  description?: string | null;
  defaultDaysPerYear: number;
  isPaid: boolean;
  requiresBalance: boolean;
  isActive: boolean;
}

export interface CreateLeaveTypeDto {
  code: string;
  name: string;
  description?: string;
  defaultDaysPerYear: number;
  isPaid: boolean;
  requiresBalance: boolean;
}

export interface LeaveBalanceDto {
  id: number;
  employeeId: number;
  employeeName: string;
  leaveTypeId: number;
  leaveTypeCode: string;
  leaveTypeName: string;
  year: number;
  entitledDays: number;
  carriedOverDays: number;
  usedDays: number;
  remainingDays: number;
  updatedAt: string;
}

export interface UpsertLeaveBalanceDto {
  employeeId: number;
  leaveTypeId: number;
  year: number;
  entitledDays: number;
}

export interface LeaveRequestDto {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeEmail: string;
  leaveTypeId: number;
  leaveTypeCode: string;
  leaveTypeName: string;
  startDate: string;
  endDate: string;
  session: LeaveSession | string;
  totalDays: number;
  reason: string;
  status: RequestStatus | string;
  managerApproverId?: number | null;
  managerApproverName?: string | null;
  managerApprovedAt?: string | null;
  directorApproverId?: number | null;
  directorApproverName?: string | null;
  directorApprovedAt?: string | null;
  approverNotes?: string | null;
  createdAt: string;
}

export interface CreateLeaveRequestDto {
  leaveTypeId: number;
  startDate: string;
  endDate: string;
  session?: LeaveSession;
  reason: string;
}

export interface LeaveRolloverRequestDto {
  targetYear?: number;
  maxCarryOverDays?: number;
}

export interface LeaveRolloverResultDto {
  sourceYear: number;
  targetYear: number;
  employeesProcessed: number;
  balancesCreated: number;
  balancesUpdated: number;
  totalCarriedOverDays: number;
}

export interface ReviewRequestDto {
  notes?: string;
}

export interface LeaveRequestQueryParameters {
  page?: number;
  pageSize?: number;
  employeeId?: number;
  status?: RequestStatus | '';
  leaveTypeId?: number;
  fromDate?: string;
  toDate?: string;
}

export interface OvertimeRequestDto {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeEmail: string;
  workDate: string;
  startTime: string;
  endTime: string;
  plannedHours: number;
  actualHours?: number | null;
  reason: string;
  status: RequestStatus | string;
  approverId?: number | null;
  approverName?: string | null;
  approvedAt?: string | null;
  approverNotes?: string | null;
  createdAt: string;
}

export interface CreateOvertimeRequestDto {
  workDate: string;
  startTime: string;
  endTime: string;
  reason: string;
}

export interface OvertimeQueryParameters {
  page?: number;
  pageSize?: number;
  employeeId?: number;
  status?: RequestStatus | '';
  fromDate?: string;
  toDate?: string;
}

export interface DashboardKpiDto {
  date: string;
  scope: 'Personal' | 'Department' | 'Organization' | string;
  totalActiveEmployees: number;
  presentToday: number;
  lateToday: number;
  leftEarlyToday: number;
  absentToday: number;
  onLeaveToday: number;
  notCheckedInToday: number;
  pendingLeaveRequests: number;
  pendingOvertimeRequests: number;
  attendanceRatePercent: number;
  averageWorkingHoursToday: number;
  myTodayStatus?: string | null;
  myCheckInTime?: string | null;
  myCheckOutTime?: string | null;
  myPresentDaysThisMonth: number;
  myLateDaysThisMonth: number;
  myTotalWorkingHoursThisMonth: number;
  myRemainingLeaveDays: number;
}

export interface MonthlyTimesheetRowDto {
  employeeId: number;
  employeeCode?: string | null;
  employeeName: string;
  email: string;
  departmentName?: string | null;
  positionName?: string | null;
  presentDays: number;
  lateDays: number;
  leftEarlyDays: number;
  absentDays: number;
  leaveDays: number;
  totalLateMinutes: number;
  totalEarlyLeaveMinutes: number;
  totalWorkingHours: number;
  totalOvertimeHours: number;
}

export interface MonthlyTimesheetReportDto {
  year: number;
  month: number;
  departmentId?: number | null;
  generatedAtUtc: string;
  rows: MonthlyTimesheetRowDto[];
}

export interface NotificationDto {
  id: number;
  userId: string;
  title: string;
  message: string;
  type: string;
  relatedEntity?: string | null;
  relatedEntityId?: number | null;
  isRead: boolean;
  createdAt: string;
  readAt?: string | null;
}

export interface NotificationQueryParameters {
  page?: number;
  pageSize?: number;
  unreadOnly?: boolean;
}

export interface UnreadNotificationCountDto {
  unreadCount: number;
}

export interface AuditLogDto {
  id: number;
  userId?: string | null;
  userEmail?: string | null;
  action: string;
  entityName: string;
  entityId: string;
  oldValues?: string | null;
  newValues?: string | null;
  ipAddress?: string | null;
  timestamp: string;
}

export interface AuditLogQueryParameters {
  page?: number;
  pageSize?: number;
  entityName?: string;
  action?: string;
  userEmail?: string;
  search?: string;
  fromDate?: string;
  toDate?: string;
}
