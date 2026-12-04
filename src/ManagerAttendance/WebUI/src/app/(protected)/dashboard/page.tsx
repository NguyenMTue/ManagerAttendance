'use client';

import { useMemo, useState } from 'react';
import Link from 'next/link';
import {
  ArrowRight,
  Building2,
  CalendarCheck,
  CalendarOff,
  CheckCircle2,
  Clock,
  FileBarChart2,
  Timer,
  TrendingUp,
  UserCheck,
  UserX,
  Users,
} from 'lucide-react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { useAuth } from '@/hooks/useAuth';
import { useDashboardKpi, useMonthlyTimesheet } from '@/hooks/useReports';
import { useMyAttendanceHistory } from '@/hooks/useAttendance';
import { useDepartments } from '@/hooks/useOrganization';
import { isManagementRole } from '@/lib/auth-storage';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { LoadingState } from '@/components/ui/LoadingState';

const CHART_COLORS = ['#10B981', '#F59E0B', '#EA580C', '#EF4444', '#0EA5E9', '#64748B'];

function formatVnTime(iso?: string | null): string {
  if (!iso) return '—';
  return new Date(iso).toLocaleTimeString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export default function DashboardPage() {
  const { user } = useAuth();
  const isManagement = isManagementRole(user?.role);

  const now = new Date();
  const currentYear = now.getFullYear();
  const currentMonth = now.getMonth() + 1;

  const [selectedDepartmentId, setSelectedDepartmentId] = useState<number | undefined>(undefined);

  const kpiQuery = useDashboardKpi(undefined, isManagement ? selectedDepartmentId : undefined, Boolean(user));
  const departmentsQuery = useDepartments(false, isManagement);
  const monthlyQuery = useMonthlyTimesheet(
    currentYear,
    currentMonth,
    selectedDepartmentId,
    undefined,
    isManagement
  );
  const myHistoryQuery = useMyAttendanceHistory(Boolean(user) && !isManagement);

  const kpi = kpiQuery.data;

  const managementStatusChartData = useMemo(() => {
    if (!kpi) return [];
    return [
      { name: 'Đúng giờ', value: Math.max(0, kpi.presentToday - kpi.lateToday - kpi.leftEarlyToday) },
      { name: 'Đi muộn', value: kpi.lateToday },
      { name: 'Về sớm', value: kpi.leftEarlyToday },
      { name: 'Vắng mặt', value: kpi.absentToday },
      { name: 'Nghỉ phép', value: kpi.onLeaveToday },
      { name: 'Chưa chấm công', value: kpi.notCheckedInToday },
    ];
  }, [kpi]);

  const departmentHoursChartData = useMemo(() => {
    const rows = monthlyQuery.data?.rows ?? [];
    const grouped = new Map<string, { workingHours: number; overtimeHours: number }>();
    for (const row of rows) {
      const dept = row.departmentName || 'Chưa phân phòng';
      const current = grouped.get(dept) ?? { workingHours: 0, overtimeHours: 0 };
      current.workingHours += row.totalWorkingHours;
      current.overtimeHours += row.totalOvertimeHours;
      grouped.set(dept, current);
    }
    return Array.from(grouped.entries()).map(([name, val]) => ({
      name,
      workingHours: Number(val.workingHours.toFixed(1)),
      overtimeHours: Number(val.overtimeHours.toFixed(1)),
    }));
  }, [monthlyQuery.data]);

  const employeeRecentChartData = useMemo(() => {
    const records = (myHistoryQuery.data ?? []).slice(0, 10).reverse();
    return records.map((r) => ({
      date: new Date(r.arrivalTime).toLocaleDateString('vi-VN', {
        timeZone: 'Asia/Ho_Chi_Minh',
        day: '2-digit',
        month: '2-digit',
      }),
      workingHours: r.workingHours,
      overtimeHours: r.overtimeHours,
    }));
  }, [myHistoryQuery.data]);

  if (kpiQuery.isLoading) {
    return <LoadingState label="Đang tổng hợp số liệu Dashboard..." />;
  }

  return (
    <div className="space-y-8">
      {/* Header */}
      <div className="flex flex-col md:flex-row md:items-center md:justify-between gap-4">
        <div>
          <div className="flex items-center gap-2">
            <h1 className="text-2xl font-bold text-slate-900">
              {isManagement ? 'Dashboard Quản Trị Nhân Sự' : 'Không Gian Làm Việc Cá Nhân'}
            </h1>
            {kpi?.scope && (
              <span className="px-2.5 py-0.5 rounded-full text-xs font-semibold bg-blue-50 text-blue-700 border border-blue-200">
                {kpi.scope}
              </span>
            )}
          </div>
          <p className="text-sm text-slate-500 mt-1">
            Số liệu thời gian thực ngày {kpi?.date || 'hôm nay'} (Múi giờ Việt Nam UTC+7).
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          {isManagement && (
            <div className="flex items-center gap-2 bg-white border border-slate-200 rounded-xl px-3 py-2 shadow-xs">
              <Building2 className="w-4 h-4 text-slate-500" aria-hidden="true" />
              <select
                aria-label="Lọc theo phòng ban"
                value={selectedDepartmentId ?? ''}
                onChange={(e) =>
                  setSelectedDepartmentId(e.target.value ? Number(e.target.value) : undefined)
                }
                className="text-sm font-medium text-slate-700 bg-transparent focus:outline-hidden cursor-pointer"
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

          <Link
            href="/my-attendance"
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs flex items-center gap-2 transition-colors"
          >
            <Clock className="w-4 h-4" />
            <span>Chấm công ngay</span>
          </Link>
        </div>
      </div>

      {/* Personal Status Banner */}
      {user?.employeeId && kpi && (
        <div className="bg-white rounded-2xl border border-slate-200 p-5 shadow-xs flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
          <div className="flex items-center gap-4">
            <div className="w-12 h-12 rounded-xl bg-blue-50 text-blue-600 flex items-center justify-center shrink-0">
              <CheckCircle2 className="w-6 h-6" />
            </div>
            <div>
              <div className="flex items-center gap-2 flex-wrap">
                <span className="text-sm font-bold text-slate-900">Trạng thái hôm nay của bạn:</span>
                <StatusBadge status={kpi.myTodayStatus || 'NotCheckedIn'} />
              </div>
              <div className="text-xs text-slate-600 mt-1 flex flex-wrap gap-x-4 gap-y-1 tabular-nums">
                <span>Check-In: <strong>{formatVnTime(kpi.myCheckInTime)}</strong></span>
                <span>Check-Out: <strong>{formatVnTime(kpi.myCheckOutTime)}</strong></span>
                <span>Phép còn lại: <strong>{kpi.myRemainingLeaveDays} ngày</strong></span>
              </div>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <Link
              href="/leave"
              className="px-3.5 py-2 rounded-xl border border-slate-200 hover:bg-slate-50 text-xs font-semibold text-slate-700 flex items-center gap-1.5"
            >
              <CalendarOff className="w-3.5 h-3.5 text-sky-600" />
              Đơn nghỉ phép
            </Link>
            <Link
              href="/overtime"
              className="px-3.5 py-2 rounded-xl border border-slate-200 hover:bg-slate-50 text-xs font-semibold text-slate-700 flex items-center gap-1.5"
            >
              <Timer className="w-3.5 h-3.5 text-indigo-600" />
              Đăng ký OT
            </Link>
          </div>
        </div>
      )}

      {/* Role-specific KPI Cards */}
      {isManagement ? (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-5">
          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Nhân sự hoạt động
              </div>
              <div className="text-3xl font-bold text-slate-900 mt-2 tabular-nums">
                {kpi?.totalActiveEmployees ?? 0}
              </div>
              <div className="text-xs text-emerald-600 mt-1.5 flex items-center gap-1 font-semibold tabular-nums">
                <TrendingUp className="w-3.5 h-3.5" />
                Tỷ lệ chuyên cần: {kpi?.attendanceRatePercent ?? 0}%
              </div>
            </div>
            <div className="w-12 h-12 bg-blue-50 text-blue-600 rounded-xl flex items-center justify-center">
              <Users className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Có mặt hôm nay
              </div>
              <div className="text-3xl font-bold text-emerald-600 mt-2 tabular-nums">
                {kpi?.presentToday ?? 0}
              </div>
              <div className="text-xs text-slate-500 mt-1.5 font-medium tabular-nums">
                TB giờ làm: {kpi?.averageWorkingHoursToday ?? 0}h
              </div>
            </div>
            <div className="w-12 h-12 bg-emerald-50 text-emerald-600 rounded-xl flex items-center justify-center">
              <UserCheck className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Đi muộn / Về sớm
              </div>
              <div className="text-3xl font-bold text-amber-600 mt-2 tabular-nums">
                {kpi?.lateToday ?? 0}
                <span className="text-base font-medium text-slate-400"> / {kpi?.leftEarlyToday ?? 0}</span>
              </div>
              <div className="text-xs text-amber-700 mt-1.5 font-medium tabular-nums">
                Nghỉ phép: {kpi?.onLeaveToday ?? 0} • Vắng: {kpi?.absentToday ?? 0}
              </div>
            </div>
            <div className="w-12 h-12 bg-amber-50 text-amber-600 rounded-xl flex items-center justify-center">
              <Clock className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Đơn chờ duyệt
              </div>
              <div className="text-3xl font-bold text-orange-600 mt-2 tabular-nums">
                {(kpi?.pendingLeaveRequests ?? 0) + (kpi?.pendingOvertimeRequests ?? 0)}
              </div>
              <div className="text-xs text-slate-500 mt-1.5 font-medium tabular-nums">
                Phép: {kpi?.pendingLeaveRequests ?? 0} • OT: {kpi?.pendingOvertimeRequests ?? 0}
              </div>
            </div>
            <div className="w-12 h-12 bg-orange-50 text-orange-600 rounded-xl flex items-center justify-center">
              <UserX className="w-6 h-6" />
            </div>
          </div>
        </div>
      ) : (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-5">
          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Ngày công tháng này
              </div>
              <div className="text-3xl font-bold text-emerald-600 mt-2 tabular-nums">
                {kpi?.myPresentDaysThisMonth ?? 0}
              </div>
              <div className="text-xs text-slate-500 mt-1.5">Tháng {currentMonth}/{currentYear}</div>
            </div>
            <div className="w-12 h-12 bg-emerald-50 text-emerald-600 rounded-xl flex items-center justify-center">
              <CalendarCheck className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Số buổi đi muộn
              </div>
              <div className="text-3xl font-bold text-amber-600 mt-2 tabular-nums">
                {kpi?.myLateDaysThisMonth ?? 0}
              </div>
              <div className="text-xs text-slate-500 mt-1.5">Trong tháng hiện tại</div>
            </div>
            <div className="w-12 h-12 bg-amber-50 text-amber-600 rounded-xl flex items-center justify-center">
              <Clock className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Tổng giờ làm việc
              </div>
              <div className="text-3xl font-bold text-blue-600 mt-2 tabular-nums">
                {kpi?.myTotalWorkingHoursThisMonth ?? 0}h
              </div>
              <div className="text-xs text-slate-500 mt-1.5">Đã trừ giờ nghỉ trưa</div>
            </div>
            <div className="w-12 h-12 bg-blue-50 text-blue-600 rounded-xl flex items-center justify-center">
              <TrendingUp className="w-6 h-6" />
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs flex items-center justify-between">
            <div>
              <div className="text-xs font-semibold text-slate-500 uppercase tracking-wider">
                Quỹ phép còn lại
              </div>
              <div className="text-3xl font-bold text-slate-900 mt-2 tabular-nums">
                {kpi?.myRemainingLeaveDays ?? 0}
              </div>
              <div className="text-xs text-slate-500 mt-1.5 tabular-nums">
                Đơn chờ duyệt: {(kpi?.pendingLeaveRequests ?? 0) + (kpi?.pendingOvertimeRequests ?? 0)}
              </div>
            </div>
            <div className="w-12 h-12 bg-sky-50 text-sky-600 rounded-xl flex items-center justify-center">
              <CalendarOff className="w-6 h-6" />
            </div>
          </div>
        </div>
      )}

      {/* Charts Section */}
      {isManagement ? (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-base font-bold text-slate-900">Phân Bố Trạng Thái Hôm Nay</h2>
              <Link
                href="/attendance-management"
                className="text-xs font-semibold text-blue-600 hover:text-blue-700 flex items-center gap-1"
              >
                Chi tiết <ArrowRight className="w-3.5 h-3.5" />
              </Link>
            </div>
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <PieChart>
                  <Pie
                    data={managementStatusChartData.filter((d) => d.value > 0)}
                    cx="50%"
                    cy="50%"
                    innerRadius={58}
                    outerRadius={92}
                    paddingAngle={4}
                    dataKey="value"
                  >
                    {managementStatusChartData
                      .filter((d) => d.value > 0)
                      .map((entry, idx) => (
                        <Cell key={entry.name} fill={CHART_COLORS[idx % CHART_COLORS.length]} />
                      ))}
                  </Pie>
                  <Tooltip />
                  <Legend />
                </PieChart>
              </ResponsiveContainer>
            </div>
          </div>

          <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs">
            <div className="flex items-center justify-between mb-4">
              <h2 className="text-base font-bold text-slate-900">
                Tổng Giờ Công & OT Theo Phòng Ban (T{currentMonth}/{currentYear})
              </h2>
              <Link
                href="/reports"
                className="text-xs font-semibold text-blue-600 hover:text-blue-700 flex items-center gap-1"
              >
                <FileBarChart2 className="w-3.5 h-3.5" /> Xuất báo cáo
              </Link>
            </div>
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={departmentHoursChartData}>
                  <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#E2E8F0" />
                  <XAxis dataKey="name" tick={{ fontSize: 12 }} />
                  <YAxis tick={{ fontSize: 12 }} />
                  <Tooltip />
                  <Legend />
                  <Bar dataKey="workingHours" name="Giờ công" fill="#2563EB" radius={[6, 6, 0, 0]} />
                  <Bar dataKey="overtimeHours" name="Giờ OT" fill="#EA580C" radius={[6, 6, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </div>
        </div>
      ) : (
        <div className="bg-white p-6 rounded-2xl border border-slate-200 shadow-xs">
          <div className="flex items-center justify-between mb-4">
            <div>
              <h2 className="text-base font-bold text-slate-900">Biểu Đồ Giờ Làm Việc Gần Đây</h2>
              <p className="text-xs text-slate-500 mt-0.5">10 phiên chấm công gần nhất của bạn</p>
            </div>
            <Link
              href="/my-attendance"
              className="text-xs font-semibold text-blue-600 hover:text-blue-700 flex items-center gap-1"
            >
              Xem lịch sử <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>
          <div className="h-72 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={employeeRecentChartData}>
                <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#E2E8F0" />
                <XAxis dataKey="date" tick={{ fontSize: 12 }} />
                <YAxis tick={{ fontSize: 12 }} />
                <Tooltip />
                <Legend />
                <Bar dataKey="workingHours" name="Giờ làm việc" fill="#2563EB" radius={[6, 6, 0, 0]} />
                <Bar dataKey="overtimeHours" name="Giờ OT" fill="#EA580C" radius={[6, 6, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>
      )}
    </div>
  );
}
