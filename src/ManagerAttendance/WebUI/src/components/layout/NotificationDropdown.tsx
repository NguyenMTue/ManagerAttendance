'use client';

import { useEffect, useRef, useState } from 'react';
import { useRouter } from 'next/navigation';
import { Bell, CheckCheck, CircleDot, Clock, FileCheck2, Info, Timer } from 'lucide-react';
import { useNotifications } from '@/hooks/useNotifications';
import { useAuth } from '@/hooks/useAuth';
import { isManagementRole } from '@/lib/auth-storage';
import type { SignalRConnectionStatus } from '@/hooks/useSignalR';
import type { NotificationDto } from '@/types';

interface NotificationDropdownProps {
  signalRStatus: SignalRConnectionStatus;
}

function getNotificationRoute(item: NotificationDto, role?: string): string | null {
  switch (item.relatedEntity) {
    case 'LeaveRequest':
      return '/leave';
    case 'OvertimeRequest':
      return '/overtime';
    case 'AttendanceRecord':
      if (item.type === 'EmployeeCheckedIn' && isManagementRole(role)) {
        return '/attendance-management';
      }
      return '/my-attendance';
    default:
      return null;
  }
}

function NotificationTypeIcon({ type }: { type: string }) {
  if (type.includes('Leave')) {
    return <FileCheck2 className="w-4 h-4 text-blue-600" aria-hidden="true" />;
  }
  if (type.includes('Overtime')) {
    return <Timer className="w-4 h-4 text-indigo-600" aria-hidden="true" />;
  }
  if (type.includes('Check')) {
    return <Clock className="w-4 h-4 text-emerald-600" aria-hidden="true" />;
  }
  return <Info className="w-4 h-4 text-slate-600" aria-hidden="true" />;
}

