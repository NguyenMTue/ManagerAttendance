'use client';

import { useEffect, useState } from 'react';
import {
  Calendar,
  Check,
  ClipboardCheck,
  Clock,
  Pencil,
  PlayCircle,
  Search,
  Trash2,
  XCircle,
} from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAttendanceMutations, usePagedAttendance } from '@/hooks/useAttendance';
import {
  useApproveAttendanceCorrection,
  useAttendanceCorrections,
  useRejectAttendanceCorrection,
} from '@/hooks/useCorrections';
import { useWorkShifts } from '@/hooks/useShifts';
import {
  getErrorMessage,
  isAdminOrHR,
  isAdminRole,
  isExecutiveRole,
  isManagementRole,
} from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Modal } from '@/components/ui/Modal';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type {
  AttendanceCorrectionRequestDto,
  AttendanceRecordDto,
  AttendanceStatus,
  CorrectionType,
  RequestStatus,
} from '@/types';

function isoToVnDateTimeLocal(iso?: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone: 'Asia/Ho_Chi_Minh',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).formatToParts(d);
  const map = Object.fromEntries(parts.map((p) => [p.type, p.value]));
  const hh = map.hour === '24' ? '00' : map.hour;
  return `${map.year}-${map.month}-${map.day}T${hh}:${map.minute}`;
}

