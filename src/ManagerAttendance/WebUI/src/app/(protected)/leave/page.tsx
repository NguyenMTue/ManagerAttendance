'use client';

import { useState } from 'react';
import {
  Ban,
  CalendarOff,
  Check,
  CheckCircle2,
  Plus,
  Settings2,
  XCircle,
} from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAllEmployees } from '@/hooks/useEmployees';
import {
  useLeaveMutations,
  useLeaveTypes,
  useMyLeaveBalances,
  useMyLeaveRequests,
  usePagedLeaveRequests,
} from '@/hooks/useLeave';
import {
  getErrorMessage,
  isAdminOrHR,
  isExecutiveRole,
  isManagementRole,
} from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { LeaveRequestDto, LeaveSession, RequestStatus } from '@/types';

export default function LeavePage() {
  const { user } = useAuth();
  const toast = useToast();
  const isManagement = isManagementRole(user?.role);
  const isAdminHr = isAdminOrHR(user?.role);
  const isExecutive = isExecutiveRole(user?.role);
  const currentYear = new Date().getFullYear();
  const [todayVn] = useState(() =>
    new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' })
  );

  const [activeTab, setActiveTab] = useState<'my' | 'approvals' | 'config'>('my');

  // Create Leave Request Modal
  const [createOpen, setCreateOpen] = useState(false);
  const [leaveTypeId, setLeaveTypeId] = useState('');
  const [session, setSession] = useState<LeaveSession>('FullDay');
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [reason, setReason] = useState('');

  // Cancel Confirm
  const [cancellingRequest, setCancellingRequest] = useState<LeaveRequestDto | null>(null);

  // Approvals Tab Filter & Review Modal
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [typeFilter, setTypeFilter] = useState<string>('');
  const [reviewing, setReviewing] = useState<{
    request: LeaveRequestDto;
    action: 'approve' | 'reject';
  } | null>(null);
  const [reviewNotes, setReviewNotes] = useState('');

  // Config Tab (LeaveType + UpsertBalance)
  const [newTypeModal, setNewTypeModal] = useState(false);
  const [ltCode, setLtCode] = useState('');
  const [ltName, setLtName] = useState('');
  const [ltDays, setLtDays] = useState(12);
  const [ltPaid, setLtPaid] = useState(true);
  const [ltRequiresBalance, setLtRequiresBalance] = useState(true);
  const [ltDesc, setLtDesc] = useState('');

  const [balEmpId, setBalEmpId] = useState('');
  const [balTypeId, setBalTypeId] = useState('');
  const [balYear, setBalYear] = useState(currentYear);
  const [balDays, setBalDays] = useState(12);
  const [rolloverTargetYear, setRolloverTargetYear] = useState(currentYear);
  const [maxCarryOverDays, setMaxCarryOverDays] = useState(5);

  const leaveTypesQuery = useLeaveTypes(false, true);
  const myBalancesQuery = useMyLeaveBalances(currentYear, Boolean(user?.employeeId));
  const myRequestsQuery = useMyLeaveRequests(Boolean(user?.employeeId));
  const pagedRequestsQuery = usePagedLeaveRequests(
    {
      page,
      pageSize,
      status: (statusFilter as RequestStatus) || undefined,
      leaveTypeId: typeFilter ? Number(typeFilter) : undefined,
    },
    isManagement && activeTab === 'approvals'
  );
  const employeesQuery = useAllEmployees(isAdminHr && activeTab === 'config');

  const {
    createLeaveRequestMutation,
    cancelLeaveRequestMutation,
    approveLeaveRequestMutation,
    rejectLeaveRequestMutation,
    createLeaveTypeMutation,
    upsertLeaveBalanceMutation,
    rolloverLeaveBalancesMutation,
  } = useLeaveMutations();

  const leaveTypes = leaveTypesQuery.data ?? [];

  const openCreateModal = () => {
    setLeaveTypeId(leaveTypes[0]?.id ? String(leaveTypes[0].id) : '');
    const today = new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
    setSession('FullDay');
    setStartDate(today);
    setEndDate(today);
    setReason('');
    setCreateOpen(true);
  };

  const handleSessionChange = (nextSession: LeaveSession) => {
    setSession(nextSession);
    if (nextSession !== 'FullDay' && startDate) {
      setEndDate(startDate);
    }
  };

  const handleCreateRequest = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await createLeaveRequestMutation.mutateAsync({
        leaveTypeId: Number(leaveTypeId),
        startDate,
        endDate: session !== 'FullDay' ? startDate : endDate,
        session,
        reason: reason.trim(),
      });
      toast.success('Đã gửi đơn nghỉ phép', 'Đơn của bạn đang chờ cấp quản lý phê duyệt.');
      setCreateOpen(false);
    } catch (err) {
      toast.error('Gửi đơn thất bại', getErrorMessage(err));
    }
  };

  const handleCancelConfirm = async () => {
    if (!cancellingRequest) return;
    try {
      await cancelLeaveRequestMutation.mutateAsync(cancellingRequest.id);
      toast.success('Đã hủy đơn nghỉ phép', `Đơn #${cancellingRequest.id} đã được hủy.`);
      setCancellingRequest(null);
    } catch (err) {
      toast.error('Hủy đơn thất bại', getErrorMessage(err));
    }
  };

  const handleReviewSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reviewing) return;
    try {
      const notesPayload = reviewNotes.trim() ? { notes: reviewNotes.trim() } : {};
      if (reviewing.action === 'approve') {
        const res = await approveLeaveRequestMutation.mutateAsync({
          id: reviewing.request.id,
          dto: notesPayload,
        });
        toast.success(
          res.status === 'PendingExecutive'
            ? 'Đã duyệt bước 1 (chuyển Giám đốc)'
            : 'Đã phê duyệt đơn nghỉ phép',
          `Đơn #${res.id} hiện ở trạng thái: ${res.status}.`
        );
      } else {
        await rejectLeaveRequestMutation.mutateAsync({
          id: reviewing.request.id,
          dto: notesPayload,
        });
        toast.info('Đã từ chối đơn nghỉ phép', `Đơn #${reviewing.request.id} đã bị từ chối.`);
      }
      setReviewing(null);
      setReviewNotes('');
    } catch (err) {
      toast.error('Xử lý đơn thất bại', getErrorMessage(err));
    }
  };

  const handleCreateLeaveType = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await createLeaveTypeMutation.mutateAsync({
        code: ltCode.trim().toUpperCase(),
        name: ltName.trim(),
        defaultDaysPerYear: Number(ltDays),
        isPaid: ltPaid,
        requiresBalance: ltRequiresBalance,
        description: ltDesc.trim() || undefined,
      });
      toast.success('Đã tạo loại nghỉ phép', ltName);
      setNewTypeModal(false);
      setLtCode('');
      setLtName('');
      setLtDesc('');
    } catch (err) {
      toast.error('Tạo loại phép thất bại', getErrorMessage(err));
    }
  };

  const handleUpsertBalance = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await upsertLeaveBalanceMutation.mutateAsync({
        employeeId: Number(balEmpId),
        leaveTypeId: Number(balTypeId),
        year: Number(balYear),
        entitledDays: Number(balDays),
      });
      toast.success('Đã cập nhật quỹ phép năm');
    } catch (err) {
      toast.error('Cập nhật quỹ phép thất bại', getErrorMessage(err));
    }
  };

  const handleRolloverBalances = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const res = await rolloverLeaveBalancesMutation.mutateAsync({
        targetYear: Number(rolloverTargetYear),
        maxCarryOverDays: Number(maxCarryOverDays),
      });
      toast.success(
        `Đã cộng dồn phép năm ${res.targetYear}`,
        `Xử lý ${res.employeesProcessed} nhân viên • Tạo mới ${res.balancesCreated} • Cập nhật ${res.balancesUpdated} • Cộng dồn ${res.totalCarriedOverDays} ngày.`
      );
    } catch (err) {
      toast.error('Cộng dồn phép năm thất bại', getErrorMessage(err));
    }
  };

  const pagedApprovals = pagedRequestsQuery.data;
  const approvalRows = pagedApprovals?.items ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Nghỉ Phép</h1>
          <p className="text-sm text-slate-500 mt-1">
            Theo dõi quỹ phép năm, đăng ký nghỉ phép và quy trình duyệt 2 cấp (Manager ≤ 3 ngày, Director &gt; 3 ngày).
          </p>
        </div>

        {user?.employeeId && (
          <button
            type="button"
            onClick={openCreateModal}
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer self-start"
          >
            <Plus className="w-4 h-4" />
            <span>Tạo đơn nghỉ phép</span>
          </button>
        )}
      </div>

      {/* Tabs */}
      <div className="flex flex-wrap items-center gap-2 border-b border-slate-200">
        <button
          type="button"
          onClick={() => setActiveTab('my')}
          className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
            activeTab === 'my'
              ? 'border-blue-600 text-blue-600'
              : 'border-transparent text-slate-500 hover:text-slate-800'
          }`}
        >
          <CalendarOff className="w-4 h-4" />
          Quỹ phép & Đơn của tôi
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
            Duyệt đơn nghỉ phép
          </button>
        )}

        {isAdminHr && (
          <button
            type="button"
            onClick={() => setActiveTab('config')}
            className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
              activeTab === 'config'
                ? 'border-blue-600 text-blue-600'
                : 'border-transparent text-slate-500 hover:text-slate-800'
            }`}
          >
            <Settings2 className="w-4 h-4" />
            Cấu hình loại & Quỹ phép
          </button>
        )}
      </div>

      {activeTab === 'my' && (
        <div className="space-y-6">
          {/* Balances */}
          {user?.employeeId ? (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
              {myBalancesQuery.isLoading ? (
                <div className="col-span-full bg-white rounded-2xl border border-slate-200 p-6 text-sm text-slate-500">
                  Đang tải quỹ phép năm {currentYear}...
                </div>
              ) : (myBalancesQuery.data ?? []).length === 0 ? (
                <div className="col-span-full bg-white rounded-2xl border border-slate-200 p-5 text-sm text-slate-600">
                  Chưa có bản ghi quỹ phép riêng cho năm {currentYear}; hệ thống sẽ tự khởi tạo theo hạn mức mặc định của loại phép khi bạn gửi/duyệt đơn.
                </div>
              ) : (
                (myBalancesQuery.data ?? []).map((bal) => {
                  const totalQuota = bal.entitledDays + (bal.carriedOverDays || 0);
                  const pct = totalQuota > 0 ? Math.min(100, (bal.usedDays / totalQuota) * 100) : 0;
                  return (
                    <div
                      key={bal.id}
                      className="bg-white p-5 rounded-2xl border border-slate-200 shadow-xs space-y-3"
                    >
                      <div className="flex items-center justify-between">
                        <div>
                          <span className="text-xs font-mono font-bold text-blue-700 bg-blue-50 px-2 py-0.5 rounded-md">
                            {bal.leaveTypeCode}
                          </span>
                          <h3 className="text-sm font-bold text-slate-900 mt-1.5">{bal.leaveTypeName}</h3>
                        </div>
                        <div className="text-right tabular-nums">
                          <div className="text-2xl font-extrabold text-blue-600">{bal.remainingDays}</div>
                          <div className="text-[11px] text-slate-500">còn lại / {totalQuota} ngày</div>
                        </div>
                      </div>
                      <div className="w-full h-2 bg-slate-100 rounded-full overflow-hidden">
                        <div
                          className="h-full bg-blue-600 rounded-full"
                          style={{ width: `${Math.max(0, 100 - pct)}%` }}
                        />
                      </div>
                      <div className="flex items-center justify-between text-xs text-slate-500 tabular-nums">
                        <span>Đã sử dụng: {bal.usedDays} ngày</span>
                        {bal.carriedOverDays > 0 && (
                          <span className="text-indigo-700 font-semibold">+{bal.carriedOverDays} chuyển sang</span>
                        )}
                      </div>
                    </div>
                  );
                })
              )}
            </div>
          ) : (
            <div className="bg-amber-50 border border-amber-200 text-amber-800 rounded-2xl p-4 text-sm">
              Tài khoản quản trị hiện tại không gắn hồ sơ nhân viên cá nhân. Vui lòng chuyển sang tab Duyệt đơn hoặc Cấu hình.
            </div>
          )}

          {/* My Requests Table */}
          {user?.employeeId && (
            <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
              <div className="px-6 py-4 border-b border-slate-200">
                <h2 className="text-base font-bold text-slate-900">Đơn Nghỉ Phép Của Tôi</h2>
              </div>
              {myRequestsQuery.isLoading ? (
                <LoadingState label="Đang tải danh sách đơn..." />
              ) : (myRequestsQuery.data ?? []).length === 0 ? (
                <EmptyState
                  title="Bạn chưa có đơn nghỉ phép nào"
                  description="Nhấn nút 'Tạo đơn nghỉ phép' khi cần đăng ký ngày nghỉ."
                />
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                      <tr>
                        <th className="px-5 py-3.5">Loại phép</th>
                        <th className="px-5 py-3.5">Thời gian</th>
                        <th className="px-5 py-3.5">Số ngày</th>
                        <th className="px-5 py-3.5">Lý do</th>
                        <th className="px-5 py-3.5">Trạng thái</th>
                        <th className="px-5 py-3.5">Ghi chú duyệt</th>
                        <th className="px-5 py-3.5 text-right">Thao tác</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {(myRequestsQuery.data ?? []).map((req) => {
                        const canCancel =
                          req.status === 'Pending' ||
                          req.status === 'PendingExecutive' ||
                          (req.status === 'Approved' && (isAdminHr || req.startDate > todayVn));
                        return (
                          <tr key={req.id} className="hover:bg-slate-50/80 transition-colors">
                            <td className="px-5 py-3.5 font-semibold text-slate-900">
                              {req.leaveTypeName}
                            </td>
                            <td className="px-5 py-3.5 font-mono text-xs tabular-nums whitespace-nowrap">
                              {req.startDate} → {req.endDate}
                            </td>
                            <td className="px-5 py-3.5 font-bold text-slate-900 tabular-nums space-y-1">
                              <div>{req.totalDays} ngày</div>
                              {req.session && req.session !== 'FullDay' && (
                                <StatusBadge status={req.session} />
                              )}
                            </td>
                            <td className="px-5 py-3.5 text-xs max-w-xs truncate">{req.reason}</td>
                            <td className="px-5 py-3.5">
                              <StatusBadge status={req.status} />
                            </td>
                            <td className="px-5 py-3.5 text-xs text-slate-500 max-w-xs truncate">
                              {req.approverNotes || '—'}
                            </td>
                            <td className="px-5 py-3.5 text-right">
                              {canCancel && (
                                <button
                                  type="button"
                                  onClick={() => setCancellingRequest(req)}
                                  className="px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                >
                                  <Ban className="w-3.5 h-3.5" /> Hủy đơn
                                </button>
                              )}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          )}
        </div>
      )}

      {activeTab === 'approvals' && isManagement && (
        <div className="space-y-4">
          <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-wrap items-center gap-3">
            <select
              aria-label="Lọc trạng thái đơn"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value);
                setPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả trạng thái</option>
              <option value="Pending">Chờ duyệt (Pending)</option>
              <option value="PendingExecutive">Chờ Giám đốc (PendingExecutive)</option>
              <option value="Approved">Đã duyệt (Approved)</option>
              <option value="Rejected">Từ chối (Rejected)</option>
              <option value="Cancelled">Đã hủy (Cancelled)</option>
            </select>

            <select
              aria-label="Lọc loại phép"
              value={typeFilter}
              onChange={(e) => {
                setTypeFilter(e.target.value);
                setPage(1);
              }}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả loại phép</option>
              {leaveTypes.map((lt) => (
                <option key={lt.id} value={lt.id}>
                  {lt.name}
                </option>
              ))}
            </select>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
            {pagedRequestsQuery.isLoading ? (
              <LoadingState label="Đang tải danh sách đơn cần duyệt..." />
            ) : approvalRows.length === 0 ? (
              <EmptyState title="Không có đơn nghỉ phép nào" description="Thử thay đổi bộ lọc trạng thái." />
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                      <tr>
                        <th className="px-5 py-3.5">Nhân viên</th>
                        <th className="px-5 py-3.5">Loại phép</th>
                        <th className="px-5 py-3.5">Thời gian</th>
                        <th className="px-5 py-3.5">Số ngày</th>
                        <th className="px-5 py-3.5">Lý do</th>
                        <th className="px-5 py-3.5">Trạng thái</th>
                        <th className="px-5 py-3.5 text-right">Phê duyệt</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {approvalRows.map((req) => {
                        const isSelf = user?.employeeId === req.employeeId && !isExecutive;
                        const canAct =
                          !isSelf &&
                          (req.status === 'Pending' ||
                            (req.status === 'PendingExecutive' && isExecutive));

                        return (
                          <tr key={req.id} className="hover:bg-slate-50/80 transition-colors">
                            <td className="px-5 py-3.5">
                              <div className="font-semibold text-slate-900">{req.employeeName}</div>
                              <div className="text-xs text-slate-500">{req.employeeEmail}</div>
                            </td>
                            <td className="px-5 py-3.5 font-medium text-slate-800">{req.leaveTypeName}</td>
                            <td className="px-5 py-3.5 font-mono text-xs tabular-nums whitespace-nowrap">
                              {req.startDate} → {req.endDate}
                            </td>
                            <td className="px-5 py-3.5 tabular-nums whitespace-nowrap space-y-1">
                              <span className="font-bold text-slate-900">{req.totalDays} ngày</span>
                              {req.session && req.session !== 'FullDay' && (
                                <div>
                                  <StatusBadge status={req.session} />
                                </div>
                              )}
                              {req.totalDays > 3 && (
                                <span className="block text-[11px] text-indigo-700 font-semibold">
                                  Cần duyệt 2 cấp
                                </span>
                              )}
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
                                      setReviewing({ request: req, action: 'approve' });
                                      setReviewNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-emerald-600 hover:bg-emerald-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <Check className="w-3.5 h-3.5" /> Duyệt
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setReviewing({ request: req, action: 'reject' });
                                      setReviewNotes('');
                                    }}
                                    className="px-2.5 py-1 bg-rose-600 hover:bg-rose-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                  >
                                    <XCircle className="w-3.5 h-3.5" /> Từ chối
                                  </button>
                                </>
                              ) : isAdminHr && req.status === 'Approved' ? (
                                <button
                                  type="button"
                                  onClick={() => setCancellingRequest(req)}
                                  className="px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                                >
                                  <Ban className="w-3.5 h-3.5" /> Hủy & Hoàn phép
                                </button>
                              ) : (
                                <span className="text-xs text-slate-400">
                                  {req.status === 'PendingExecutive' && !isExecutive
                                    ? 'Chờ Giám đốc'
                                    : '—'}
                                </span>
                              )}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>

                {pagedApprovals && (
                  <Pagination
                    page={pagedApprovals.page}
                    pageSize={pagedApprovals.pageSize}
                    totalCount={pagedApprovals.totalCount}
                    totalPages={pagedApprovals.totalPages}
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

      {activeTab === 'config' && isAdminHr && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          {/* Leave Types */}
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h2 className="text-base font-bold text-slate-900">Danh Mục Loại Nghỉ Phép</h2>
              <button
                type="button"
                onClick={() => setNewTypeModal(true)}
                className="px-3 py-1.5 bg-blue-600 hover:bg-blue-700 text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer"
              >
                <Plus className="w-3.5 h-3.5" /> Thêm loại
              </button>
            </div>

            <div className="divide-y divide-slate-100">
              {leaveTypes.map((lt) => (
                <div key={lt.id} className="py-3 flex items-center justify-between gap-3">
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="font-mono text-xs font-bold text-blue-700">{lt.code}</span>
                      <span className="font-semibold text-sm text-slate-900">{lt.name}</span>
                    </div>
                    <div className="text-xs text-slate-500 mt-0.5">
                      Mặc định: {lt.defaultDaysPerYear} ngày/năm • {lt.isPaid ? 'Có lương' : 'Không lương'} •{' '}
                      {lt.requiresBalance ? 'Trừ quỹ phép' : 'Không trừ quỹ'}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </div>

          {/* Upsert Employee Balance */}
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs p-6 space-y-4">
            <h2 className="text-base font-bold text-slate-900">Cấp / Điều Chỉnh Quỹ Phép Nhân Viên</h2>
            <form onSubmit={handleUpsertBalance} className="space-y-4">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Nhân viên *</label>
                <select
                  required
                  value={balEmpId}
                  onChange={(e) => setBalEmpId(e.target.value)}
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
                <label className="block text-xs font-semibold text-slate-700 mb-1">Loại phép *</label>
                <select
                  required
                  value={balTypeId}
                  onChange={(e) => setBalTypeId(e.target.value)}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
                >
                  <option value="">-- Chọn loại phép --</option>
                  {leaveTypes.map((lt) => (
                    <option key={lt.id} value={lt.id}>
                      {lt.name} ({lt.code})
                    </option>
                  ))}
                </select>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Năm *</label>
                  <input
                    type="number"
                    min={2000}
                    max={2100}
                    required
                    value={balYear}
                    onChange={(e) => setBalYear(Number(e.target.value))}
                    className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Số ngày được hưởng *</label>
                  <input
                    type="number"
                    min={0}
                    step="0.5"
                    required
                    value={balDays}
                    onChange={(e) => setBalDays(Number(e.target.value))}
                    className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                  />
                </div>
              </div>
              <button
                type="submit"
                disabled={upsertLeaveBalanceMutation.isPending}
                className="w-full py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl cursor-pointer disabled:opacity-50"
              >
                {upsertLeaveBalanceMutation.isPending ? 'Đang cập nhật...' : 'Lưu quỹ phép'}
              </button>
            </form>
          </div>

          {/* Annual Leave Rollover Card */}
          <div className="bg-white rounded-2xl border border-slate-200 shadow-xs p-6 space-y-4 lg:col-span-2">
            <div>
              <h2 className="text-base font-bold text-slate-900">Cộng Dồn Phép Năm (Annual Rollover)</h2>
              <p className="text-xs text-slate-500 mt-1">
                Khởi tạo quỹ phép năm mới cho nhân viên đang hoạt động và kết chuyển tối đa số ngày phép năm (ANNUAL) còn dư từ năm trước.
              </p>
            </div>
            <form onSubmit={handleRolloverBalances} className="grid grid-cols-1 sm:grid-cols-3 gap-4 items-end">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Năm đích *</label>
                <input
                  type="number"
                  min={2000}
                  max={2100}
                  required
                  value={rolloverTargetYear}
                  onChange={(e) => setRolloverTargetYear(Number(e.target.value))}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Cộng dồn tối đa (ngày)</label>
                <input
                  type="number"
                  min={0}
                  max={30}
                  step="0.5"
                  required
                  value={maxCarryOverDays}
                  onChange={(e) => setMaxCarryOverDays(Number(e.target.value))}
                  className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
                />
              </div>
              <button
                type="submit"
                disabled={rolloverLeaveBalancesMutation.isPending}
                className="py-2.5 px-4 bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-semibold rounded-xl cursor-pointer disabled:opacity-50"
              >
                {rolloverLeaveBalancesMutation.isPending ? 'Đang kết chuyển...' : 'Chạy cộng dồn phép năm'}
              </button>
            </form>
          </div>
        </div>
      )}

      {/* Create Leave Request Modal */}
      <Modal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        title="Đăng Ký Đơn Nghỉ Phép"
        subtitle="Hệ thống tự động loại trừ cuối tuần và ngày nghỉ lễ khi tính số ngày nghỉ"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleCreateRequest} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Loại nghỉ phép *</label>
            <select
              required
              value={leaveTypeId}
              onChange={(e) => setLeaveTypeId(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">-- Chọn loại phép --</option>
              {leaveTypes.map((lt) => (
                <option key={lt.id} value={lt.id}>
                  {lt.name} ({lt.isPaid ? 'Có lương' : 'Không lương'})
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Buổi nghỉ *</label>
            <select
              value={session}
              onChange={(e) => handleSessionChange(e.target.value as LeaveSession)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="FullDay">Cả ngày (1.0 ngày/ngày làm việc)</option>
              <option value="Morning">Buổi sáng (0.5 ngày)</option>
              <option value="Afternoon">Buổi chiều (0.5 ngày)</option>
            </select>
            {session !== 'FullDay' && (
              <p className="text-[11px] text-sky-700 mt-1">
                Đơn nghỉ nửa ngày áp dụng trong cùng một ngày (0.5 ngày công).
              </p>
            )}
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Từ ngày *</label>
              <input
                type="date"
                required
                value={startDate}
                onChange={(e) => {
                  const val = e.target.value;
                  setStartDate(val);
                  if (session !== 'FullDay') {
                    setEndDate(val);
                  }
                }}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đến ngày *</label>
              <input
                type="date"
                required
                disabled={session !== 'FullDay'}
                value={session !== 'FullDay' ? startDate : endDate}
                onChange={(e) => setEndDate(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm disabled:bg-slate-100"
              />
            </div>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do nghỉ *</label>
            <textarea
              required
              rows={3}
              maxLength={500}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="Nhập lý do xin nghỉ phép..."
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
              disabled={createLeaveRequestMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Gửi đơn
            </button>
          </div>
        </form>
      </Modal>

      {/* Approve / Reject Modal */}
      <Modal
        open={Boolean(reviewing)}
        onClose={() => setReviewing(null)}
        title={reviewing?.action === 'approve' ? 'Phê Duyệt Đơn Nghỉ Phép' : 'Từ Chối Đơn Nghỉ Phép'}
        subtitle={
          reviewing
            ? `${reviewing.request.employeeName} • ${reviewing.request.startDate} → ${reviewing.request.endDate} (${reviewing.request.totalDays} ngày)`
            : undefined
        }
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleReviewSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">
              Ghi chú phê duyệt {reviewing?.action === 'reject' ? '(khuyến nghị nhập lý do)' : ''}
            </label>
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
              disabled={approveLeaveRequestMutation.isPending || rejectLeaveRequestMutation.isPending}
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

      {/* Create LeaveType Modal */}
      <Modal
        open={newTypeModal}
        onClose={() => setNewTypeModal(false)}
        title="Thêm Loại Nghỉ Phép Mới"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleCreateLeaveType} className="space-y-4">
          <div className="grid grid-cols-3 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mã *</label>
              <input
                type="text"
                required
                value={ltCode}
                onChange={(e) => setLtCode(e.target.value)}
                placeholder="AL"
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm uppercase"
              />
            </div>
            <div className="col-span-2">
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên loại phép *</label>
              <input
                type="text"
                required
                value={ltName}
                onChange={(e) => setLtName(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Số ngày mặc định/năm</label>
            <input
              type="number"
              min={0}
              max={365}
              required
              value={ltDays}
              onChange={(e) => setLtDays(Number(e.target.value))}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex flex-col gap-2">
            <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                checked={ltPaid}
                onChange={(e) => setLtPaid(e.target.checked)}
                className="w-4 h-4 text-blue-600"
              />
              Nghỉ hưởng nguyên lương
            </label>
            <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                checked={ltRequiresBalance}
                onChange={(e) => setLtRequiresBalance(e.target.checked)}
                className="w-4 h-4 text-blue-600"
              />
              Kiểm tra và trừ vào quỹ phép năm
            </label>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả</label>
            <input
              type="text"
              value={ltDesc}
              onChange={(e) => setLtDesc(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setNewTypeModal(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={createLeaveTypeMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              Tạo loại phép
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(cancellingRequest)}
        onClose={() => setCancellingRequest(null)}
        onConfirm={handleCancelConfirm}
        title="Xác nhận hủy đơn nghỉ phép"
        description={
          cancellingRequest
            ? cancellingRequest.status === 'Approved'
              ? `Đơn #${cancellingRequest.id} (${cancellingRequest.startDate} → ${cancellingRequest.endDate}) đã được duyệt. Khi hủy, hệ thống sẽ hoàn lại ${cancellingRequest.totalDays} ngày phép vào quỹ phép.`
              : `Bạn có chắc chắn muốn hủy đơn nghỉ phép #${cancellingRequest.id} (${cancellingRequest.startDate} → ${cancellingRequest.endDate})?`
            : ''
        }
        confirmLabel="Hủy đơn"
        isLoading={cancelLeaveRequestMutation.isPending}
      />
    </div>
  );
}
