'use client';

import { useState } from 'react';
import { CalendarClock, Clock, Pencil, Plus, Trash2 } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAllEmployees } from '@/hooks/useEmployees';
import { useEmployeeSchedules, useShiftMutations, useWorkShifts } from '@/hooks/useShifts';
import {
  getErrorMessage,
  isAdminOrHR,
  isCanManageEmployeesRole,
  isManagementRole,
} from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { DayOfWeekName, WorkShiftDto } from '@/types';

const DAYS_OF_WEEK: { value: DayOfWeekName; label: string }[] = [
  { value: 'Monday', label: 'Thứ 2' },
  { value: 'Tuesday', label: 'Thứ 3' },
  { value: 'Wednesday', label: 'Thứ 4' },
  { value: 'Thursday', label: 'Thứ 5' },
  { value: 'Friday', label: 'Thứ 6' },
  { value: 'Saturday', label: 'Thứ 7' },
  { value: 'Sunday', label: 'Chủ nhật' },
];

function toApiTime(val: string): string {
  return val.length === 5 ? `${val}:00` : val;
}

function toInputTime(val?: string | null): string {
  if (!val) return '';
  return val.slice(0, 5);
}

export default function ShiftsPage() {
  const { user } = useAuth();
  const toast = useToast();
  const isAdminHr = isAdminOrHR(user?.role);
  const isManagement = isManagementRole(user?.role);
  const canAssignSchedules = isCanManageEmployeesRole(user?.role);

  const [activeTab, setActiveTab] = useState<'shifts' | 'schedules'>('shifts');
  const [includeInactive, setIncludeInactive] = useState(false);

  // Shift Modal State
  const [shiftModalOpen, setShiftModalOpen] = useState(false);
  const [editingShift, setEditingShift] = useState<WorkShiftDto | null>(null);
  const [deletingShift, setDeletingShift] = useState<WorkShiftDto | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [startTime, setStartTime] = useState('08:30');
  const [endTime, setEndTime] = useState('17:30');
  const [breakStart, setBreakStart] = useState('12:00');
  const [breakEnd, setBreakEnd] = useState('13:00');
  const [gracePeriodMinutes, setGracePeriodMinutes] = useState(15);
  const [isOvernight, setIsOvernight] = useState(false);
  const [isDefault, setIsDefault] = useState(false);
  const [isActive, setIsActive] = useState(true);

  // Schedule State
  const [manualEmployeeId, setManualEmployeeId] = useState<number | undefined>(undefined);
  const [scheduleModalOpen, setScheduleModalOpen] = useState(false);
  const [deletingScheduleId, setDeletingScheduleId] = useState<number | null>(null);

  const [schedEmpId, setSchedEmpId] = useState('');
  const [schedShiftId, setSchedShiftId] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(() =>
    new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' })
  );
  const [effectiveTo, setEffectiveTo] = useState('');
  const [dayOfWeek, setDayOfWeek] = useState<string>('');
  const [isWorkingDay, setIsWorkingDay] = useState(true);
  const [schedNotes, setSchedNotes] = useState('');

  const shiftsQuery = useWorkShifts(includeInactive, true);
  const employeesQuery = useAllEmployees(isManagement);

  const selectedEmployeeId =
    manualEmployeeId ??
    user?.employeeId ??
    (isManagement ? employeesQuery.data?.[0]?.id : undefined);

  const schedulesQuery = useEmployeeSchedules(selectedEmployeeId, activeTab === 'schedules');

  const {
    createShiftMutation,
    updateShiftMutation,
    deleteShiftMutation,
    assignScheduleMutation,
    deleteScheduleMutation,
  } = useShiftMutations();

  const shifts = shiftsQuery.data ?? [];

  const openCreateShift = () => {
    setEditingShift(null);
    setCode('');
    setName('');
    setStartTime('08:30');
    setEndTime('17:30');
    setBreakStart('12:00');
    setBreakEnd('13:00');
    setGracePeriodMinutes(15);
    setIsOvernight(false);
    setIsDefault(false);
    setIsActive(true);
    setShiftModalOpen(true);
  };

  const openEditShift = (shift: WorkShiftDto) => {
    setEditingShift(shift);
    setCode(shift.code);
    setName(shift.name);
    setStartTime(toInputTime(shift.startTime));
    setEndTime(toInputTime(shift.endTime));
    setBreakStart(toInputTime(shift.breakStart));
    setBreakEnd(toInputTime(shift.breakEnd));
    setGracePeriodMinutes(shift.gracePeriodMinutes);
    setIsOvernight(shift.isOvernight);
    setIsDefault(shift.isDefault);
    setIsActive(shift.isActive);
    setShiftModalOpen(true);
  };

  const handleSaveShift = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const hasBreak = Boolean(breakStart && breakEnd);
      if (editingShift) {
        await updateShiftMutation.mutateAsync({
          id: editingShift.id,
          dto: {
            name: name.trim(),
            startTime: toApiTime(startTime),
            endTime: toApiTime(endTime),
            breakStart: hasBreak ? toApiTime(breakStart) : null,
            breakEnd: hasBreak ? toApiTime(breakEnd) : null,
            gracePeriodMinutes: Number(gracePeriodMinutes),
            isOvernight,
            isDefault,
            isActive,
          },
        });
        toast.success('Cập nhật ca làm việc thành công', name);
      } else {
        await createShiftMutation.mutateAsync({
          code: code.trim().toUpperCase(),
          name: name.trim(),
          startTime: toApiTime(startTime),
          endTime: toApiTime(endTime),
          breakStart: hasBreak ? toApiTime(breakStart) : null,
          breakEnd: hasBreak ? toApiTime(breakEnd) : null,
          gracePeriodMinutes: Number(gracePeriodMinutes),
          isOvernight,
          isDefault,
        });
        toast.success('Tạo ca làm việc thành công', name);
      }
      setShiftModalOpen(false);
    } catch (err) {
      toast.error('Lưu ca làm việc thất bại', getErrorMessage(err));
    }
  };

  const handleDeleteShift = async () => {
    if (!deletingShift) return;
    try {
      await deleteShiftMutation.mutateAsync(deletingShift.id);
      toast.success('Đã xóa ca làm việc', deletingShift.name);
      setDeletingShift(null);
    } catch (err) {
      toast.error('Xóa ca làm việc thất bại', getErrorMessage(err));
    }
  };

  const openAssignSchedule = () => {
    setSchedEmpId(selectedEmployeeId ? String(selectedEmployeeId) : '');
    setSchedShiftId(shifts[0]?.id ? String(shifts[0].id) : '');
    setEffectiveTo('');
    setDayOfWeek('');
    setIsWorkingDay(true);
    setSchedNotes('');
    setScheduleModalOpen(true);
  };

  const handleAssignSchedule = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await assignScheduleMutation.mutateAsync({
        employeeId: Number(schedEmpId),
        workShiftId: Number(schedShiftId),
        effectiveFrom,
        effectiveTo: effectiveTo || null,
        dayOfWeek: (dayOfWeek as DayOfWeekName) || null,
        isWorkingDay,
        notes: schedNotes.trim() || undefined,
      });
      toast.success('Gán lịch trực thành công');
      setManualEmployeeId(Number(schedEmpId));
      setScheduleModalOpen(false);
    } catch (err) {
      toast.error('Gán lịch trực thất bại', getErrorMessage(err));
    }
  };

  const handleDeleteSchedule = async () => {
    if (!deletingScheduleId) return;
    try {
      await deleteScheduleMutation.mutateAsync(deletingScheduleId);
      toast.success('Đã xóa lịch phân ca');
      setDeletingScheduleId(null);
    } catch (err) {
      toast.error('Xóa lịch trực thất bại', getErrorMessage(err));
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Ca Làm Việc & Lịch Trực</h1>
          <p className="text-sm text-slate-500 mt-1">
            Cấu hình khung giờ ca, thời gian nghỉ trưa, ân hạn đi muộn (Grace Period) và lịch phân ca nhân viên.
          </p>
        </div>

        <div className="flex items-center gap-2">
          {activeTab === 'shifts' && isAdminHr && (
            <button
              type="button"
              onClick={openCreateShift}
              className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer"
            >
              <Plus className="w-4 h-4" />
              <span>Thêm ca làm việc</span>
            </button>
          )}
          {activeTab === 'schedules' && canAssignSchedules && (
            <button
              type="button"
              onClick={openAssignSchedule}
              className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer"
            >
              <Plus className="w-4 h-4" />
              <span>Gán lịch trực</span>
            </button>
          )}
        </div>
      </div>

      {/* Tabs */}
      <div className="flex items-center gap-2 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setActiveTab('shifts')}
          className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
            activeTab === 'shifts'
              ? 'border-blue-600 text-blue-600'
              : 'border-transparent text-slate-500 hover:text-slate-800'
          }`}
        >
          <Clock className="w-4 h-4" />
          Danh sách Ca làm việc ({shifts.length})
        </button>

        <button
          type="button"
          onClick={() => setActiveTab('schedules')}
          className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
            activeTab === 'schedules'
              ? 'border-blue-600 text-blue-600'
              : 'border-transparent text-slate-500 hover:text-slate-800'
          }`}
        >
          <CalendarClock className="w-4 h-4" />
          Lịch phân ca nhân viên
        </button>
      </div>

      {activeTab === 'shifts' ? (
        <div className="space-y-4">
          <div className="flex justify-end">
            <label className="flex items-center gap-2 text-xs font-semibold text-slate-600 cursor-pointer">
              <input
                type="checkbox"
                checked={includeInactive}
                onChange={(e) => setIncludeInactive(e.target.checked)}
                className="w-4 h-4 text-blue-600"
              />
              Hiển thị ca đã ngừng áp dụng
            </label>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            {shiftsQuery.isLoading ? (
              <LoadingState label="Đang tải danh sách ca làm việc..." />
            ) : shifts.length === 0 ? (
              <EmptyState title="Chưa có ca làm việc" description="Vui lòng tạo ca làm việc mặc định cho công ty." />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm text-slate-600">
                  <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                    <tr>
                      <th className="px-5 py-3.5">Mã ca</th>
                      <th className="px-5 py-3.5">Tên ca</th>
                      <th className="px-5 py-3.5">Giờ làm việc</th>
                      <th className="px-5 py-3.5">Nghỉ giữa ca</th>
                      <th className="px-5 py-3.5">Ân hạn (Grace)</th>
                      <th className="px-5 py-3.5">Mặc định / Trạng thái</th>
                      {isAdminHr && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-200">
                    {shifts.map((shift) => (
                      <tr key={shift.id} className="hover:bg-slate-50/80 transition-colors">
                        <td className="px-5 py-3.5 font-mono text-xs font-bold text-blue-700">{shift.code}</td>
                        <td className="px-5 py-3.5 font-semibold text-slate-900">{shift.name}</td>
                        <td className="px-5 py-3.5 font-mono text-xs tabular-nums">
                          {toInputTime(shift.startTime)} – {toInputTime(shift.endTime)}
                          {shift.isOvernight && (
                            <span className="ml-1.5 inline-flex px-1.5 py-0.5 rounded-md text-[10px] font-semibold bg-indigo-100 text-indigo-800 border border-indigo-200">
                              Qua đêm
                            </span>
                          )}
                        </td>
                        <td className="px-5 py-3.5 font-mono text-xs tabular-nums">
                          {shift.breakStart && shift.breakEnd
                            ? `${toInputTime(shift.breakStart)} – ${toInputTime(shift.breakEnd)}`
                            : 'Không'}
                        </td>
                        <td className="px-5 py-3.5 tabular-nums">{shift.gracePeriodMinutes} phút</td>
                        <td className="px-5 py-3.5 space-x-1.5">
                          {shift.isDefault && (
                            <span className="inline-flex px-2 py-0.5 rounded-full text-xs font-semibold bg-blue-100 text-blue-800 border border-blue-200">
                              Mặc định
                            </span>
                          )}
                          <span
                            className={`inline-flex px-2 py-0.5 rounded-full text-xs font-semibold border ${
                              shift.isActive
                                ? 'bg-emerald-100 text-emerald-800 border-emerald-200'
                                : 'bg-slate-100 text-slate-600 border-slate-200'
                            }`}
                          >
                            {shift.isActive ? 'Hoạt động' : 'Ngừng'}
                          </span>
                        </td>
                        {isAdminHr && (
                          <td className="px-5 py-3.5 text-right space-x-1 whitespace-nowrap">
                            <button
                              type="button"
                              onClick={() => openEditShift(shift)}
                              className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                            >
                              <Pencil className="w-4 h-4" />
                            </button>
                            <button
                              type="button"
                              onClick={() => setDeletingShift(shift)}
                              className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer"
                            >
                              <Trash2 className="w-4 h-4" />
                            </button>
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      ) : (
        <div className="space-y-4">
          {isManagement && (
            <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-col sm:flex-row sm:items-center gap-3">
              <span className="text-xs font-semibold text-slate-700 whitespace-nowrap">
                Chọn nhân viên xem lịch:
              </span>
              <select
                aria-label="Chọn nhân viên"
                value={selectedEmployeeId ?? ''}
                onChange={(e) => setManualEmployeeId(Number(e.target.value))}
                className="w-full sm:max-w-md px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
              >
                {(employeesQuery.data ?? []).map((emp) => (
                  <option key={emp.id} value={emp.id}>
                    {emp.firstName} {emp.lastName} ({emp.email})
                  </option>
                ))}
              </select>
            </div>
          )}

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            {!selectedEmployeeId ? (
              <EmptyState
                title="Chưa xác định hồ sơ nhân viên"
                description="Tài khoản của bạn chưa liên kết EmployeeId hoặc chưa có nhân viên được chọn."
              />
            ) : schedulesQuery.isLoading ? (
              <LoadingState label="Đang tải lịch phân ca..." />
            ) : (schedulesQuery.data ?? []).length === 0 ? (
              <EmptyState
                title="Chưa có lịch phân ca riêng"
                description="Nhân viên đang áp dụng ca làm việc mặc định của hệ thống."
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm text-slate-600">
                  <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                    <tr>
                      <th className="px-5 py-3.5">Ca làm việc</th>
                      <th className="px-5 py-3.5">Khung giờ</th>
                      <th className="px-5 py-3.5">Hiệu lực từ</th>
                      <th className="px-5 py-3.5">Đến ngày</th>
                      <th className="px-5 py-3.5">Thứ áp dụng</th>
                      <th className="px-5 py-3.5">Loại ngày</th>
                      <th className="px-5 py-3.5">Ghi chú</th>
                      {canAssignSchedules && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-200">
                    {(schedulesQuery.data ?? []).map((sched) => (
                      <tr key={sched.id} className="hover:bg-slate-50/80 transition-colors">
                        <td className="px-5 py-3.5 font-semibold text-slate-900">{sched.workShiftName}</td>
                        <td className="px-5 py-3.5 font-mono text-xs tabular-nums">
                          {toInputTime(sched.shiftStartTime)} – {toInputTime(sched.shiftEndTime)}
                        </td>
                        <td className="px-5 py-3.5 tabular-nums">{sched.effectiveFrom}</td>
                        <td className="px-5 py-3.5 tabular-nums">{sched.effectiveTo || 'Vô thời hạn'}</td>
                        <td className="px-5 py-3.5">{sched.dayOfWeek ? String(sched.dayOfWeek) : 'Mọi ngày'}</td>
                        <td className="px-5 py-3.5">
                          <span
                            className={`inline-flex px-2 py-0.5 rounded-full text-xs font-semibold border ${
                              sched.isWorkingDay
                                ? 'bg-emerald-100 text-emerald-800 border-emerald-200'
                                : 'bg-slate-100 text-slate-700 border-slate-200'
                            }`}
                          >
                            {sched.isWorkingDay ? 'Ngày làm việc' : 'Ngày nghỉ'}
                          </span>
                        </td>
                        <td className="px-5 py-3.5 text-xs text-slate-500">{sched.notes || '—'}</td>
                        {canAssignSchedules && (
                          <td className="px-5 py-3.5 text-right">
                            <button
                              type="button"
                              onClick={() => setDeletingScheduleId(sched.id)}
                              className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer"
                            >
                              <Trash2 className="w-4 h-4" />
                            </button>
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Shift Create / Edit Modal */}
      <Modal
        open={shiftModalOpen}
        onClose={() => setShiftModalOpen(false)}
        title={editingShift ? 'Cập Nhật Ca Làm Việc' : 'Thêm Ca Làm Việc Mới'}
        maxWidthClass="max-w-lg"
      >
        <form onSubmit={handleSaveShift} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mã ca *</label>
              <input
                type="text"
                required
                disabled={Boolean(editingShift)}
                value={code}
                onChange={(e) => setCode(e.target.value)}
                placeholder="VD: SHIFT-DAY"
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm uppercase disabled:bg-slate-100"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên ca *</label>
              <input
                type="text"
                required
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="VD: Ca hành chính"
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Bắt đầu *</label>
              <input
                type="time"
                required
                value={startTime}
                onChange={(e) => setStartTime(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Kết thúc *</label>
              <input
                type="time"
                required
                value={endTime}
                onChange={(e) => setEndTime(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Nghỉ từ</label>
              <input
                type="time"
                value={breakStart}
                onChange={(e) => setBreakStart(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đến</label>
              <input
                type="time"
                value={breakEnd}
                onChange={(e) => setBreakEnd(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 items-center">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Số phút ân hạn đi muộn (0–120)
              </label>
              <input
                type="number"
                min={0}
                max={120}
                required
                value={gracePeriodMinutes}
                onChange={(e) => setGracePeriodMinutes(Number(e.target.value))}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div className="space-y-2 pt-3">
              <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={isOvernight}
                  onChange={(e) => setIsOvernight(e.target.checked)}
                  className="w-4 h-4 text-blue-600"
                />
                Ca qua đêm (kết thúc ngày hôm sau)
              </label>
              <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  checked={isDefault}
                  onChange={(e) => setIsDefault(e.target.checked)}
                  className="w-4 h-4 text-blue-600"
                />
                Đặt làm ca mặc định
              </label>
              {editingShift && (
                <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={isActive}
                    onChange={(e) => setIsActive(e.target.checked)}
                    className="w-4 h-4 text-blue-600"
                  />
                  Đang áp dụng
                </label>
              )}
            </div>
          </div>

          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setShiftModalOpen(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={createShiftMutation.isPending || updateShiftMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {editingShift ? 'Lưu thay đổi' : 'Tạo ca làm việc'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Assign Schedule Modal */}
      <Modal
        open={scheduleModalOpen}
        onClose={() => setScheduleModalOpen(false)}
        title="Gán Lịch Phân Ca Nhân Viên"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleAssignSchedule} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Nhân viên *</label>
            <select
              required
              value={schedEmpId}
              onChange={(e) => setSchedEmpId(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">-- Chọn nhân viên --</option>
              {(employeesQuery.data ?? []).map((emp) => (
                <option key={emp.id} value={emp.id}>
                  {emp.firstName} {emp.lastName} ({emp.email})
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ca làm việc *</label>
            <select
              required
              value={schedShiftId}
              onChange={(e) => setSchedShiftId(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">-- Chọn ca --</option>
              {shifts
                .filter((s) => s.isActive)
                .map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name} ({toInputTime(s.startTime)}–{toInputTime(s.endTime)})
                  </option>
                ))}
            </select>
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Từ ngày *</label>
              <input
                type="date"
                required
                value={effectiveFrom}
                onChange={(e) => setEffectiveFrom(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đến ngày</label>
              <input
                type="date"
                value={effectiveTo}
                onChange={(e) => setEffectiveTo(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>
          <div className="grid grid-cols-2 gap-3 items-center">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Thứ trong tuần</label>
              <select
                value={dayOfWeek}
                onChange={(e) => setDayOfWeek(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">Áp dụng mọi ngày</option>
                {DAYS_OF_WEEK.map((d) => (
                  <option key={d.value} value={d.value}>
                    {d.label}
                  </option>
                ))}
              </select>
            </div>
            <label className="flex items-center gap-2 text-sm text-slate-700 pt-5 cursor-pointer">
              <input
                type="checkbox"
                checked={isWorkingDay}
                onChange={(e) => setIsWorkingDay(e.target.checked)}
                className="w-4 h-4 text-blue-600"
              />
              Ngày đi làm
            </label>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi chú</label>
            <input
              type="text"
              value={schedNotes}
              onChange={(e) => setSchedNotes(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setScheduleModalOpen(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={assignScheduleMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Gán lịch
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deletingShift)}
        onClose={() => setDeletingShift(null)}
        onConfirm={handleDeleteShift}
        title="Xác nhận xóa ca làm việc"
        description={
          deletingShift
            ? `Bạn có chắc chắn muốn xóa ca "${deletingShift.name}" (${deletingShift.code})?`
            : ''
        }
        confirmLabel="Xóa ca"
        isLoading={deleteShiftMutation.isPending}
      />

      <ConfirmDialog
        open={Boolean(deletingScheduleId)}
        onClose={() => setDeletingScheduleId(null)}
        onConfirm={handleDeleteSchedule}
        title="Xác nhận xóa lịch phân ca"
        description="Bạn có chắc chắn muốn xóa lịch trực này khỏi nhân viên?"
        confirmLabel="Xóa lịch"
        isLoading={deleteScheduleMutation.isPending}
      />
    </div>
  );
}