export default function AttendanceManagementPage() {
  const { user } = useAuth();
  const toast = useToast();
  const isAdmin = isAdminRole(user?.role);
  const canEditAttendance = isAdminOrHR(user?.role);
  const canEvaluateAbsences = isAdminOrHR(user?.role);
  const isManagement = isManagementRole(user?.role);
  const isExecutive = isExecutiveRole(user?.role);

  const [activeTab, setActiveTab] = useState<'records' | 'corrections'>('records');

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [sortBy, setSortBy] = useState('arrivalTime');
  const [sortOrder, setSortOrder] = useState<'asc' | 'desc'>('desc');

  const [deletingRecord, setDeletingRecord] = useState<AttendanceRecordDto | null>(null);
  const [editingRecord, setEditingRecord] = useState<AttendanceRecordDto | null>(null);
  const [editArrival, setEditArrival] = useState('');
  const [editDeparture, setEditDeparture] = useState('');
  const [editWorkShiftId, setEditWorkShiftId] = useState<string>('');
  const [editRecalculate, setEditRecalculate] = useState(true);
  const [editStatus, setEditStatus] = useState<string>('');
  const [editNotes, setEditNotes] = useState('');
  const [editAuditReason, setEditAuditReason] = useState('');

  const [showEodModal, setShowEodModal] = useState(false);
  const [eodDate, setEodDate] = useState(() =>
    new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' })
  );

  // Corrections Tab State
  const [corrPage, setCorrPage] = useState(1);
  const [corrPageSize, setCorrPageSize] = useState(20);
  const [corrStatusFilter, setCorrStatusFilter] = useState<string>('');
  const [corrTypeFilter, setCorrTypeFilter] = useState<string>('');
  const [reviewingCorr, setReviewingCorr] = useState<{
    request: AttendanceCorrectionRequestDto;
    action: 'approve' | 'reject';
  } | null>(null);
  const [reviewCorrNotes, setReviewCorrNotes] = useState('');

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(searchInput.trim());
      setPage(1);
    }, 350);
    return () => clearTimeout(timer);
  }, [searchInput]);

  const attendanceQuery = usePagedAttendance(
    {
      page,
      pageSize,
      search: debouncedSearch || undefined,
      status: (statusFilter as AttendanceStatus) || undefined,
      fromDate: fromDate || undefined,
      toDate: toDate || undefined,
      sortBy,
      sortOrder,
    },
    activeTab === 'records'
  );

  const shiftsQuery = useWorkShifts(false, Boolean(editingRecord));
  const correctionsQuery = useAttendanceCorrections(
    {
      page: corrPage,
      pageSize: corrPageSize,
      status: (corrStatusFilter as RequestStatus) || undefined,
      correctionType: (corrTypeFilter as CorrectionType) || undefined,
    },
    isManagement && activeTab === 'corrections'
  );

  const { updateAttendanceMutation, deleteAttendanceMutation, evaluateAbsencesMutation } =
    useAttendanceMutations();
  const approveCorrectionMutation = useApproveAttendanceCorrection();
  const rejectCorrectionMutation = useRejectAttendanceCorrection();

  const openEditModal = (rec: AttendanceRecordDto) => {
    setEditingRecord(rec);
    setEditArrival(isoToVnDateTimeLocal(rec.arrivalTime));
    setEditDeparture(isoToVnDateTimeLocal(rec.departureTime));
    setEditWorkShiftId(rec.workShiftId ? String(rec.workShiftId) : '');
    setEditRecalculate(true);
    setEditStatus('');
    setEditNotes(rec.notes || '');
    setEditAuditReason('');
  };

  const handleUpdateRecord = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingRecord || !editArrival) return;
    try {
      await updateAttendanceMutation.mutateAsync({
        id: editingRecord.id,
        dto: {
          arrivalTime: new Date(`${editArrival}:00+07:00`).toISOString(),
          departureTime: editDeparture ? new Date(`${editDeparture}:00+07:00`).toISOString() : null,
          workShiftId: editWorkShiftId ? Number(editWorkShiftId) : null,
          recalculateMetrics: editRecalculate,
          status: editStatus ? (editStatus as AttendanceStatus) : null,
          notes: editNotes.trim() || undefined,
          auditReason: editAuditReason.trim() || undefined,
        },
      });
      toast.success('Đã cập nhật chấm công', `Bản ghi #${editingRecord.id} đã được lưu & tính lại công.`);
      setEditingRecord(null);
    } catch (err) {
      toast.error('Cập nhật chấm công thất bại', getErrorMessage(err));
    }
  };

  const handleReviewCorrection = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reviewingCorr) return;
    try {
      const dto = reviewCorrNotes.trim() ? { notes: reviewCorrNotes.trim() } : {};
      if (reviewingCorr.action === 'approve') {
        await approveCorrectionMutation.mutateAsync({ id: reviewingCorr.request.id, dto });
        toast.success(
          'Đã duyệt đơn giải trình',
          `Bảng công của ${reviewingCorr.request.employeeName} ngày ${reviewingCorr.request.targetDate} đã được cập nhật.`
        );
      } else {
        await rejectCorrectionMutation.mutateAsync({ id: reviewingCorr.request.id, dto });
        toast.info('Đã từ chối đơn giải trình', `Đơn #${reviewingCorr.request.id} đã bị từ chối.`);
      }
      setReviewingCorr(null);
      setReviewCorrNotes('');
    } catch (err) {
      toast.error('Xử lý giải trình thất bại', getErrorMessage(err));
    }
  };

  const handleDeleteConfirm = async () => {
    if (!deletingRecord) return;
    try {
      await deleteAttendanceMutation.mutateAsync(deletingRecord.id);
      toast.success('Đã xóa bản ghi chấm công', `Đã xóa lượt chấm công #${deletingRecord.id}.`);
      setDeletingRecord(null);
    } catch (err) {
      toast.error('Xóa bản ghi thất bại', getErrorMessage(err));
    }
  };

  const handleEvaluateAbsences = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const result = await evaluateAbsencesMutation.mutateAsync(eodDate || undefined);
      if (result.isHoliday) {
        toast.info(`Ngày ${result.date} là ngày lễ`, 'Miễn trừ đánh giá vắng mặt toàn công ty.');
      } else {
        toast.success(
          `Đã đánh giá ngày ${result.date}`,
          `Ghi nhận vắng: ${result.markedAbsentCount} • Nghỉ phép: ${result.exemptOnLeaveCount} • Đã có công: ${result.alreadyRecordedCount}`
        );
      }
      setShowEodModal(false);
    } catch (err) {
      toast.error('Đánh giá vắng mặt thất bại', getErrorMessage(err));
    }
  };

  const pagedData = attendanceQuery.data;
  const records = pagedData?.items ?? [];
  const pagedCorrections = correctionsQuery.data;
  const corrections = pagedCorrections?.items ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Điểm Danh Toàn Công Ty</h1>
          <p className="text-sm text-slate-500 mt-1">
            Tra cứu lịch sử Check-In / Check-Out theo ca, chỉnh sửa công thủ công và duyệt giải trình chấm công.
          </p>
        </div>

        {canEvaluateAbsences && activeTab === 'records' && (
          <button
            type="button"
            onClick={() => setShowEodModal(true)}
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs flex items-center gap-2 transition-colors cursor-pointer"
          >
            <PlayCircle className="w-4 h-4" />
            <span>Đánh giá vắng mặt (EOD)</span>
          </button>
        )}
      </div>

      {/* Tabs */}
      <div className="flex items-center gap-2 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setActiveTab('records')}
          className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
            activeTab === 'records'
              ? 'border-blue-600 text-blue-600'
              : 'border-transparent text-slate-500 hover:text-slate-800'
          }`}
        >
          <Clock className="w-4 h-4" />
          Lịch sử chấm công
        </button>
        {isManagement && (
          <button
            type="button"
            onClick={() => setActiveTab('corrections')}
            className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
              activeTab === 'corrections'
                ? 'border-blue-600 text-blue-600'
                : 'border-transparent text-slate-500 hover:text-slate-800'
            }`}
          >
            <ClipboardCheck className="w-4 h-4" />
            Duyệt giải trình chấm công
          </button>
        )}
      </div>

      {activeTab === 'records' && (
        <>

      {/* Filter Bar */}
      <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs space-y-3">
        <div className="grid grid-cols-1 md:grid-cols-12 gap-3">
          <div className="relative md:col-span-4">
            <Search className="w-4.5 h-4.5 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" />
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Tìm tên, email hoặc ghi chú..."
              className="w-full pl-9 pr-3 py-2 border border-slate-300 rounded-xl text-sm focus:ring-2 focus:ring-blue-600 focus:outline-hidden"
            />
          </div>

          <div className="md:col-span-2 flex items-center gap-2">
            <Calendar className="w-4 h-4 text-slate-400 shrink-0 hidden sm:block" />
            <select
              aria-label="Lọc trạng thái"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value);
                setPage(1);
              }}
              className="w-full py-2 px-3 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả trạng thái</option>
              <option value="Present">Đúng giờ (Present)</option>
              <option value="Late">Đi muộn (Late)</option>
              <option value="LeftEarly">Về sớm (LeftEarly)</option>
              <option value="Absent">Vắng mặt (Absent)</option>
            </select>
          </div>

          <div className="md:col-span-3 flex items-center gap-2">
            <span className="text-xs text-slate-500 whitespace-nowrap">Từ ngày</span>
            <input
              type="date"
              aria-label="Từ ngày"
              value={fromDate}
              onChange={(e) => {
                setFromDate(e.target.value);
                setPage(1);
              }}
              className="w-full py-2 px-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <div className="md:col-span-3 flex items-center gap-2">
            <span className="text-xs text-slate-500 whitespace-nowrap">Đến ngày</span>
            <input
              type="date"
              aria-label="Đến ngày"
              value={toDate}
              onChange={(e) => {
                setToDate(e.target.value);
                setPage(1);
              }}
              className="w-full py-2 px-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 text-xs pt-1">
          <div className="flex items-center gap-2">
            <span className="text-slate-500 font-medium">Sắp xếp:</span>
            <select
              aria-label="Sắp xếp theo"
              value={sortBy}
              onChange={(e) => setSortBy(e.target.value)}
              className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white text-slate-700"
            >
              <option value="arrivalTime">Giờ Check-In</option>
              <option value="departureTime">Giờ Check-Out</option>
              <option value="employeeName">Tên nhân viên</option>
              <option value="status">Trạng thái</option>
            </select>
            <select
              aria-label="Thứ tự"
              value={sortOrder}
              onChange={(e) => setSortOrder(e.target.value as 'asc' | 'desc')}
              className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white text-slate-700"
            >
              <option value="desc">Mới nhất</option>
              <option value="asc">Cũ nhất</option>
            </select>
          </div>

          {(debouncedSearch || statusFilter || fromDate || toDate) && (
            <button
              type="button"
              onClick={() => {
                setSearchInput('');
                setDebouncedSearch('');
                setStatusFilter('');
                setFromDate('');
                setToDate('');
                setPage(1);
              }}
              className="text-blue-600 hover:underline font-semibold cursor-pointer"
            >
              Đặt lại bộ lọc
            </button>
          )}
        </div>
      </div>

      {/* Data Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {attendanceQuery.isLoading ? (
          <LoadingState label="Đang tải danh sách điểm danh..." />
        ) : records.length === 0 ? (
          <EmptyState
            title="Không có bản ghi chấm công"
            description="Không tìm thấy lượt điểm danh phù hợp với điều kiện lọc."
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm text-slate-600">
                <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                  <tr>
                    <th className="px-5 py-3.5">Nhân viên</th>
                    <th className="px-5 py-3.5">Ca làm việc</th>
                    <th className="px-5 py-3.5">Giờ vào</th>
                    <th className="px-5 py-3.5">Giờ ra</th>
                    <th className="px-5 py-3.5">Giờ công / OT</th>
                    <th className="px-5 py-3.5">Trạng thái</th>
                    <th className="px-5 py-3.5">Xác thực vị trí</th>
                    <th className="px-5 py-3.5">Ghi chú</th>
                    {(canEditAttendance || isAdmin) && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200">
                  {records.map((rec) => (
                    <tr key={rec.id} className="hover:bg-slate-50/80 transition-colors">
                      <td className="px-5 py-3.5">
                        <div className="font-semibold text-slate-900">{rec.employeeName}</div>
                        <div className="text-xs text-slate-500">{rec.employeeEmail}</div>
                      </td>
                      <td className="px-5 py-3.5 text-slate-700 whitespace-nowrap">
                        {rec.workShiftName || 'Mặc định'}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-800 tabular-nums whitespace-nowrap">
                        {new Date(rec.arrivalTime).toLocaleString('vi-VN', {
                          timeZone: 'Asia/Ho_Chi_Minh',
                        })}
                        {rec.lateMinutes > 0 && (
                          <span className="block text-[11px] text-amber-700 font-sans font-semibold">
                            Muộn {rec.lateMinutes} phút
                          </span>
                        )}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-800 tabular-nums whitespace-nowrap">
                        {rec.departureTime
                          ? new Date(rec.departureTime).toLocaleString('vi-VN', {
                              timeZone: 'Asia/Ho_Chi_Minh',
                            })
                          : '—'}
                        {rec.earlyLeaveMinutes > 0 && (
                          <span className="block text-[11px] text-orange-700 font-sans font-semibold">
                            Sớm {rec.earlyLeaveMinutes} phút
                          </span>
                        )}
                      </td>
                      <td className="px-5 py-3.5 tabular-nums whitespace-nowrap">
                        <span className="font-semibold text-slate-900">{rec.workingHours}h</span>
                        {rec.overtimeHours > 0 && (
                          <span className="ml-1.5 text-xs font-semibold text-indigo-700">
                            +{rec.overtimeHours}h OT
                          </span>
                        )}
                      </td>
                      <td className="px-5 py-3.5">
                        <StatusBadge status={rec.status} />
                      </td>
                      <td
                        className="px-5 py-3.5"
                        title={[
                          rec.checkInIp ? `IP In: ${rec.checkInIp}` : null,
                          rec.checkInLatitude != null && rec.checkInLongitude != null
                            ? `GPS In: ${rec.checkInLatitude}, ${rec.checkInLongitude}`
                            : null,
                          rec.checkOutIp ? `IP Out: ${rec.checkOutIp}` : null,
                        ]
                          .filter(Boolean)
                          .join(' | ')}
                      >
                        <StatusBadge status={rec.locationValidationStatus} />
                      </td>
                      <td className="px-5 py-3.5 text-xs text-slate-500 max-w-[200px] truncate">
                        {rec.notes || '—'}
                      </td>
                      {(canEditAttendance || isAdmin) && (
                        <td className="px-5 py-3.5 text-right whitespace-nowrap space-x-1">
                          {canEditAttendance && (
                            <button
                              type="button"
                              onClick={() => openEditModal(rec)}
                              title="Chỉnh sửa giờ công (Admin/HR)"
                              aria-label={`Sửa bản ghi #${rec.id}`}
                              className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                            >
                              <Pencil className="w-4 h-4" />
                            </button>
                          )}
                          {isAdmin && (
                            <button
                              type="button"
                              onClick={() => setDeletingRecord(rec)}
                              title="Xóa bản ghi điểm danh"
                              aria-label={`Xóa bản ghi #${rec.id}`}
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
        </>
      )}

      {activeTab === 'corrections' && isManagement && (
        <div className="space-y-4">
          <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-wrap items-center gap-3">
            <select
              aria-label="Lọc trạng thái giải trình"
              value={corrStatusFilter}
              onChange={(e) => {
                setCorrStatusFilter(e.target.value);
                setCorrPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả trạng thái</option>
              <option value="Pending">Chờ duyệt (Pending)</option>
              <option value="Approved">Đã duyệt (Approved)</option>
              <option value="Rejected">Từ chối (Rejected)</option>
              <option value="Cancelled">Đã hủy (Cancelled)</option>
            </select>

            <select
              aria-label="Lọc loại giải trình"
              value={corrTypeFilter}
              onChange={(e) => {
                setCorrTypeFilter(e.target.value);
                setCorrPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả loại giải trình</option>
              <option value="ForgotCheckIn">Quên Check-In</option>
              <option value="ForgotCheckOut">Quên Check-Out</option>
              <option value="WrongTime">Sai giờ công</option>
              <option value="MissingRecord">Bổ sung công thiếu</option>
            </select>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            {correctionsQuery.isLoading ? (
              <LoadingState label="Đang tải danh sách giải trình chấm công..." />
            ) : corrections.length === 0 ? (
              <EmptyState
                title="Không có đơn giải trình nào"
                description="Thử thay đổi bộ lọc trạng thái hoặc loại giải trình."
              />
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                      <tr>
                        <th className="px-5 py-3.5">Nhân viên</th>
                        <th className="px-5 py-3.5">Ngày công</th>
                        <th className="px-5 py-3.5">Loại</th>
                        <th className="px-5 py-3.5">Giờ đề xuất</th>
                        <th className="px-5 py-3.5">Lý do</th>
                        <th className="px-5 py-3.5">Trạng thái</th>
                        <th className="px-5 py-3.5 text-right">Phê duyệt</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {corrections.map((req) => {
                        const isSelf = user?.employeeId === req.employeeId && !isExecutive;
                        const canAct = !isSelf && req.status === 'Pending';

                        return (
                          <tr key={req.id} className="hover:bg-slate-50/80 transition-colors">
                            <td className="px-5 py-3.5">
                              <div className="font-semibold text-slate-900">{req.employeeName}</div>
                              <div className="text-xs text-slate-500">{req.employeeEmail}</div>
                            </td>
                            <td className="px-5 py-3.5 font-mono text-xs font-semibold text-slate-900">
                              {req.targetDate}
                            </td>
                            <td className="px-5 py-3.5">
                              <StatusBadge status={req.correctionType} />
                            </td>
                            <td className="px-5 py-3.5 font-mono text-xs tabular-nums">
                              <div>
                                Vào:{' '}
                                {req.requestedArrivalTime
                                  ? new Date(req.requestedArrivalTime).toLocaleString('vi-VN', {
                                      timeZone: 'Asia/Ho_Chi_Minh',
                                    })
                                  : '—'}
                              </div>
                              <div>
                                Ra:{' '}
                                {req.requestedDepartureTime
                                  ? new Date(req.requestedDepartureTime).toLocaleString('vi-VN', {
                                      timeZone: 'Asia/Ho_Chi_Minh',
                                    })
                                  : '—'}
                              </div>
                            </td>
                            <td className="px-5 py-3.5 text-xs max-w-xs truncate">{req.reason}</td>
                            <td className="px-5 py-3.5">
                              <StatusBadge status={req.status} />
                            </td>
                            <td className="px-5 py-3.5 text-right whitespace-nowrap space-x-1.5">
                              {canAct ? (
                                <>
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setReviewingCorr({ request: req, action: 'approve' });
                                      setReviewCorrNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <Check className="w-3.5 h-3.5" /> Duyệt
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setReviewingCorr({ request: req, action: 'reject' });
                                      setReviewCorrNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-rose-600 hover:bg-rose-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <XCircle className="w-3.5 h-3.5" /> Từ chối
                                  </button>
                                </>
                              ) : (
                                <span className="text-xs text-slate-400">
                                  {req.approverNotes || '—'}
                                </span>
                              )}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>

                {pagedCorrections && (
                  <Pagination
                    page={pagedCorrections.page}
                    pageSize={pagedCorrections.pageSize}
                    totalCount={pagedCorrections.totalCount}
                    totalPages={pagedCorrections.totalPages}
                    onPageChange={setCorrPage}
                    onPageSizeChange={(size) => {
                      setCorrPageSize(size);
                      setCorrPage(1);
                    }}
                  />
                )}
              </>
            )}
          </div>
        </div>
      )}

      {/* Manual Attendance Edit Modal (Admin/HR) */}
      <Modal
        open={Boolean(editingRecord)}
        onClose={() => setEditingRecord(null)}
        title="Chỉnh Sửa Bản Ghi Chấm Công"
        subtitle={
          editingRecord
            ? `${editingRecord.employeeName} • Bản ghi #${editingRecord.id}`
            : undefined
        }
        maxWidthClass="max-w-lg"
      >
        <form onSubmit={handleUpdateRecord} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Giờ vào ca *</label>
              <input
                type="datetime-local"
                required
                value={editArrival}
                onChange={(e) => setEditArrival(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-xs"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Giờ ra về</label>
              <input
                type="datetime-local"
                value={editDeparture}
                onChange={(e) => setEditDeparture(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-xs"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ca áp dụng</label>
              <select
                value={editWorkShiftId}
                onChange={(e) => setEditWorkShiftId(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">Giữ nguyên / Tự động</option>
                {(shiftsQuery.data ?? []).map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi đè trạng thái</label>
              <select
                value={editStatus}
                onChange={(e) => setEditStatus(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="">Tự động từ ca làm việc</option>
                <option value="Present">Đúng giờ (Present)</option>
                <option value="Late">Đi muộn (Late)</option>
                <option value="LeftEarly">Về sớm (LeftEarly)</option>
                <option value="Absent">Vắng mặt (Absent)</option>
              </select>
            </div>
          </div>

          <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
            <input
              type="checkbox"
              checked={editRecalculate}
              onChange={(e) => setEditRecalculate(e.target.checked)}
              className="w-4 h-4 text-blue-600"
            />
            Tự động tính lại đi muộn / về sớm / giờ công / OT
          </label>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi chú công</label>
            <input
              type="text"
              value={editNotes}
              onChange={(e) => setEditNotes(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              Lý do điều chỉnh (Audit Log)
            </label>
            <input
              type="text"
              maxLength={300}
              value={editAuditReason}
              onChange={(e) => setEditAuditReason(e.target.value)}
              placeholder="VD: Điều chỉnh theo xác nhận của trưởng bộ phận"
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setEditingRecord(null)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={updateAttendanceMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {updateAttendanceMutation.isPending ? 'Đang lưu...' : 'Lưu chỉnh sửa'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Approve / Reject Correction Modal */}
      <Modal
        open={Boolean(reviewingCorr)}
        onClose={() => setReviewingCorr(null)}
        title={reviewingCorr?.action === 'approve' ? 'Phê Duyệt Giải Trình' : 'Từ Chối Giải Trình'}
        subtitle={
          reviewingCorr
            ? `${reviewingCorr.request.employeeName} • Ngày ${reviewingCorr.request.targetDate}`
            : undefined
        }
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleReviewCorrection} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              Ghi chú phê duyệt
            </label>
            <textarea
              rows={3}
              maxLength={500}
              value={reviewCorrNotes}
              onChange={(e) => setReviewCorrNotes(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setReviewingCorr(null)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={approveCorrectionMutation.isPending || rejectCorrectionMutation.isPending}
              className={`px-4 py-2 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50 ${
                reviewingCorr?.action === 'approve'
                  ? 'bg-emerald-600 hover:bg-emerald-700'
                  : 'bg-rose-600 hover:bg-rose-700'
              }`}
            >
              {reviewingCorr?.action === 'approve' ? 'Xác nhận duyệt' : 'Xác nhận từ chối'}
            </button>
          </div>
        </form>
      </Modal>

      {/* EOD Evaluate Absences Modal */}
      <Modal
        open={showEodModal}
        onClose={() => setShowEodModal(false)}
        title="Đánh Giá Vắng Mặt Cuối Ngày"
        subtitle="Quét nhân viên có lịch làm việc nhưng chưa check-in (miễn trừ ngày lễ & đơn nghỉ phép đã duyệt)"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleEvaluateAbsences} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1.5">Ngày cần đánh giá</label>
            <input
              type="date"
              required
              value={eodDate}
              onChange={(e) => setEodDate(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setShowEodModal(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={evaluateAbsencesMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {evaluateAbsencesMutation.isPending ? 'Đang xử lý...' : 'Chạy đánh giá'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Delete Confirm Dialog */}
      <ConfirmDialog
        open={Boolean(deletingRecord)}
        onClose={() => setDeletingRecord(null)}
        onConfirm={handleDeleteConfirm}
        title="Xác nhận xóa bản ghi chấm công"
        description={
          deletingRecord
            ? `Bạn có chắc chắn muốn xóa lượt chấm công #${deletingRecord.id} của nhân viên ${deletingRecord.employeeName}?`
            : ''
        }
        confirmLabel="Xóa bản ghi"
        isLoading={deleteAttendanceMutation.isPending}
      />
    </div>
  );
}
