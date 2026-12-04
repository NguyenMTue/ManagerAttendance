'use client';

import { useEffect, useState } from 'react';
import Link from 'next/link';
import {
  ArrowUpRight,
  FileSpreadsheet,
  Pencil,
  Plus,
  Search,
  Trash2,
  UserCheck,
  UserX,
} from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAllEmployees, useEmployeeMutations, usePagedEmployees } from '@/hooks/useEmployees';
import { useDepartments, usePositions } from '@/hooks/useOrganization';
import {
  getErrorMessage,
  isAdminRole,
  isCanManageEmployeesRole,
} from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type {
  BandType,
  DepartmentType,
  EmployeeDto,
  EmploymentStatus,
  GenderType,
  ManagerType,
} from '@/types';

const BAND_OPTIONS: BandType[] = ['Junior', 'Mid', 'Senior', 'Lead', 'Principal'];
const DEPT_ENUM_OPTIONS: DepartmentType[] = [
  'Development',
  'QA',
  'Management',
  'HR',
  'IT',
  'Finance',
  'Sales',
  'Marketing',
];
const GENDER_OPTIONS: GenderType[] = ['Male', 'Female', 'Other'];
const EMPLOYMENT_STATUS_OPTIONS: EmploymentStatus[] = ['Active', 'Probation', 'Terminated'];
const MANAGER_TYPE_OPTIONS: ManagerType[] = ['Technical', 'Project', 'Operations', 'General'];

