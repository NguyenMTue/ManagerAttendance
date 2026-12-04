'use client';

import { useMemo, useState } from 'react';
import { Ban, Check, CheckCircle2, Plus, Timer, XCircle } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import {
  useMyOvertimeRequests,
  useOvertimeMutations,
  usePagedOvertimeRequests,
} from '@/hooks/useOvertime';
import { getErrorMessage, isExecutiveRole, isManagementRole } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { OvertimeRequestDto, RequestStatus } from '@/types';

function toApiTime(val: string): string {
  return val.length === 5 ? `${val}:00` : val;
}

export default function OvertimePage() {
  const { user } = useAuth();
  const toast = useToast();
  const isManagement = isManagementRole(user?.role);
  const isExecutive = isExecutiveRole(user?.role);

  const [activeTab, setActiveTab] = useState<'my' | 'approvals'>('my');

  // Create OT Modal
  const [createOpen, setCreateOpen] = useState(false);
  const [workDate, setWorkDate] = useState(() =>
    new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' })
  );
  const [startTime, setStartTime] = useState('18:00');
  const [endTime, setEndTime] = useState('20:00');
  const [reason, setReason] = useState('');

  // Cancel & Review
  const [cancelling, setCancelling] = useState<OvertimeRequestDto | null>(null);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [statusFilter, setStatusFilter] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [reviewing, setReviewing] = useState<{
    request: OvertimeRequestDto;
    action: 'approve' | 'reject';
  } | null>(null);
  const [reviewNotes, setReviewNotes] = useState('');

  const myOtQuery = useMyOvertimeRequests(Boolean(user?.employeeId));
  const pagedOtQuery = usePagedOvertimeRequests(
    {
      page,
      pageSize,
      status: (statusFilter as RequestStatus) || undefined,
      fromDate: fromDate || undefined,
      toDate: toDate || undefined,
    },
    isManagement && activeTab === 'approvals'
  );

  const {
    createOvertimeMutation,
    cancelOvertimeMutation,
    approveOvertimeMutation,
    rejectOvertimeMutation,
  } = useOvertimeMutations();

  const plannedPreviewHours = useMemo(() => {
    const [sh, sm] = startTime.split(':').map(Number);
    const [eh, em] = endTime.split(':').map(Number);
    if (Number.isNaN(sh) || Number.isNaN(eh)) return 0;
    const diff = eh * 60 + em - (sh * 60 + sm);
    return diff > 0 ? Number((diff / 60).toFixed(2)) : 0;
  }, [startTime, endTime]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await createOvertimeMutation.mutateAsync({
        workDate,
        startTime: toApiTime(startTime),
        endTime: toApiTime(endTime),
        reason: reason.trim(),
      });
      toast.success('Đã gửi đơn đăng ký OT', 'Đơn tăng ca đang chờ quản lý phê duyệt.');
      setCreateOpen(false);
      setReason('');
    } catch (err) {
      toast.error('Gửi đơn OT thất bại', getErrorMessage(err));
    }
  };

  const handleCancel = async () => {
    if (!cancelling) return;
    try {
      await cancelOvertimeMutation.mutateAsync(cancelling.id);
      toast.success('Đã hủy đơn tăng ca', `Đơn OT #${cancelling.id} đã được hủy.`);
      setCancelling(null);
    } catch (err) {
      toast.error('Hủy đơn OT thất bại', getErrorMessage(err));
    }
  };

  const handleReviewSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reviewing) return;
    try {
      const notesPayload = reviewNotes.trim() ? { notes: reviewNotes.trim() } : {};
      if (reviewing.action === 'approve') {
        await approveOvertimeMutation.mutateAsync({ id: reviewing.request.id, dto: notesPayload });
        toast.success('Đã duyệt đơn OT', `Đơn tăng ca #${reviewing.request.id} đã được phê duyệt.`);
      } else {
        await rejectOvertimeMutation.mutateAsync({ id: reviewing.request.id, dto: notesPayload });
        toast.info('Đã từ chối đơn OT', `Đơn tăng ca #${reviewing.request.id} đã bị từ chối.`);
      }
      setReviewing(null);
      setReviewNotes('');
    } catch (err) {
      toast.error('Xử lý đơn OT thất bại', getErrorMessage(err));
    }
  };

  const pagedData = pagedOtQuery.data;
  const approvalRows = pagedData?.items ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Tăng Ca (Overtime)</h1>
          <p className="text-sm text-slate-500 mt-1">
            Đăng ký giờ làm thêm ngoài ca; hệ thống tự tính giờ OT thực tế dựa trên Check-Out thực tế.
          </p>
        </div>

        {user?.employeeId && (
          <button
            type="button"
            onClick={() => setCreateOpen(true)}
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer self-start"
          >
            <Plus className="w-4 h-4" />
            <span>Đăng ký tăng ca</span>
          </button>
        )}
      </div>

      <div className="flex items-center gap-2 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setActiveTab('my')}
          className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
            activeTab === 'my'
              ? 'border-blue-600 text-blue-600'
              : 'border-transparent text-slate-500 hover:text-slate-800'
          }`}
        >
          <Timer className="w-4 h-4" />
          Đơn OT của tôi
        </button>

        {isManagement && (
          <button
            type="button"
            onClick={() => setActiveTab('approvals')}
            className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
              activeTab === 'approvals'
                ? 'border-blue-600 text-blue-600'
                : 'border-transparent text-slate-500 hover:text-slate-800'
            }`}
          >
            <CheckCircle2 className="w-4 h-4" />
            Duyệt đơn tăng ca
          </button>
        )}
      </div>

      {activeTab === 'my' && (
        <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
          {!user?.employeeId ? (
            <div className="p-6 text-sm text-amber-800 bg-amber-50">
              Tài khoản quản trị hiện tại không gắn hồ sơ nhân viên cá nhân.
            </div>
          ) : myOtQuery.isLoading ? (
            <LoadingState label="Đang tải đơn tăng ca..." />
          ) : (myOtQuery.data ?? []).length === 0 ? (
            <EmptyState
              icon={<Timer className="w-6 h-6" />}
              title="Chưa có đơn tăng ca"
              description="Nhấn nút 'Đăng ký tăng ca' để gửi đề xuất làm thêm giờ."
            />
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm text-slate-600">
                <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                  <tr>
                    <th className="px-5 py-3.5">Ngày làm việc</th>
                    <th className="px-5 py-3.5">Khung giờ</th>
                    <th className="px-5 py-3.5">Dự kiến / Thực tế</th>
                    <th className="px-5 py-3.5">Lý do</th>
                    <th className="px-5 py-3.5">Trạng thái</th>
                    <th className="px-5 py-3.5">Ghi chú duyệt</th>
                    <th className="px-5 py-3.5 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200">
                  {(myOtQuery.data ?? []).map((ot) => (
                    <tr key={ot.id} className="hover:bg-slate-50/80 transition-colors">
                      <td className="px-5 py-3.5 font-mono text-xs font-bold text-slate-900 tabular-nums">
                        {ot.workDate}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs tabular-nums whitespace-nowrap">
                        {ot.startTime.slice(0, 5)} – {ot.endTime.slice(0, 5)}
                      </td>
                      <td className="px-5 py-3.5 tabular-nums whitespace-nowrap">
                        <span className="font-bold text-slate-900">{ot.plannedHours}h</span>
                        {ot.actualHours !== null && ot.actualHours !== undefined && (
                          <span className="ml-1.5 text-xs font-semibold text-emerald-700">
                            (Thực tế: {ot.actualHours}h)
                          </span>
                        )}
                      </td>
                      <td className="px-5 py-3.5 text-xs max-w-xs truncate">{ot.reason}</td>
                      <td className="px-5 py-3.5">
                        <StatusBadge status={ot.status} />
                      </td>
                      <td className="px-5 py-3.5 text-xs text-slate-500 max-w-xs truncate">
                        {ot.approverNotes || '—'}
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        {ot.status === 'Pending' && (
                          <button
                            type="button"
                            onClick={() => setCancelling(ot)}
                            className="px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                          >
                            <Ban className="w-3.5 h-3.5" /> Hủy
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {activeTab === 'approvals' && isManagement && (
        <div className="space-y-4">
          <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-wrap items-center gap-3">
            <select
              aria-label="Lọc trạng thái"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value);
                setPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả trạng thái</option>
              <option value="Pending">Chờ duyệt</option>
              <option value="Approved">Đã duyệt</option>
              <option value="Rejected">Từ chối</option>
              <option value="Cancelled">Đã hủy</option>
            </select>

            <input
              type="date"
              aria-label="Từ ngày"
              value={fromDate}
              onChange={(e) => {
                setFromDate(e.target.value);
                setPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm"
            />
            <input
              type="date"
              aria-label="Đến ngày"
              value={toDate}
              onChange={(e) => {
                setToDate(e.target.value);
                setPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            {pagedOtQuery.isLoading ? (
              <LoadingState label="Đang tải danh sách đơn OT..." />
            ) : approvalRows.length === 0 ? (
              <EmptyState title="Không có đơn tăng ca phù hợp" />
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                      <tr>
                        <th className="px-5 py-3.5">Nhân viên</th>
                        <th className="px-5 py-3.5">Ngày OT</th>
                        <th className="px-5 py-3.5">Khung giờ</th>
                        <th className="px-5 py-3.5">Dự kiến / Thực tế</th>
                        <th className="px-5 py-3.5">Lý do</th>
                        <th className="px-5 py-3.5">Trạng thái</th>
                        <th className="px-5 py-3.5 text-right">Thao tác</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {approvalRows.map((ot) => {
                        const isSelf = user?.employeeId === ot.employeeId && !isExecutive;
                        const canAct = ot.status === 'Pending' && !isSelf;

                        return (
                          <tr key={ot.id} className="hover:bg-slate-50/80 transition-colors">
                            <td className="px-5 py-3.5">
                              <div className="font-semibold text-slate-900">{ot.employeeName}</div>
                              <div className="text-xs text-slate-500">{ot.employeeEmail}</div>
                            </td>
                            <td className="px-5 py-3.5 font-mono text-xs tabular-nums">{ot.workDate}</td>
                            <td className="px-5 py-3.5 font-mono text-xs tabular-nums whitespace-nowrap">
                              {ot.startTime.slice(0, 5)} – {ot.endTime.slice(0, 5)}
                            </td>
                            <td className="px-5 py-3.5 tabular-nums whitespace-nowrap">
                              <span className="font-bold text-slate-900">{ot.plannedHours}h</span>
                              {ot.actualHours !== null && ot.actualHours !== undefined && (
                                <span className="ml-1.5 text-xs font-semibold text-emerald-700">
                                  ({ot.actualHours}h)
                                </span>
                              )}
                            </td>
                            <td className="px-5 py-3.5 text-xs max-w-xs truncate">{ot.reason}</td>
                            <td className="px-5 py-3.5">
                              <StatusBadge status={ot.status} />
                            </td>
                            <td className="px-5 py-3.5 text-right whitespace-nowrap space-x-1.5">
                              {canAct ? (
                                <>
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setReviewing({ request: ot, action: 'approve' });
                                      setReviewNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <Check className="w-3.5 h-3.5" /> Duyệt
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setReviewing({ request: ot, action: 'reject' });
                                      setReviewNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-rose-600 hover:bg-rose-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <XCircle className="w-3.5 h-3.5" /> Từ chối
                                  </button>
                                </>
                              ) : (
                                <span className="text-xs text-slate-400">—</span>
                              )}
                            </td>
                          </tr>
                        );
                      })}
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
        </div>
      )}

      {/* Create OT Modal */}
      <Modal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        title="Đăng Ký Tăng Ca (Overtime)"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleCreate} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày tăng ca *</label>
            <input
              type="date"
              required
              value={workDate}
              onChange={(e) => setWorkDate(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="grid grid-cols-2 gap-3">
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
          </div>
          <div className="px-3.5 py-2.5 bg-blue-50 border border-blue-200 rounded-xl text-xs font-semibold text-blue-900 tabular-nums">
            Số giờ OT dự kiến: <strong>{plannedPreviewHours} giờ</strong>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Nội dung / Lý do OT *</label>
            <textarea
              required
              rows={3}
              maxLength={500}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="Mô tả công việc làm thêm giờ..."
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setCreateOpen(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={createOvertimeMutation.isPending || plannedPreviewHours <= 0}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Gửi đăng ký
            </button>
          </div>
        </form>
      </Modal>

      {/* Approve / Reject Modal */}
      <Modal
        open={Boolean(reviewing)}
        onClose={() => setReviewing(null)}
        title={reviewing?.action === 'approve' ? 'Phê Duyệt Đơn Tăng Ca' : 'Từ Chối Đơn Tăng Ca'}
        subtitle={
          reviewing
            ? `${reviewing.request.employeeName} • ${reviewing.request.workDate} (${reviewing.request.plannedHours}h)`
            : undefined
        }
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleReviewSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi chú phê duyệt</label>
            <textarea
              rows={3}
              maxLength={500}
              value={reviewNotes}
              onChange={(e) => setReviewNotes(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setReviewing(null)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={approveOvertimeMutation.isPending || rejectOvertimeMutation.isPending}
              className={`px-4 py-2 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50 ${
                reviewing?.action === 'approve'
                  ? 'bg-emerald-600 hover:bg-emerald-700'
                  : 'bg-rose-600 hover:bg-rose-700'
              }`}
            >
              {reviewing?.action === 'approve' ? 'Xác nhận duyệt' : 'Xác nhận từ chối'}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(cancelling)}
        onClose={() => setCancelling(null)}
        onConfirm={handleCancel}
        title="Xác nhận hủy đơn tăng ca"
        description={
          cancelling
            ? `Bạn có chắc chắn muốn hủy đơn tăng ca ngày ${cancelling.workDate}?`
            : ''
        }
        confirmLabel="Hủy đơn"
        isLoading={cancelOvertimeMutation.isPending}
      />
    </div>
  );
}
