'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import axios from 'axios';
import {
  Activity,
  Briefcase,
  Building2,
  CalendarCheck,
  CalendarClock,
  CalendarDays,
  CalendarOff,
  ChevronLeft,
  ChevronRight,
  Clock,
  ExternalLink,
  FileBarChart2,
  FileSpreadsheet,
  LayoutDashboard,
  ShieldAlert,
  Timer,
  UserCircle2,
  Users,
  X,
  type LucideIcon,
} from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useToast } from '@/providers/ToastProvider';
import {
  getErrorMessage,
  getHubBaseUrl,
  isAdminRole,
  isCanManageEmployeesRole,
  isExecutiveRole,
  isManagementRole,
} from '@/lib/auth-storage';

interface NavItem {
  name: string;
  href: string;
  icon: LucideIcon;
  exactOnly?: boolean;
  show: boolean;
}

interface NavGroup {
  title: string;
  items: NavItem[];
}

interface SidebarProps {
  mobileOpen: boolean;
  onCloseMobile: () => void;
  collapsed: boolean;
  onToggleCollapse: () => void;
}

export default function Sidebar({
  mobileOpen,
  onCloseMobile,
  collapsed,
  onToggleCollapse,
}: SidebarProps) {
  const pathname = usePathname();
  const { user } = useAuth();
  const toast = useToast();
  const role = user?.role;

  const isManagement = isManagementRole(role);
  const canManageEmployees = isCanManageEmployeesRole(role);
  const isExecutive = isExecutiveRole(role);
  const isAdmin = isAdminRole(role);

  const handleOpenHangfire = async () => {
    try {
      await axios.post('/api/session/hangfire', {}, { withCredentials: true });
      const hangfireUrl = `${getHubBaseUrl()}/hangfire`;
      window.open(hangfireUrl, '_blank', 'noopener,noreferrer');
    } catch (err) {
      toast.error('Không thể mở Hangfire Dashboard', getErrorMessage(err));
    }
  };

  const navGroups: NavGroup[] = [
    {
      title: 'Không gian cá nhân',
      items: [
        { name: 'Dashboard Tổng quan', href: '/dashboard', icon: LayoutDashboard, show: true },
        { name: 'Chấm công của Tôi', href: '/my-attendance', icon: Clock, show: true },
        { name: 'Nghỉ phép', href: '/leave', icon: CalendarOff, show: true },
        { name: 'Tăng ca (OT)', href: '/overtime', icon: Timer, show: true },
      ],
    },
    {
      title: 'Quản trị & Vận hành',
      items: [
        { name: 'Quản lý Chấm công', href: '/attendance-management', icon: CalendarCheck, show: isManagement },
        { name: 'Quản lý Nhân sự', href: '/employees', icon: Users, exactOnly: true, show: isManagement },
        { name: 'Nhập từ Excel', href: '/employees/import-excel', icon: FileSpreadsheet, show: canManageEmployees },
        { name: 'Báo cáo & Xuất file', href: '/reports', icon: FileBarChart2, show: isManagement },
      ],
    },
    {
      title: 'Tổ chức & Ca làm',
      items: [
        { name: 'Phòng ban', href: '/departments', icon: Building2, show: true },
        { name: 'Chức vụ', href: '/positions', icon: Briefcase, show: true },
        { name: 'Ca làm & Lịch trực', href: '/shifts', icon: CalendarClock, show: true },
        { name: 'Ngày nghỉ lễ', href: '/holidays', icon: CalendarDays, show: true },
      ],
    },
    {
      title: 'Hệ thống & Tài khoản',
      items: [
        { name: 'Nhật ký Audit Log', href: '/audit-logs', icon: ShieldAlert, show: isExecutive },
        { name: 'Hồ sơ & Mật khẩu', href: '/profile', icon: UserCircle2, show: true },
      ],
    },
  ];

  const renderLinks = (isMobileDrawer: boolean) => (
    <div className="flex flex-col gap-5 py-2">
      {navGroups.map((group) => {
        const visibleItems = group.items.filter((i) => i.show);
        if (visibleItems.length === 0) return null;

        return (
          <div key={group.title} className="space-y-1">
            {(!collapsed || isMobileDrawer) && (
              <div className="px-3 pb-1 text-[11px] font-semibold text-slate-400 uppercase tracking-wider">
                {group.title}
              </div>
            )}
            <nav className="flex flex-col gap-1" aria-label={group.title}>
              {visibleItems.map((item) => {
                const Icon = item.icon;
                const isActive = item.exactOnly
                  ? pathname === item.href
                  : pathname === item.href || pathname.startsWith(`${item.href}/`);

                return (
                  <Link
                    key={item.href}
                    href={item.href}
                    onClick={isMobileDrawer ? onCloseMobile : undefined}
                    title={collapsed && !isMobileDrawer ? item.name : undefined}
                    className={`flex items-center gap-3 px-3 py-2.5 rounded-xl font-medium text-sm transition-all duration-150 ${
                      collapsed && !isMobileDrawer ? 'justify-center px-2' : ''
                    } ${
                      isActive
                        ? 'bg-blue-600 text-white shadow-sm shadow-blue-950/30'
                        : 'text-slate-300 hover:bg-slate-800/90 hover:text-white'
                    }`}
                  >
                    <Icon className="w-5 h-5 shrink-0" aria-hidden="true" />
                    {(!collapsed || isMobileDrawer) && <span className="truncate">{item.name}</span>}
                  </Link>
                );
              })}

              {group.title === 'Hệ thống & Tài khoản' && isAdmin && (
                <button
                  type="button"
                  onClick={() => {
                    if (isMobileDrawer) onCloseMobile();
                    void handleOpenHangfire();
                  }}
                  title={collapsed && !isMobileDrawer ? 'Hangfire Jobs' : undefined}
                  className={`flex items-center gap-3 px-3 py-2.5 rounded-xl font-medium text-sm transition-all duration-150 text-slate-300 hover:bg-slate-800/90 hover:text-white cursor-pointer w-full text-left ${
                    collapsed && !isMobileDrawer ? 'justify-center px-2' : ''
                  }`}
                >
                  <Activity className="w-5 h-5 shrink-0" aria-hidden="true" />
                  {(!collapsed || isMobileDrawer) && (
                    <span className="flex-1 flex items-center justify-between gap-2 truncate">
                      <span>Hangfire Jobs</span>
                      <ExternalLink className="w-3.5 h-3.5 text-slate-400 shrink-0" aria-hidden="true" />
                    </span>
                  )}
                </button>
              )}
            </nav>
          </div>
        );
      })}
    </div>
  );

  return (
    <>
      {/* Desktop Sidebar */}
      <aside
        className={`hidden lg:flex flex-col bg-slate-900 text-slate-300 border-r border-slate-800 transition-all duration-200 shrink-0 ${
          collapsed ? 'w-20 px-2.5 py-4' : 'w-64 p-4'
        }`}
      >
        <div className={`flex items-center mb-3 ${collapsed ? 'justify-center' : 'justify-between px-2'}`}>
          {!collapsed && (
            <span className="text-xs font-bold uppercase tracking-widest text-slate-400">HRMS Menu</span>
          )}
          <button
            type="button"
            onClick={onToggleCollapse}
            aria-label={collapsed ? 'Mở rộng thanh điều hướng' : 'Thu gọn thanh điều hướng'}
            className="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 transition-colors cursor-pointer"
          >
            {collapsed ? <ChevronRight className="w-4 h-4" /> : <ChevronLeft className="w-4 h-4" />}
          </button>
        </div>

        <div className="flex-1 overflow-y-auto pr-0.5">{renderLinks(false)}</div>
      </aside>

      {/* Mobile Drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div
            className="fixed inset-0 bg-slate-900/60 backdrop-blur-xs"
            onClick={onCloseMobile}
            aria-hidden="true"
          />
          <aside className="relative w-72 max-w-[85vw] bg-slate-900 text-slate-300 h-full p-4 flex flex-col shadow-2xl z-10 overflow-y-auto">
            <div className="flex items-center justify-between pb-4 mb-2 border-b border-slate-800">
              <div className="flex items-center gap-2 text-white font-bold">
                <Clock className="w-5 h-5 text-blue-400" />
                <span>ManagerAttendance</span>
              </div>
              <button
                type="button"
                onClick={onCloseMobile}
                aria-label="Đóng menu"
                className="p-1.5 rounded-lg text-slate-400 hover:text-white hover:bg-slate-800 cursor-pointer"
              >
                <X className="w-5 h-5" />
              </button>
            </div>
            {renderLinks(true)}
          </aside>
        </div>
      )}
    </>
  );
}