export default function EmployeesPage() {
  const { user } = useAuth();
  const toast = useToast();
  const canManage = isCanManageEmployeesRole(user?.role);
  const isAdmin = isAdminRole(user?.role);

  // Filter & Paging State
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [departmentIdFilter, setDepartmentIdFilter] = useState<string>('');
  const [employeeTypeFilter, setEmployeeTypeFilter] = useState<string>('');
  const [bandFilter, setBandFilter] = useState<string>('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [activeFilter, setActiveFilter] = useState<string>('');
  const [sortBy, setSortBy] = useState<string>('id');
  const [sortOrder, setSortOrder] = useState<'asc' | 'desc'>('desc');

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(searchInput.trim());
      setPage(1);
    }, 350);
    return () => clearTimeout(timer);
  }, [searchInput]);

  const employeesQuery = usePagedEmployees(
    {
      page,
      pageSize,
      search: debouncedSearch || undefined,
      departmentId: departmentIdFilter ? Number(departmentIdFilter) : undefined,
      employeeType: employeeTypeFilter || undefined,
      band: (bandFilter as BandType) || undefined,
      employmentStatus: (statusFilter as EmploymentStatus) || undefined,
      isActive: activeFilter === '' ? undefined : activeFilter === 'true',
      sortBy,
      sortOrder,
    },
    true
  );

  const departmentsQuery = useDepartments(false, true);
  const positionsQuery = usePositions(false, true);
  const allEmployeesForManagerSelect = useAllEmployees(canManage);

  const {
    createDeveloperMutation,
    createQAMutation,
    createManagerMutation,
    updateEmployeeMutation,
    promoteMutation,
    updateStatusMutation,
    deleteEmployeeMutation,
  } = useEmployeeMutations();

  // Modals State
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [editingEmployee, setEditingEmployee] = useState<EmployeeDto | null>(null);
  const [promotingEmployee, setPromotingEmployee] = useState<EmployeeDto | null>(null);
  const [statusEmployee, setStatusEmployee] = useState<EmployeeDto | null>(null);
  const [deletingEmployee, setDeletingEmployee] = useState<EmployeeDto | null>(null);

  // Create/Edit Form State
  const [empType, setEmpType] = useState<'Developer' | 'QA' | 'Manager'>('Developer');
  const [employeeCode, setEmployeeCode] = useState('');
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [hireDate, setHireDate] = useState('');
  const [address, setAddress] = useState('');
  const [gender, setGender] = useState<GenderType>('Male');
  const [departmentEnum, setDepartmentEnum] = useState<DepartmentType>('Development');
  const [band, setBand] = useState<BandType>('Junior');
  const [departmentId, setDepartmentId] = useState<string>('');
  const [positionId, setPositionId] = useState<string>('');
  const [directManagerId, setDirectManagerId] = useState<string>('');
  const [employmentStatus, setEmploymentStatus] = useState<EmploymentStatus>('Active');
  const [isActiveField, setIsActiveField] = useState(true);

  const [techDirection, setTechDirection] = useState('Backend');
  const [codingSkills, setCodingSkills] = useState('C#, TypeScript, SQL');
  const [testingMethod, setTestingMethod] = useState('Automation');
  const [autoSkills, setAutoSkills] = useState(true);
  const [managerType, setManagerType] = useState<ManagerType>('Technical');
  const [managedDept, setManagedDept] = useState('Software Engineering');

  // Promote & Status Modal State
  const [promoteBand, setPromoteBand] = useState<BandType>('Senior');
  const [promoteDepartment, setPromoteDepartment] = useState<string>('');
  const [targetEmploymentStatus, setTargetEmploymentStatus] = useState<EmploymentStatus>('Active');
  const [targetIsActive, setTargetIsActive] = useState(true);
  const [statusReason, setStatusReason] = useState('');

  const resetForm = () => {
    setEmpType('Developer');
    setEmployeeCode('');
    setFirstName('');
    setLastName('');
    setEmail('');
    setPhoneNumber('');
    setHireDate('');
    setAddress('');
    setGender('Male');
    setDepartmentEnum('Development');
    setBand('Junior');
    setDepartmentId('');
    setPositionId('');
    setDirectManagerId('');
    setEmploymentStatus('Active');
    setIsActiveField(true);
    setTechDirection('Backend');
    setCodingSkills('C#, TypeScript, SQL');
    setTestingMethod('Automation');
    setAutoSkills(true);
    setManagerType('Technical');
    setManagedDept('Software Engineering');
  };

  const openCreateModal = () => {
    resetForm();
    setShowCreateModal(true);
  };

  const openEditModal = (emp: EmployeeDto) => {
    setEditingEmployee(emp);
    setEmployeeCode(emp.employeeCode || '');
    setFirstName(emp.firstName);
    setLastName(emp.lastName);
    setEmail(emp.email);
    setPhoneNumber(emp.phoneNumber || '');
    setHireDate(emp.hireDate || '');
    setAddress(emp.address || '');
    setGender((emp.gender as GenderType) || 'Male');
    setDepartmentEnum((emp.department as DepartmentType) || 'Development');
    setBand((emp.band as BandType) || 'Junior');
    setDepartmentId(emp.departmentId ? String(emp.departmentId) : '');
    setPositionId(emp.positionId ? String(emp.positionId) : '');
    setDirectManagerId(emp.directManagerId ? String(emp.directManagerId) : '');
    setEmploymentStatus((emp.employmentStatus as EmploymentStatus) || 'Active');
    setIsActiveField(emp.isActive);
    setTechDirection(emp.technicalDirection || 'Backend');
    setCodingSkills(emp.codingSkillsFlag || '');
    setTestingMethod(emp.testingMethodology || 'Manual');
    setAutoSkills(Boolean(emp.automationSkills));
    setManagerType((emp.managerType as ManagerType) || 'Technical');
    setManagedDept(emp.managedDepartment || '');
  };

  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const basePayload = {
      employeeCode: employeeCode.trim() || undefined,
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      email: email.trim(),
      phoneNumber: phoneNumber.trim() || undefined,
      hireDate: hireDate || undefined,
      address: address.trim() || undefined,
      gender,
      department: departmentEnum,
      band,
      departmentId: departmentId ? Number(departmentId) : null,
      positionId: positionId ? Number(positionId) : null,
      directManagerId: directManagerId ? Number(directManagerId) : null,
      employmentStatus,
    };

    try {
      if (empType === 'Developer') {
        await createDeveloperMutation.mutateAsync({
          ...basePayload,
          technicalDirection: techDirection.trim(),
          codingSkillsFlag: codingSkills.trim(),
        });
      } else if (empType === 'QA') {
        await createQAMutation.mutateAsync({
          ...basePayload,
          testingMethodology: testingMethod.trim(),
          automationSkills: autoSkills,
        });
      } else {
        await createManagerMutation.mutateAsync({
          ...basePayload,
          managerType,
          managedDepartment: managedDept.trim(),
        });
      }
      toast.success('Tạo nhân viên thành công', `${firstName} ${lastName} đã được thêm vào hệ thống.`);
      setShowCreateModal(false);
    } catch (err) {
      toast.error('Tạo nhân viên thất bại', getErrorMessage(err));
    }
  };

  const handleEditSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingEmployee) return;

    try {
      await updateEmployeeMutation.mutateAsync({
        id: editingEmployee.id,
        dto: {
          employeeCode: employeeCode.trim() || null,
          firstName: firstName.trim(),
          lastName: lastName.trim(),
          phoneNumber: phoneNumber.trim() || null,
          hireDate: hireDate || null,
          address: address.trim() || null,
          gender,
          department: departmentEnum,
          band,
          departmentId: departmentId ? Number(departmentId) : null,
          positionId: positionId ? Number(positionId) : null,
          directManagerId: directManagerId ? Number(directManagerId) : null,
          employmentStatus,
          isActive: isActiveField,
          technicalDirection: editingEmployee.employeeType === 'Developer' ? techDirection.trim() : null,
          codingSkillsFlag: editingEmployee.employeeType === 'Developer' ? codingSkills.trim() : null,
          testingMethodology: editingEmployee.employeeType === 'QA' ? testingMethod.trim() : null,
          automationSkills: editingEmployee.employeeType === 'QA' ? autoSkills : null,
          managerType: editingEmployee.employeeType === 'Manager' ? managerType : null,
          managedDepartment: editingEmployee.employeeType === 'Manager' ? managedDept.trim() : null,
        },
      });
      toast.success('Cập nhật thành công', `Đã cập nhật hồ sơ ${firstName} ${lastName}.`);
      setEditingEmployee(null);
    } catch (err) {
      toast.error('Cập nhật thất bại', getErrorMessage(err));
    }
  };

  const handlePromoteSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!promotingEmployee) return;
    try {
      await promoteMutation.mutateAsync({
        id: promotingEmployee.id,
        dto: {
          band: promoteBand,
          department: promoteDepartment ? (promoteDepartment as DepartmentType) : undefined,
        },
      });
      toast.success(
        'Thăng chức thành công',
        `${promotingEmployee.firstName} ${promotingEmployee.lastName} đã lên cấp ${promoteBand}.`
      );
      setPromotingEmployee(null);
    } catch (err) {
      toast.error('Thăng chức thất bại', getErrorMessage(err));
    }
  };

  const handleStatusSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!statusEmployee) return;
    try {
      await updateStatusMutation.mutateAsync({
        id: statusEmployee.id,
        dto: {
          isActive: targetIsActive,
          employmentStatus: targetEmploymentStatus,
          reason: statusReason.trim() || undefined,
        },
      });
      toast.success(
        'Cập nhật trạng thái thành công',
        `Đã chuyển trạng thái của ${statusEmployee.firstName} ${statusEmployee.lastName} sang ${targetEmploymentStatus}.`
      );
      setStatusEmployee(null);
    } catch (err) {
      toast.error('Cập nhật trạng thái thất bại', getErrorMessage(err));
    }
  };

  const handleDeleteConfirm = async () => {
    if (!deletingEmployee) return;
    try {
      await deleteEmployeeMutation.mutateAsync(deletingEmployee.id);
      toast.success('Đã xóa nhân viên', `Tài khoản ${deletingEmployee.email} đã được xóa.`);
      setDeletingEmployee(null);
    } catch (err) {
      toast.error('Xóa nhân viên thất bại', getErrorMessage(err));
    }
  };

  const pagedData = employeesQuery.data;
  const employees = pagedData?.items ?? [];
  const departments = departmentsQuery.data ?? [];
  const positions = positionsQuery.data ?? [];
  const managerChoices = (allEmployeesForManagerSelect.data ?? []).filter(
    (e) => e.id !== editingEmployee?.id
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Nhân Sự</h1>
          <p className="text-sm text-slate-500 mt-1">
            Danh sách nhân viên phân trang server-side, lọc đa tiêu chí, cập nhật hồ sơ & trạng thái.
          </p>
        </div>

        {canManage && (
          <div className="flex flex-wrap items-center gap-2.5">
            <Link
              href="/employees/import-excel"
              className="px-4 py-2.5 bg-white border border-slate-300 hover:bg-slate-50 text-slate-700 font-semibold text-sm rounded-xl flex items-center gap-2 transition-colors"
            >
              <FileSpreadsheet className="w-4 h-4 text-emerald-600" />
              <span>Import Excel</span>
            </Link>
            <button
              type="button"
              onClick={openCreateModal}
              className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white font-semibold text-sm rounded-xl shadow-xs flex items-center gap-2 transition-colors cursor-pointer"
            >
              <Plus className="w-4 h-4" />
              <span>Tạo Nhân Viên</span>
            </button>
          </div>
        )}
      </div>

      {/* Multi-criteria Filter Bar */}
      <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs space-y-3">
        <div className="grid grid-cols-1 md:grid-cols-12 gap-3">
          <div className="relative md:col-span-4">
            <Search className="w-4.5 h-4.5 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" />
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Tìm tên, email hoặc mã NV..."
              className="w-full pl-9 pr-3 py-2 border border-slate-300 rounded-xl text-sm focus:ring-2 focus:ring-blue-600 focus:outline-hidden"
            />
          </div>

          <select
            aria-label="Lọc phòng ban"
            value={departmentIdFilter}
            onChange={(e) => {
              setDepartmentIdFilter(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Tất cả phòng ban</option>
            {departments.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name}
              </option>
            ))}
          </select>

          <select
            aria-label="Lọc loại nhân viên"
            value={employeeTypeFilter}
            onChange={(e) => {
              setEmployeeTypeFilter(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Tất cả loại NV</option>
            <option value="Developer">Developer</option>
            <option value="QA">QA</option>
            <option value="Manager">Manager</option>
          </select>

          <select
            aria-label="Lọc cấp bậc"
            value={bandFilter}
            onChange={(e) => {
              setBandFilter(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Tất cả cấp bậc</option>
            {BAND_OPTIONS.map((b) => (
              <option key={b} value={b}>
                {b}
              </option>
            ))}
          </select>

          <select
            aria-label="Lọc trạng thái làm việc"
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Mọi trạng thái</option>
            {EMPLOYMENT_STATUS_OPTIONS.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3 pt-1 text-xs">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-slate-500 font-medium">Kích hoạt:</span>
            <select
              aria-label="Lọc trạng thái kích hoạt"
              value={activeFilter}
              onChange={(e) => {
                setActiveFilter(e.target.value);
                setPage(1);
              }}
              className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white text-slate-700"
            >
              <option value="">Tất cả</option>
              <option value="true">Đang hoạt động</option>
              <option value="false">Đã vô hiệu hóa</option>
            </select>

            <span className="text-slate-500 font-medium ml-2">Sắp xếp:</span>
            <select
              aria-label="Sắp xếp theo"
              value={sortBy}
              onChange={(e) => setSortBy(e.target.value)}
              className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white text-slate-700"
            >
              <option value="id">ID</option>
              <option value="firstName">Họ</option>
              <option value="lastName">Tên</option>
              <option value="email">Email</option>
              <option value="band">Cấp bậc</option>
              <option value="createdAt">Ngày tạo</option>
            </select>

            <select
              aria-label="Thứ tự sắp xếp"
              value={sortOrder}
              onChange={(e) => setSortOrder(e.target.value as 'asc' | 'desc')}
              className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white text-slate-700"
            >
              <option value="desc">Giảm dần</option>
              <option value="asc">Tăng dần</option>
            </select>
          </div>

          {(debouncedSearch ||
            departmentIdFilter ||
            employeeTypeFilter ||
            bandFilter ||
            statusFilter ||
            activeFilter) && (
            <button
              type="button"
              onClick={() => {
                setSearchInput('');
                setDebouncedSearch('');
                setDepartmentIdFilter('');
                setEmployeeTypeFilter('');
                setBandFilter('');
                setStatusFilter('');
                setActiveFilter('');
                setPage(1);
              }}
              className="text-blue-600 hover:underline font-semibold cursor-pointer"
            >
              Đặt lại bộ lọc
            </button>
          )}
        </div>
      </div>

      {/* Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {employeesQuery.isLoading ? (
          <LoadingState label="Đang tải danh sách nhân sự..." />
        ) : employees.length === 0 ? (
          <EmptyState
            title="Không tìm thấy nhân viên"
            description="Thử thay đổi bộ lọc tìm kiếm hoặc thêm mới nhân viên."
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm text-slate-600">
                <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                  <tr>
                    <th className="px-5 py-3.5">Mã NV</th>
                    <th className="px-5 py-3.5">Nhân viên</th>
                    <th className="px-5 py-3.5">Loại / Chức vụ</th>
                    <th className="px-5 py-3.5">Phòng ban</th>
                    <th className="px-5 py-3.5">Cấp bậc</th>
                    <th className="px-5 py-3.5">Trạng thái</th>
                    {canManage && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200">
                  {employees.map((emp) => (
                    <tr key={emp.id} className="hover:bg-slate-50/80 transition-colors">
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-500 whitespace-nowrap">
                        {emp.employeeCode || `#${emp.id}`}
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="font-semibold text-slate-900">
                          {emp.firstName} {emp.lastName}
                        </div>
                        <div className="text-xs text-slate-500">{emp.email}</div>
                      </td>
                      <td className="px-5 py-3.5">
                        <span className="px-2 py-0.5 bg-blue-50 text-blue-700 border border-blue-200 text-xs font-semibold rounded-md">
                          {emp.employeeType}
                        </span>
                        {emp.positionName && (
                          <div className="text-xs text-slate-500 mt-1">{emp.positionName}</div>
                        )}
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="font-medium text-slate-800">
                          {emp.departmentName || emp.department}
                        </div>
                        {emp.directManagerName && (
                          <div className="text-xs text-slate-500">QL: {emp.directManagerName}</div>
                        )}
                      </td>
                      <td className="px-5 py-3.5 font-semibold text-slate-800">{emp.band}</td>
                      <td className="px-5 py-3.5">
                        <StatusBadge status={emp.employmentStatus || (emp.isActive ? 'Active' : 'Terminated')} />
                      </td>
                      {canManage && (
                        <td className="px-5 py-3.5 text-right whitespace-nowrap space-x-1">
                          <button
                            type="button"
                            onClick={() => openEditModal(emp)}
                            title="Chỉnh sửa hồ sơ"
                            aria-label={`Chỉnh sửa ${emp.firstName} ${emp.lastName}`}
                            className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                          >
                            <Pencil className="w-4 h-4" />
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setPromotingEmployee(emp);
                              setPromoteBand((emp.band as BandType) || 'Senior');
                              setPromoteDepartment(emp.department || '');
                            }}
                            title="Thăng chức cấp bậc"
                            aria-label={`Thăng chức ${emp.firstName} ${emp.lastName}`}
                            className="p-1.5 text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                          >
                            <ArrowUpRight className="w-4 h-4" />
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setStatusEmployee(emp);
                              setTargetIsActive(!emp.isActive);
                              setTargetEmploymentStatus(emp.isActive ? 'Terminated' : 'Active');
                              setStatusReason('');
                            }}
                            title="Cập nhật trạng thái làm việc"
                            aria-label={`Đổi trạng thái ${emp.firstName} ${emp.lastName}`}
                            className="p-1.5 text-amber-600 hover:bg-amber-50 rounded-lg cursor-pointer"
                          >
                            {emp.isActive ? <UserX className="w-4 h-4" /> : <UserCheck className="w-4 h-4" />}
                          </button>
                          {isAdmin && (
                            <button
                              type="button"
                              onClick={() => setDeletingEmployee(emp)}
                              title="Xóa nhân viên"
                              aria-label={`Xóa ${emp.firstName} ${emp.lastName}`}
                              className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer"
                            >
                              <Trash2 className="w-4 h-4" />
                            </button>
                          )}
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {pagedData && (
              <Pagination
                page={pagedData.page}
                pageSize={pagedData.pageSize}
                totalCount={pagedData.totalCount}
                totalPages={pagedData.totalPages}
                onPageChange={setPage}
                onPageSizeChange={(size) => {
                  setPageSize(size);
                  setPage(1);
                }}
              />
            )}
          </>
        )}
      </div>

      {/* Create / Edit Employee Modal */}
      <Modal
        open={showCreateModal || Boolean(editingEmployee)}
        onClose={() => {
          setShowCreateModal(false);
          setEditingEmployee(null);
        }}
        title={editingEmployee ? `Cập nhật hồ sơ: ${editingEmployee.firstName} ${editingEmployee.lastName}` : 'Tạo Nhân Viên Mới'}
        subtitle={editingEmployee ? editingEmployee.email : 'Khởi tạo hồ sơ nhân sự kèm tài khoản đăng nhập'}
        maxWidthClass="max-w-2xl"
      >
        <form onSubmit={editingEmployee ? handleEditSubmit : handleCreateSubmit} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            {!editingEmployee && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Loại Nhân Viên (TPH)</label>
                <select
                  value={empType}
                  onChange={(e) => setEmpType(e.target.value as 'Developer' | 'QA' | 'Manager')}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
                >
                  <option value="Developer">Developer</option>
                  <option value="QA">QA</option>
                  <option value="Manager">Manager</option>
                </select>
              </div>
            )}

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mã nhân viên</label>
              <input
                type="text"
                value={employeeCode}
                onChange={(e) => setEmployeeCode(e.target.value)}
                placeholder="VD: EMP-0105"
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Họ & tên đệm *</label>
              <input
                type="text"
                required
                value={firstName}
                onChange={(e) => setFirstName(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên *</label>
              <input
                type="text"
                required
                value={lastName}
                onChange={(e) => setLastName(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            {!editingEmployee && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Email *</label>
                <input
                  type="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Số điện thoại</label>
              <input
                type="text"
                value={phoneNumber}
                onChange={(e) => setPhoneNumber(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày vào làm</label>
              <input
                type="date"
                value={hireDate}
                onChange={(e) => setHireDate(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Giới tính</label>
              <select
                value={gender}
                onChange={(e) => setGender(e.target.value as GenderType)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                {GENDER_OPTIONS.map((g) => (
                  <option key={g} value={g}>
                    {g}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Nhóm bộ phận</label>
              <select
                value={departmentEnum}
                onChange={(e) => setDepartmentEnum(e.target.value as DepartmentType)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                {DEPT_ENUM_OPTIONS.map((d) => (
                  <option key={d} value={d}>
                    {d}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Cấp bậc (Band)</label>
              <select
                value={band}
                onChange={(e) => setBand(e.target.value as BandType)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                {BAND_OPTIONS.map((b) => (
                  <option key={b} value={b}>
                    {b}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Phòng ban (Master Data)</label>
              <select
                value={departmentId}
                onChange={(e) => setDepartmentId(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">-- Chưa gán --</option>
                {departments.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.name}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Chức vụ</label>
              <select
                value={positionId}
                onChange={(e) => setPositionId(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">-- Chưa gán --</option>
                {positions.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Quản lý trực tiếp</label>
              <select
                value={directManagerId}
                onChange={(e) => setDirectManagerId(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">-- Không có --</option>
                {managerChoices.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.firstName} {m.lastName} ({m.employeeType})
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Trạng thái làm việc</label>
              <select
                value={employmentStatus}
                onChange={(e) => setEmploymentStatus(e.target.value as EmploymentStatus)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                {EMPLOYMENT_STATUS_OPTIONS.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Địa chỉ</label>
              <input
                type="text"
                value={address}
                onChange={(e) => setAddress(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          {(editingEmployee?.employeeType ?? empType) === 'Developer' && (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-2 border-t border-slate-100">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Hướng kỹ thuật *</label>
                <input
                  type="text"
                  required
                  value={techDirection}
                  onChange={(e) => setTechDirection(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Kỹ năng lập trình *</label>
                <input
                  type="text"
                  required
                  value={codingSkills}
                  onChange={(e) => setCodingSkills(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
            </div>
          )}

          {(editingEmployee?.employeeType ?? empType) === 'QA' && (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-2 border-t border-slate-100 items-center">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Phương pháp kiểm thử *</label>
                <input
                  type="text"
                  required
                  value={testingMethod}
                  onChange={(e) => setTestingMethod(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
              <label className="flex items-center gap-2 pt-5 text-sm font-medium text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={autoSkills}
                  onChange={(e) => setAutoSkills(e.target.checked)}
                  className="w-4 h-4 text-blue-600 rounded-xs"
                />
                Có kỹ năng Automation Testing
              </label>
            </div>
          )}

          {(editingEmployee?.employeeType ?? empType) === 'Manager' && (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-2 border-t border-slate-100">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Loại Quản lý</label>
                <select
                  value={managerType}
                  onChange={(e) => setManagerType(e.target.value as ManagerType)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
                >
                  {MANAGER_TYPE_OPTIONS.map((t) => (
                    <option key={t} value={t}>
                      {t}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Bộ phận quản lý *</label>
                <input
                  type="text"
                  required
                  value={managedDept}
                  onChange={(e) => setManagedDept(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
            </div>
          )}

          {editingEmployee && (
            <label className="flex items-center gap-2 text-sm font-medium text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                checked={isActiveField}
                onChange={(e) => setIsActiveField(e.target.checked)}
                className="w-4 h-4 text-blue-600 rounded-xs"
              />
              Tài khoản đang hoạt động
            </label>
          )}

          <div className="flex justify-end gap-3 pt-4 border-t border-slate-200">
            <button
              type="button"
              onClick={() => {
                setShowCreateModal(false);
                setEditingEmployee(null);
              }}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={
                createDeveloperMutation.isPending ||
                createQAMutation.isPending ||
                createManagerMutation.isPending ||
                updateEmployeeMutation.isPending
              }
              className="px-5 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {editingEmployee ? 'Lưu thay đổi' : 'Tạo nhân viên'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Promote Modal */}
      <Modal
        open={Boolean(promotingEmployee)}
        onClose={() => setPromotingEmployee(null)}
        title="Thăng Chức Nhân Viên"
        subtitle={
          promotingEmployee
            ? `${promotingEmployee.firstName} ${promotingEmployee.lastName} (${promotingEmployee.band})`
            : undefined
        }
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handlePromoteSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Cấp bậc mới *</label>
            <select
              value={promoteBand}
              onChange={(e) => setPromoteBand(e.target.value as BandType)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              {BAND_OPTIONS.map((b) => (
                <option key={b} value={b}>
                  {b}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              Điều chuyển nhóm bộ phận (tùy chọn)
            </label>
            <select
              value={promoteDepartment}
              onChange={(e) => setPromoteDepartment(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Giữ nguyên</option>
              {DEPT_ENUM_OPTIONS.map((d) => (
                <option key={d} value={d}>
                  {d}
                </option>
              ))}
            </select>
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setPromotingEmployee(null)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={promoteMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Xác nhận thăng chức
            </button>
          </div>
        </form>
      </Modal>

      {/* Update Status Modal */}
      <Modal
        open={Boolean(statusEmployee)}
        onClose={() => setStatusEmployee(null)}
        title="Điều Chỉnh Trạng Thái Nhân Viên"
        subtitle={
          statusEmployee ? `${statusEmployee.firstName} ${statusEmployee.lastName}` : undefined
        }
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleStatusSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Trạng thái làm việc</label>
            <select
              value={targetEmploymentStatus}
              onChange={(e) => {
                const val = e.target.value as EmploymentStatus;
                setTargetEmploymentStatus(val);
                setTargetIsActive(val !== 'Terminated');
              }}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              {EMPLOYMENT_STATUS_OPTIONS.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </select>
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
            <input
              type="checkbox"
              checked={targetIsActive}
              onChange={(e) => setTargetIsActive(e.target.checked)}
              className="w-4 h-4 text-blue-600"
            />
            Cho phép tài khoản hoạt động (vô hiệu hóa sẽ thu hồi toàn bộ Refresh Token)
          </label>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do</label>
            <textarea
              rows={3}
              value={statusReason}
              onChange={(e) => setStatusReason(e.target.value)}
              placeholder="Nhập lý do thay đổi trạng thái..."
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setStatusEmployee(null)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={updateStatusMutation.isPending}
              className="px-4 py-2 bg-amber-600 hover:bg-amber-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Cập nhật trạng thái
            </button>
          </div>
        </form>
      </Modal>

      {/* Delete Confirm Dialog */}
      <ConfirmDialog
        open={Boolean(deletingEmployee)}
        onClose={() => setDeletingEmployee(null)}
        onConfirm={handleDeleteConfirm}
        title="Xác nhận xóa nhân viên"
        description={
          deletingEmployee
            ? `Bạn có chắc chắn muốn xóa vĩnh viễn hồ sơ và tài khoản đăng nhập của ${deletingEmployee.firstName} ${deletingEmployee.lastName} (${deletingEmployee.email})? Thao tác này không thể hoàn tác.`
            : ''
        }
        confirmLabel="Xóa nhân viên"
        isLoading={deleteEmployeeMutation.isPending}
      />
    </div>
  );
}
