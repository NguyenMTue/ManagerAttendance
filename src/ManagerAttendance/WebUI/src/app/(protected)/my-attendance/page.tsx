'use client';

import { useEffect, useMemo, useState } from 'react';
import { Clock, FileText, LogIn, LogOut, Search } from 'lucide-react';
import { useAttendanceMutations, useMyAttendanceHistory } from '@/hooks/useAttendance';
import { getErrorMessage } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';

function getVnDateString(date: Date): string {
  return date.toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
}

export default function MyAttendancePage() {
  const myHistoryQuery = useMyAttendanceHistory(true);
  const { checkInMutation, checkOutMutation } = useAttendanceMutations();
  const toast = useToast();

  const [notes, setNotes] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [now, setNow] = useState<Date>(() => new Date());

  useEffect(() => {
    const timer = setInterval(() => setNow(new Date()), 1000);
    return () => clearInterval(timer);
  }, []);

  const history = useMemo(() => myHistoryQuery.data ?? [], [myHistoryQuery.data]);
  const vnTodayStr = getVnDateString(now);

  const todayRecord = useMemo(
    () => history.find((rec) => getVnDateString(new Date(rec.arrivalTime)) === vnTodayStr) ?? null,
    [history, vnTodayStr]
  );

  const filteredHistory = useMemo(() => {
    return history.filter((rec) => {
      const recDate = getVnDateString(new Date(rec.arrivalTime));
      if (fromDate && recDate < fromDate) return false;
      if (toDate && recDate > toDate) return false;
      return true;
    });
  }, [history, fromDate, toDate]);

  const handleCheckIn = async () => {
    try {
      await checkInMutation.mutateAsync({ notes: notes.trim() || undefined });
      toast.success('Check-In thành công', 'Đã ghi nhận giờ vào ca làm việc hôm nay.');
      setNotes('');
    } catch (err) {
      toast.error('Check-In thất bại', getErrorMessage(err));
    }
  };

  const handleCheckOut = async () => {
    try {
      await checkOutMutation.mutateAsync({ notes: notes.trim() || undefined });
      toast.success('Check-Out thành công', 'Đã ghi nhận giờ ra về và tổng kết công hôm nay.');
      setNotes('');
    } catch (err) {
      toast.error('Check-Out thất bại', getErrorMessage(err));
    }
  };

  const vnTimeDisplay = now.toLocaleTimeString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  });

  const vnDateDisplay = now.toLocaleDateString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  });

  const hasCheckedInToday = Boolean(todayRecord);
  const hasCheckedOutToday = Boolean(todayRecord?.departureTime);

  return (
    <div className="space-y-8">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Chấm Công Cá Nhân</h1>
        <p className="text-sm text-slate-500 mt-1">
          Thực hiện Check-In / Check-Out theo ca làm việc và theo dõi lịch sử chấm công cá nhân.
        </p>
      </div>

      {/* Hero Check-In / Check-Out Card */}
      <div className="bg-white p-6 sm:p-8 rounded-2xl border border-slate-200 shadow-sm max-w-3xl mx-auto">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 pb-6 border-b border-slate-100">
          <div>
            <div className="inline-flex items-center gap-2 px-3 py-1 bg-blue-50 text-blue-700 rounded-full text-xs font-semibold mb-2">
              <Clock className="w-3.5 h-3.5" aria-hidden="true" />
              <span>Giờ chuẩn Việt Nam (UTC+7)</span>
            </div>
            <div className="text-4xl font-extrabold text-slate-900 tabular-nums tracking-tight">
              {vnTimeDisplay}
            </div>
            <div className="text-sm text-slate-500 mt-1 capitalize">{vnDateDisplay}</div>
          </div>

          <div className="bg-slate-50 rounded-xl border border-slate-200 p-4 min-w-[220px] space-y-1.5">
            <div className="text-xs font-semibold text-slate-500 uppercase">Trạng thái hôm nay</div>
            <div>
              <StatusBadge status={todayRecord ? todayRecord.status : 'NotCheckedIn'} />
            </div>
            {todayRecord && (
              <div className="text-xs text-slate-600 space-y-0.5 tabular-nums pt-1">
                <div>
                  Vào ca:{' '}
                  <strong>
                    {new Date(todayRecord.arrivalTime).toLocaleTimeString('vi-VN', {
                      timeZone: 'Asia/Ho_Chi_Minh',
                    })}
                  </strong>
                </div>
                {todayRecord.departureTime && (
                  <div>
                    Ra về:{' '}
                    <strong>
                      {new Date(todayRecord.departureTime).toLocaleTimeString('vi-VN', {
                        timeZone: 'Asia/Ho_Chi_Minh',
                      })}
                    </strong>
                  </div>
                )}
                {todayRecord.workShiftName && (
                  <div className="text-slate-500">Ca: {todayRecord.workShiftName}</div>
                )}
              </div>
            )}
          </div>
        </div>

        <div className="space-y-4 pt-6">
          <div>
            <label htmlFor="attendance-notes" className="block text-sm font-semibold text-slate-700 mb-1.5">
              Ghi chú lượt chấm công (không bắt buộc)
            </label>
            <div className="relative">
              <FileText className="w-4.5 h-4.5 absolute left-3.5 top-3 text-slate-400" aria-hidden="true" />
              <input
                id="attendance-notes"
                type="text"
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="VD: Làm việc tại văn phòng, đi gặp khách hàng..."
                className="w-full pl-10 pr-4 py-2.5 border border-slate-300 rounded-xl text-sm focus:ring-2 focus:ring-blue-600 focus:outline-hidden"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-1">
            <button
              type="button"
              onClick={handleCheckIn}
              disabled={checkInMutation.isPending || hasCheckedInToday}
              className="py-3.5 px-5 bg-emerald-600 hover:bg-emerald-700 text-white font-bold rounded-xl shadow-sm transition-colors flex items-center justify-center gap-2 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
            >
              <LogIn className="w-5 h-5" aria-hidden="true" />
              <span>
                {checkInMutation.isPending
                  ? 'Đang xử lý...'
                  : hasCheckedInToday
                  ? 'Đã Check-In hôm nay'
                  : 'Check-In Vào Ca'}
              </span>
            </button>

            <button
              type="button"
              onClick={handleCheckOut}
              disabled={checkOutMutation.isPending || !hasCheckedInToday || todayRecord?.status === 'Absent'}
              className="py-3.5 px-5 bg-orange-600 hover:bg-orange-700 text-white font-bold rounded-xl shadow-sm transition-colors flex items-center justify-center gap-2 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
            >
              <LogOut className="w-5 h-5" aria-hidden="true" />
              <span>
                {checkOutMutation.isPending
                  ? 'Đang xử lý...'
                  : hasCheckedOutToday
                  ? 'Cập nhật Check-Out'
                  : 'Check-Out Ra Về'}
              </span>
            </button>
          </div>
        </div>
      </div>

      {/* History Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        <div className="p-5 sm:p-6 border-b border-slate-200 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <h2 className="text-lg font-bold text-slate-900">Lịch Sử Chấm Công Cá Nhân</h2>
          <div className="flex flex-wrap items-center gap-2">
            <div className="flex items-center gap-1.5 text-xs text-slate-600">
              <span>Từ</span>
              <input
                type="date"
                aria-label="Từ ngày"
                value={fromDate}
                onChange={(e) => setFromDate(e.target.value)}
                className="px-2.5 py-1.5 border border-slate-300 rounded-lg text-xs"
              />
            </div>
            <div className="flex items-center gap-1.5 text-xs text-slate-600">
              <span>Đến</span>
              <input
                type="date"
                aria-label="Đến ngày"
                value={toDate}
                onChange={(e) => setToDate(e.target.value)}
                className="px-2.5 py-1.5 border border-slate-300 rounded-lg text-xs"
              />
            </div>
            {(fromDate || toDate) && (
              <button
                type="button"
                onClick={() => {
                  setFromDate('');
                  setToDate('');
                }}
                className="px-2.5 py-1.5 text-xs font-semibold text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
              >
                Xóa lọc
              </button>
            )}
          </div>
        </div>

        {myHistoryQuery.isLoading ? (
          <LoadingState label="Đang tải lịch sử chấm công..." />
        ) : filteredHistory.length === 0 ? (
          <EmptyState
            icon={<Search className="w-6 h-6" />}
            title="Chưa có dữ liệu chấm công"
            description="Không tìm thấy bản ghi chấm công nào trong khoảng thời gian đã chọn."
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-5 py-3.5">Ngày</th>
                  <th className="px-5 py-3.5">Ca làm việc</th>
                  <th className="px-5 py-3.5">Check-In</th>
                  <th className="px-5 py-3.5">Check-Out</th>
                  <th className="px-5 py-3.5">Giờ công</th>
                  <th className="px-5 py-3.5">OT</th>
                  <th className="px-5 py-3.5">Trạng thái</th>
                  <th className="px-5 py-3.5">Ghi chú</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {filteredHistory.map((rec) => (
                  <tr key={rec.id} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                      {new Date(rec.arrivalTime).toLocaleDateString('vi-VN', {
                        timeZone: 'Asia/Ho_Chi_Minh',
                      })}
                    </td>
                    <td className="px-5 py-3.5 text-slate-700 whitespace-nowrap">
                      {rec.workShiftName || 'Mặc định'}
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs text-slate-800 tabular-nums whitespace-nowrap">
                      {new Date(rec.arrivalTime).toLocaleTimeString('vi-VN', {
                        timeZone: 'Asia/Ho_Chi_Minh',
                      })}
                      {rec.lateMinutes > 0 && (
                        <span className="ml-1.5 text-amber-700 font-semibold">
                          (+{rec.lateMinutes}p)
                        </span>
                      )}
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs text-slate-800 tabular-nums whitespace-nowrap">
                      {rec.departureTime
                        ? new Date(rec.departureTime).toLocaleTimeString('vi-VN', {
                            timeZone: 'Asia/Ho_Chi_Minh',
                          })
                        : '—'}
                      {rec.earlyLeaveMinutes > 0 && (
                        <span className="ml-1.5 text-orange-700 font-semibold">
                          (-{rec.earlyLeaveMinutes}p)
                        </span>
                      )}
                    </td>
                    <td className="px-5 py-3.5 font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                      {rec.workingHours}h
                    </td>
                    <td className="px-5 py-3.5 font-semibold text-indigo-700 tabular-nums whitespace-nowrap">
                      {rec.overtimeHours > 0 ? `${rec.overtimeHours}h` : '—'}
                    </td>
                    <td className="px-5 py-3.5">
                      <StatusBadge status={rec.status} />
                    </td>
                    <td className="px-5 py-3.5 text-xs text-slate-500 max-w-[220px] truncate">
                      {rec.notes || '—'}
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
