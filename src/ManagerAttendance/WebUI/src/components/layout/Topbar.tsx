'use client';

import { useEffect, useState } from 'react';
import Link from 'next/link';
import { Clock, LogOut, Menu, Shield, User } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { NotificationDropdown } from '@/components/layout/NotificationDropdown';
import type { SignalRConnectionStatus } from '@/hooks/useSignalR';

interface TopbarProps {
  onOpenMobileMenu: () => void;
  signalRStatus: SignalRConnectionStatus;
}

export default function Topbar({ onOpenMobileMenu, signalRStatus }: TopbarProps) {
  const { user, logout } = useAuth();
  const [vnClock, setVnClock] = useState('');

  useEffect(() => {
    const updateClock = () => {
      const now = new Date();
      setVnClock(
        now.toLocaleTimeString('vi-VN', {
          timeZone: 'Asia/Ho_Chi_Minh',
          hour: '2-digit',
          minute: '2-digit',
          second: '2-digit',
        })
      );
    };
    updateClock();
    const timer = setInterval(updateClock, 1000);
    return () => clearInterval(timer);
  }, []);

  const displayName =
    user?.firstName || user?.lastName
      ? `${user.firstName ?? ''} ${user.lastName ?? ''}`.trim()
      : user?.email;

  const initials = (displayName || 'MA').substring(0, 2).toUpperCase();

  return (
    <header className="h-16 glass-surface border-b border-slate-200 px-4 sm:px-6 flex items-center justify-between sticky top-0 z-30 shadow-xs">
      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={onOpenMobileMenu}
          aria-label="Mở menu điều hướng"
          className="lg:hidden p-2 rounded-xl text-slate-600 hover:bg-slate-100 cursor-pointer"
        >
          <Menu className="w-5 h-5" />
        </button>

        <Link
          href="/dashboard"
          className="bg-blue-600 hover:bg-blue-700 text-white px-3 py-1.5 rounded-xl font-bold flex items-center gap-2 transition-colors shadow-xs"
        >
          <Clock className="w-4 h-4" aria-hidden="true" />
          <span className="text-sm sm:text-base tracking-tight">ManagerAttendance</span>
        </Link>

        <div className="hidden md:flex items-center gap-2 text-xs font-semibold px-3 py-1.5 bg-slate-100 text-slate-700 rounded-full tabular-nums">
          <span className="w-2 h-2 rounded-full bg-emerald-500" />
          <span>UTC+7</span>
          {vnClock && <span className="text-slate-900 font-bold">{vnClock}</span>}
        </div>
      </div>

      <div className="flex items-center gap-2 sm:gap-3">
        {user && (
          <>
            <NotificationDropdown signalRStatus={signalRStatus} />

            <Link
              href="/profile"
              className="flex items-center gap-2.5 pl-2 pr-3 py-1.5 rounded-xl hover:bg-slate-100 transition-colors"
            >
              <div className="w-9 h-9 rounded-full bg-blue-100 text-blue-700 font-bold text-xs flex items-center justify-center border border-blue-200 shrink-0">
                {initials}
              </div>

              <div className="text-left hidden sm:block">
                <div className="text-xs font-bold text-slate-900 leading-tight max-w-[160px] truncate">
                  {displayName}
                </div>
                <div className="text-[11px] text-slate-500 flex items-center gap-1 mt-0.5">
                  <Shield className="w-3 h-3 text-blue-600" aria-hidden="true" />
                  <span className="font-semibold text-blue-700">{user.role}</span>
                </div>
              </div>
            </Link>

            <Link
              href="/profile"
              title="Hồ sơ cá nhân"
              className="sm:hidden p-2 text-slate-500 hover:text-blue-600 hover:bg-blue-50 rounded-xl transition-colors"
            >
              <User className="w-5 h-5" />
            </Link>

            <button
              type="button"
              onClick={logout}
              title="Đăng xuất"
              aria-label="Đăng xuất"
              className="p-2 text-slate-500 hover:text-rose-600 hover:bg-rose-50 rounded-xl transition-colors cursor-pointer"
            >
              <LogOut className="w-5 h-5" />
            </button>
          </>
        )}
      </div>
    </header>
  );
}
