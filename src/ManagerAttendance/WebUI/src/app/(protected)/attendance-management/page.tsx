'use client';

import { useEffect, useState } from 'react';
import { Calendar, PlayCircle, Search, Trash2 } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAttendanceMutations, usePagedAttendance } from '@/hooks/useAttendance';
import { getErrorMessage, isAdminOrHR, isAdminRole } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Modal } from '@/components/ui/Modal';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { AttendanceRecordDto, AttendanceStatus } from '@/types';

export default function AttendanceManagementPage() {
  const { user } = useAuth();
  const toast = useToast();
  const isAdmin = isAdminRole(user?.role);
  const canEvaluateAbsences = isAdminOrHR(user?.role);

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
  const [showEodModal, setShowEodModal] = useState(false);
  const [eodDate, setEodDate] = useState(() =>
    new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' })
  );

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
    true
  );

  const { deleteAttendanceMutation, evaluateAbsencesMutation } = useAttendanceMutations();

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

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Điểm Danh Toàn Công Ty</h1>
          <p className="text-sm text-slate-500 mt-1">
            Tra cứu lịch sử Check-In / Check-Out theo ca, lọc theo trạng thái và khoảng ngày.
          </p>
        </div>

        {canEvaluateAbsences && (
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
                    <th className="px-5 py-3.5">Ghi chú</th>
                    {isAdmin && <th className="px-5 py-3.5 text-right">Thao tác</th>}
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
                      <td className="px-5 py-3.5 text-xs text-slate-500 max-w-[200px] truncate">
                        {rec.notes || '—'}
                      </td>
                      {isAdmin && (
                        <td className="px-5 py-3.5 text-right">
                          <button
                            type="button"
                            onClick={() => setDeletingRecord(rec)}
                            title="Xóa bản ghi điểm danh"
                            aria-label={`Xóa bản ghi #${rec.id}`}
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