export function NotificationDropdown({ signalRStatus }: NotificationDropdownProps) {
  const [open, setOpen] = useState(false);
  const [unreadOnly, setUnreadOnly] = useState(false);
  const containerRef = useRef<HTMLDivElement | null>(null);
  const router = useRouter();
  const { user } = useAuth();

  const {
    notificationsQuery,
    unreadCountQuery,
    markAsReadMutation,
    markAllAsReadMutation,
  } = useNotifications({ page: 1, pageSize: 15, unreadOnly }, true);

  useEffect(() => {
    if (!open) return;
    const handleOutside = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const handleKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    document.addEventListener('mousedown', handleOutside);
    window.addEventListener('keydown', handleKey);
    return () => {
      document.removeEventListener('mousedown', handleOutside);
      window.removeEventListener('keydown', handleKey);
    };
  }, [open]);

  const unreadCount = unreadCountQuery.data ?? 0;
  const items = notificationsQuery.data?.items ?? [];

  const signalDotColor =
    signalRStatus === 'connected'
      ? 'bg-emerald-500'
      : signalRStatus === 'connecting' || signalRStatus === 'reconnecting'
      ? 'bg-amber-400 animate-pulse'
      : 'bg-slate-400';

  const signalLabel =
    signalRStatus === 'connected'
      ? 'Realtime đã kết nối'
      : signalRStatus === 'connecting' || signalRStatus === 'reconnecting'
      ? 'Đang kết nối lại Realtime'
      : 'Chế độ ngoại tuyến Realtime';

  const handleItemClick = async (item: NotificationDto) => {
    if (!item.isRead) {
      await markAsReadMutation.mutateAsync(item.id);
    }
    const route = getNotificationRoute(item, user?.role);
    setOpen(false);
    if (route) {
      router.push(route);
    }
  };

  return (
    <div ref={containerRef} className="relative">
      <button
        type="button"
        onClick={() => setOpen((prev) => !prev)}
        aria-label="Mở danh sách thông báo"
        aria-expanded={open}
        title={signalLabel}
        className="relative p-2.5 rounded-xl text-slate-600 hover:text-blue-600 hover:bg-blue-50/80 transition-colors cursor-pointer"
      >
        <Bell className="w-5 h-5" aria-hidden="true" />
        <span
          className={`absolute bottom-1.5 left-1.5 w-2 h-2 rounded-full ring-2 ring-white ${signalDotColor}`}
          title={signalLabel}
        />
        {unreadCount > 0 && (
          <span className="absolute -top-0.5 -right-0.5 min-w-[20px] h-5 px-1.5 rounded-full bg-orange-600 text-white text-[10px] font-bold flex items-center justify-center tabular-nums shadow-xs">
            {unreadCount > 99 ? '99+' : unreadCount}
          </span>
        )}
      </button>

      {open && (
        <div className="absolute right-0 mt-2 w-80 sm:w-96 bg-white rounded-2xl border border-slate-200 shadow-2xl z-50 overflow-hidden">
          <div className="px-4 py-3 border-b border-slate-200 bg-slate-50/80 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <span className="text-sm font-bold text-slate-900">Thông báo</span>
              <span className="inline-flex items-center gap-1 text-[11px] font-medium text-slate-500 bg-white px-2 py-0.5 rounded-full border border-slate-200">
                <CircleDot
                  className={`w-3 h-3 ${
                    signalRStatus === 'connected' ? 'text-emerald-500' : 'text-slate-400'
                  }`}
                />
                {signalRStatus === 'connected' ? 'Live' : 'Offline'}
              </span>
            </div>

            {unreadCount > 0 && (
              <button
                type="button"
                onClick={() => markAllAsReadMutation.mutate()}
                disabled={markAllAsReadMutation.isPending}
                className="text-xs font-semibold text-blue-600 hover:text-blue-700 flex items-center gap-1 cursor-pointer disabled:opacity-50"
              >
                <CheckCheck className="w-3.5 h-3.5" />
                Đọc tất cả
              </button>
            )}
          </div>

          <div className="px-4 py-2 border-b border-slate-100 flex items-center gap-2 bg-white">
            <button
              type="button"
              onClick={() => setUnreadOnly(false)}
              className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-colors cursor-pointer ${
                !unreadOnly ? 'bg-blue-50 text-blue-700' : 'text-slate-500 hover:text-slate-800'
              }`}
            >
              Tất cả
            </button>
            <button
              type="button"
              onClick={() => setUnreadOnly(true)}
              className={`px-2.5 py-1 rounded-lg text-xs font-semibold transition-colors cursor-pointer ${
                unreadOnly ? 'bg-blue-50 text-blue-700' : 'text-slate-500 hover:text-slate-800'
              }`}
            >
              Chưa đọc ({unreadCount})
            </button>
          </div>

          <div className="max-h-96 overflow-y-auto divide-y divide-slate-100">
            {notificationsQuery.isLoading ? (
              <div className="p-6 text-center text-xs text-slate-500">Đang tải thông báo...</div>
            ) : items.length === 0 ? (
              <div className="p-8 text-center text-xs text-slate-500">
                {unreadOnly ? 'Không có thông báo nào chưa đọc.' : 'Bạn chưa có thông báo nào.'}
              </div>
            ) : (
              items.map((item) => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => handleItemClick(item)}
                  className={`w-full text-left px-4 py-3 flex items-start gap-3 transition-colors cursor-pointer hover:bg-slate-50 ${
                    !item.isRead ? 'bg-blue-50/40' : 'bg-white'
                  }`}
                >
                  <div className="w-8 h-8 rounded-lg bg-slate-100 flex items-center justify-center shrink-0 mt-0.5">
                    <NotificationTypeIcon type={item.type} />
                  </div>
                  <div className="flex-1 min-w-0">
                    <div className="flex items-start justify-between gap-2">
                      <p className="text-xs font-semibold text-slate-900 line-clamp-1">{item.title}</p>
                      {!item.isRead && <span className="w-2 h-2 rounded-full bg-blue-600 shrink-0 mt-1" />}
                    </div>
                    <p className="text-xs text-slate-600 mt-0.5 line-clamp-2">{item.message}</p>
                    <p className="text-[11px] text-slate-400 mt-1 tabular-nums">
                      {new Date(item.createdAt).toLocaleString('vi-VN')}
                    </p>
                  </div>
                </button>
              ))
            )}
          </div>
        </div>
      )}
    </div>
  );
}
