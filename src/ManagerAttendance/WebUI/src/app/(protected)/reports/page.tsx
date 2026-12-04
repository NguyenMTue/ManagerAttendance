'use client';

import { useMemo, useState } from 'react';
import {
  Building2,
  Clock,
  Download,
  FileBarChart2,
  FileSpreadsheet,
  FileText,
  Users,
} from 'lucide-react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { useAuth } from '@/hooks/useAuth';
import { useDepartments } from '@/hooks/useOrganization';
import { useMonthlyTimesheet, useReportExport, type ExportFormat } from '@/hooks/useReports';
import { getErrorMessage, isManagementRole } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';

export default function ReportsPage() {
  const { user } = useAuth();
  const toast = useToast();
  const isManagement = isManagementRole(user?.role);

  const now = new Date();
  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() + 1);
  const [departmentId, setDepartmentId] = useState<string>('');

  const parsedDeptId = departmentId ? Number(departmentId) : undefined;
  const departmentsQuery = useDepartments(false, isManagement);
  const timesheetQuery = useMonthlyTimesheet(year, month, parsedDeptId, undefined, true);
  const { exportingFormat, exportTimesheet } = useReportExport();

  const rows = useMemo(() => timesheetQuery.data?.rows ?? [], [timesheetQuery.data?.rows]);

  const totals = useMemo(() => {
    return rows.reduce(
      (acc, r) => {
        acc.workingHours += r.totalWorkingHours;
        acc.overtimeHours += r.totalOvertimeHours;
        acc.lateDays += r.lateDays;
        acc.leaveDays += r.leaveDays;
        return acc;
      },
      { workingHours: 0, overtimeHours: 0, lateDays: 0, leaveDays: 0 }
    );
  }, [rows]);

  const topChartData = useMemo(
    () =>
      rows.slice(0, 10).map((r) => ({
        name: r.employeeName,
        workingHours: r.totalWorkingHours,
        overtimeHours: r.totalOvertimeHours,
      })),
    [rows]
  );

  const handleExport = async (format: ExportFormat) => {
    try {
      const fileName = await exportTimesheet(format, year, month, parsedDeptId);
      toast.success('Xuất báo cáo thành công', `Đã tải xuống ${fileName}`);
    } catch (err) {
      toast.error('Xuất báo cáo thất bại', getErrorMessage(err));
    }
  };

  const yearOptions = [now.getFullYear() - 1, now.getFullYear(), now.getFullYear() + 1];

  return (
    <div className="space-y-6">
      <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Báo Cáo & Xuất Bảng Công Tháng</h1>
          <p className="text-sm text-slate-500 mt-1">
            Tổng hợp giờ công, đi muộn, về sớm, nghỉ phép, tăng ca và xuất trực tiếp Excel, CSV, PDF.
          </p>
        </div>

        {isManagement && (
          <div className="flex flex-wrap items-center gap-2.5">
            <button
              type="button"
              onClick={() => handleExport('excel')}
              disabled={exportingFormat !== null}
              className="px-4 py-2.5 bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer disabled:opacity-50"
            >
              <FileSpreadsheet className="w-4 h-4" />
              <span>{exportingFormat === 'excel' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}</span>
            </button>
            <button
              type="button"
              onClick={() => handleExport('csv')}
              disabled={exportingFormat !== null}
              className="px-4 py-2.5 bg-white border border-slate-300 hover:bg-slate-50 text-slate-700 text-sm font-semibold rounded-xl inline-flex items-center gap-2 cursor-pointer disabled:opacity-50"
            >
              <Download className="w-4 h-4 text-blue-600" />
              <span>{exportingFormat === 'csv' ? 'Đang xuất...' : 'Xuất CSV'}</span>
            </button>
            <button
              type="button"
              onClick={() => handleExport('pdf')}
              disabled={exportingFormat !== null}
              className="px-4 py-2.5 bg-orange-600 hover:bg-orange-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer disabled:opacity-50"
            >
              <FileText className="w-4 h-4" />
              <span>{exportingFormat === 'pdf' ? 'Đang xuất...' : 'Xuất PDF'}</span>
            </button>
          </div>
        )}
      </div>

      {/* Filters */}
      <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-wrap items-center gap-3">
        <select
          aria-label="Tháng"
          value={month}
          onChange={(e) => setMonth(Number(e.target.value))}
          className="px-3 py-2 border border-slate-300 rounded-xl text-sm font-semibold bg-white"
        >
          {Array.from({ length: 12 }, (_, idx) => idx + 1).map((m) => (
            <option key={m} value={m}>
              Tháng {m}
            </option>
          ))}
        </select>

        <select
          aria-label="Năm"
          value={year}
          onChange={(e) => setYear(Number(e.target.value))}
          className="px-3 py-2 border border-slate-300 rounded-xl text-sm font-semibold bg-white"
        >
          {yearOptions.map((y) => (
            <option key={y} value={y}>
              Năm {y}
            </option>
          ))}
        </select>

        {isManagement && (
          <div className="flex items-center gap-2">
            <Building2 className="w-4 h-4 text-slate-400" />
            <select
              aria-label="Phòng ban"
              value={departmentId}
              onChange={(e) => setDepartmentId(e.target.value)}
              className="px-3 py-2 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">Tất cả phòng ban</option>
              {(departmentsQuery.data ?? []).map((dept) => (
                <option key={dept.id} value={dept.id}>
                  {dept.name}
                </option>
              ))}
            </select>
          </div>
        )}
      </div>

      {/* Summary KPIs */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <div className="bg-white p-5 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
          <div>
            <div className="text-xs font-semibold text-slate-500 uppercase">Nhân sự trong kỳ</div>
            <div className="text-2xl font-bold text-slate-900 mt-1 tabular-nums">{rows.length}</div>
          </div>
          <Users className="w-8 h-8 text-blue-600/80" />
        </div>
        <div className="bg-white p-5 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
          <div>
            <div className="text-xs font-semibold text-slate-500 uppercase">Tổng giờ công</div>
            <div className="text-2xl font-bold text-emerald-600 mt-1 tabular-nums">
              {totals.workingHours.toFixed(1)}h
            </div>
          </div>
          <Clock className="w-8 h-8 text-emerald-600/80" />
        </div>
        <div className="bg-white p-5 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
          <div>
            <div className="text-xs font-semibold text-slate-500 uppercase">Tổng giờ OT</div>
            <div className="text-2xl font-bold text-orange-600 mt-1 tabular-nums">
              {totals.overtimeHours.toFixed(1)}h
            </div>
          </div>
          <FileBarChart2 className="w-8 h-8 text-orange-600/80" />
        </div>
        <div className="bg-white p-5 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
          <div>
            <div className="text-xs font-semibold text-slate-500 uppercase">Đi muộn / Nghỉ phép</div>
            <div className="text-2xl font-bold text-slate-900 mt-1 tabular-nums">
              {totals.lateDays} <span className="text-sm font-medium text-slate-400">/ {totals.leaveDays} ngày</span>
            </div>
          </div>
          <FileText className="w-8 h-8 text-indigo-600/80" />
        </div>
      </div>

      {/* Chart */}
      {topChartData.length > 0 && (
        <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs">
          <h2 className="text-base font-bold text-slate-900 mb-4">
            Thống Kê Giờ Công & Tăng Ca (T{month}/{year})
          </h2>
          <div className="h-72 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={topChartData}>
                <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#E2E8F0" />
                <XAxis dataKey="name" tick={{ fontSize: 11 }} />
                <YAxis tick={{ fontSize: 12 }} />
                <Tooltip />
                <Legend />
                <Bar dataKey="workingHours" name="Tổng giờ công" fill="#2563EB" radius={[6, 6, 0, 0]} />
                <Bar dataKey="overtimeHours" name="Tổng giờ OT" fill="#EA580C" radius={[6, 6, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>
      )}

      {/* Timesheet Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {timesheetQuery.isLoading ? (
          <LoadingState label="Đang tổng hợp bảng công tháng..." />
        ) : rows.length === 0 ? (
          <EmptyState title="Chưa có dữ liệu bảng công" description="Không có nhân viên hoặc bản ghi trong kỳ." />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-4 py-3.5">Mã NV</th>
                  <th className="px-4 py-3.5">Nhân viên</th>
                  <th className="px-4 py-3.5">Phòng ban</th>
                  <th className="px-4 py-3.5 text-right">Có mặt</th>
                  <th className="px-4 py-3.5 text-right">Muộn</th>
                  <th className="px-4 py-3.5 text-right">Sớm</th>
                  <th className="px-4 py-3.5 text-right">Vắng</th>
                  <th className="px-4 py-3.5 text-right">Phép</th>
                  <th className="px-4 py-3.5 text-right">Tổng muộn (p)</th>
                  <th className="px-4 py-3.5 text-right">Giờ công</th>
                  <th className="px-4 py-3.5 text-right">Giờ OT</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {rows.map((r) => (
                  <tr key={r.employeeId} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-4 py-3 font-mono text-xs text-slate-500">
                      {r.employeeCode || `EMP-${r.employeeId}`}
                    </td>
                    <td className="px-4 py-3">
                      <div className="font-semibold text-slate-900">{r.employeeName}</div>
                      <div className="text-xs text-slate-500">{r.email}</div>
                    </td>
                    <td className="px-4 py-3">{r.departmentName || '—'}</td>
                    <td className="px-4 py-3 text-right font-semibold text-emerald-700 tabular-nums">
                      {r.presentDays}
                    </td>
                    <td className="px-4 py-3 text-right font-semibold text-amber-700 tabular-nums">
                      {r.lateDays}
                    </td>
                    <td className="px-4 py-3 text-right text-orange-700 tabular-nums">{r.leftEarlyDays}</td>
                    <td className="px-4 py-3 text-right text-rose-700 tabular-nums">{r.absentDays}</td>
                    <td className="px-4 py-3 text-right text-sky-700 tabular-nums">{r.leaveDays}</td>
                    <td className="px-4 py-3 text-right tabular-nums">{r.totalLateMinutes}</td>
                    <td className="px-4 py-3 text-right font-bold text-slate-900 tabular-nums">
                      {r.totalWorkingHours}h
                    </td>
                    <td className="px-4 py-3 text-right font-bold text-indigo-700 tabular-nums">
                      {r.totalOvertimeHours}h
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
