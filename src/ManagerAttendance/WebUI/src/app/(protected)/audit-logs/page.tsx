'use client';

import { useEffect, useState } from 'react';
import { Eye, Search, ShieldAlert } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useAuditLogs } from '@/hooks/useAuditLogs';
import { isExecutiveRole } from '@/lib/auth-storage';
import { Modal } from '@/components/ui/Modal';
import { Pagination } from '@/components/ui/Pagination';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { AuditLogDto } from '@/types';

const ENTITY_OPTIONS = [
  'Employee',
  'AttendanceRecord',
  'Department',
  'Position',
  'WorkShift',
  'EmployeeSchedule',
  'LeaveType',
  'LeaveBalance',
  'LeaveRequest',
  'OvertimeRequest',
  'Holiday',
];

const ACTION_OPTIONS = ['Create', 'Update', 'Approve', 'Reject', 'Cancel', 'Delete'];

function formatJsonBlock(raw?: string | null): string {
  if (!raw) return '— (Không có dữ liệu)';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export default function AuditLogsPage() {
  const { user } = useAuth();
  const isExecutive = isExecutiveRole(user?.role);

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [entityName, setEntityName] = useState('');
  const [action, setAction] = useState('');
  const [userEmail, setUserEmail] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [selectedLog, setSelectedLog] = useState<AuditLogDto | null>(null);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(searchInput.trim());
      setPage(1);
    }, 350);
    return () => clearTimeout(timer);
  }, [searchInput]);

  const logsQuery = useAuditLogs(
    {
      page,
      pageSize,
      search: debouncedSearch || undefined,
      entityName: entityName || undefined,
      action: action || undefined,
      userEmail: userEmail.trim() || undefined,
      fromDate: fromDate || undefined,
      toDate: toDate || undefined,
    },
    isExecutive
  );

  if (!isExecutive) {
    return (
      <div className="bg-white rounded-2xl border border-rose-200 p-8 text-center max-w-lg mx-auto mt-8">
        <ShieldAlert className="w-10 h-10 text-rose-600 mx-auto mb-3" />
        <h1 className="text-lg font-bold text-slate-900">Không có quyền truy cập</h1>
        <p className="text-sm text-slate-600 mt-1">
          Nhật ký kiểm toán hệ thống (Audit Logs) chỉ dành cho vai trò Admin và Director.
        </p>
      </div>
    );
  }

  const pagedData = logsQuery.data;
  const logs = pagedData?.items ?? [];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Nhật Ký Hệ Thống (Audit Logs)</h1>
        <p className="text-sm text-slate-500 mt-1">
          Truy vết toàn bộ thay đổi dữ liệu nhạy cảm (`OldValues` / `NewValues` dạng PostgreSQL JSONB).
        </p>
      </div>

      {/* Filters */}
      <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs space-y-3">
        <div className="grid grid-cols-1 md:grid-cols-12 gap-3">
          <div className="relative md:col-span-4">
            <Search className="w-4.5 h-4.5 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" />
            <input
              type="text"
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Tìm EntityId, Email, IP hoặc Action..."
              className="w-full pl-9 pr-3 py-2 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <select
            aria-label="Lọc Entity"
            value={entityName}
            onChange={(e) => {
              setEntityName(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Tất cả đối tượng</option>
            {ENTITY_OPTIONS.map((ent) => (
              <option key={ent} value={ent}>
                {ent}
              </option>
            ))}
          </select>

          <select
            aria-label="Lọc Action"
            value={action}
            onChange={(e) => {
              setAction(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
          >
            <option value="">Mọi hành động</option>
            {ACTION_OPTIONS.map((act) => (
              <option key={act} value={act}>
                {act}
              </option>
            ))}
          </select>

          <input
            type="date"
            aria-label="Từ ngày"
            value={fromDate}
            onChange={(e) => {
              setFromDate(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm"
          />

          <input
            type="date"
            aria-label="Đến ngày"
            value={toDate}
            onChange={(e) => {
              setToDate(e.target.value);
              setPage(1);
            }}
            className="md:col-span-2 px-3 py-2 border border-slate-300 rounded-xl text-sm"
          />
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3">
          <input
            type="text"
            value={userEmail}
            onChange={(e) => {
              setUserEmail(e.target.value);
              setPage(1);
            }}
            placeholder="Lọc chính xác theo Email người thực hiện..."
            className="w-full sm:max-w-xs px-3 py-1.5 border border-slate-300 rounded-lg text-xs"
          />

          {(debouncedSearch || entityName || action || userEmail || fromDate || toDate) && (
            <button
              type="button"
              onClick={() => {
                setSearchInput('');
                setDebouncedSearch('');
                setEntityName('');
                setAction('');
                setUserEmail('');
                setFromDate('');
                setToDate('');
                setPage(1);
              }}
              className="text-xs font-semibold text-blue-600 hover:underline cursor-pointer"
            >
              Đặt lại bộ lọc
            </button>
          )}
        </div>
      </div>

      {/* Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {logsQuery.isLoading ? (
          <LoadingState label="Đang tải nhật ký Audit Log..." />
        ) : logs.length === 0 ? (
          <EmptyState title="Chưa có bản ghi Audit Log" description="Không có nhật ký khớp với điều kiện lọc." />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm text-slate-600">
                <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                  <tr>
                    <th className="px-5 py-3.5">Thời gian (UTC+7)</th>
                    <th className="px-5 py-3.5">Người thực hiện</th>
                    <th className="px-5 py-3.5">Hành động</th>
                    <th className="px-5 py-3.5">Đối tượng</th>
                    <th className="px-5 py-3.5">Entity ID</th>
                    <th className="px-5 py-3.5">IP Address</th>
                    <th className="px-5 py-3.5 text-right">Chi tiết JSON</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-200">
                  {logs.map((log) => (
                    <tr key={log.id} className="hover:bg-slate-50/80 transition-colors">
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-800 tabular-nums whitespace-nowrap">
                        {new Date(log.timestamp).toLocaleString('vi-VN', {
                          timeZone: 'Asia/Ho_Chi_Minh',
                        })}
                      </td>
                      <td className="px-5 py-3.5 text-xs font-semibold text-slate-900">
                        {log.userEmail || 'system@attendance.local'}
                      </td>
                      <td className="px-5 py-3.5">
                        <StatusBadge status={log.action} />
                      </td>
                      <td className="px-5 py-3.5 font-semibold text-slate-800">{log.entityName}</td>
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-500">#{log.entityId}</td>
                      <td className="px-5 py-3.5 font-mono text-xs text-slate-500">
                        {log.ipAddress || '—'}
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        <button
                          type="button"
                          onClick={() => setSelectedLog(log)}
                          className="px-2.5 py-1 text-xs font-semibold text-blue-600 hover:bg-blue-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                        >
                          <Eye className="w-3.5 h-3.5" /> Xem Diff
                        </button>
                      </td>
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

      {/* JSON Diff Modal */}
      <Modal
        open={Boolean(selectedLog)}
        onClose={() => setSelectedLog(null)}
        title={
          selectedLog
            ? `Audit Diff: ${selectedLog.entityName} #${selectedLog.entityId} (${selectedLog.action})`
            : 'Audit Diff'
        }
        subtitle={
          selectedLog
            ? `${selectedLog.userEmail || 'system'} • ${new Date(selectedLog.timestamp).toLocaleString('vi-VN', {
                timeZone: 'Asia/Ho_Chi_Minh',
              })} • IP: ${selectedLog.ipAddress || 'N/A'}`
            : undefined
        }
        maxWidthClass="max-w-3xl"
      >
        {selectedLog && (
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div className="space-y-1.5">
              <div className="text-xs font-bold uppercase text-rose-700">OldValues (Trước thay đổi)</div>
              <pre className="p-3.5 rounded-xl bg-slate-900 text-slate-100 text-xs font-mono overflow-x-auto max-h-96">
                {formatJsonBlock(selectedLog.oldValues)}
              </pre>
            </div>
            <div className="space-y-1.5">
              <div className="text-xs font-bold uppercase text-emerald-700">NewValues (Sau thay đổi)</div>
              <pre className="p-3.5 rounded-xl bg-slate-900 text-slate-100 text-xs font-mono overflow-x-auto max-h-96">
                {formatJsonBlock(selectedLog.newValues)}
              </pre>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
