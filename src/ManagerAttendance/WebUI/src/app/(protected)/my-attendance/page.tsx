'use client';

import { useEffect, useMemo, useState } from 'react';
import {
  Ban,
  Clock,
  FileText,
  FileWarning,
  LogIn,
  LogOut,
  MapPin,
  Plus,
  Search,
} from 'lucide-react';
import { useAttendanceMutations, useMyAttendanceHistory } from '@/hooks/useAttendance';
import {
  useCancelAttendanceCorrection,
  useCreateAttendanceCorrection,
  useMyAttendanceCorrections,
} from '@/hooks/useCorrections';
import { getErrorMessage } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { Modal } from '@/components/ui/Modal';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { AttendanceCorrectionRequestDto, CorrectionType } from '@/types';

function getVnDateString(date: Date): string {
  return date.toLocaleDateString('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' });
}

function captureGpsAndDevice(): Promise<{ latitude?: number; longitude?: number; deviceInfo: string }> {
  const deviceInfo = typeof navigator !== 'undefined' ? navigator.userAgent.slice(0, 120) : 'Web';
  if (typeof navigator === 'undefined' || !navigator.geolocation) {
    return Promise.resolve({ deviceInfo });
  }

  return new Promise((resolve) => {
    navigator.geolocation.getCurrentPosition(
      (pos) =>
        resolve({
          latitude: Number(pos.coords.latitude.toFixed(6)),
          longitude: Number(pos.coords.longitude.toFixed(6)),
          deviceInfo,
        }),
      () => resolve({ deviceInfo }),
      { enableHighAccuracy: true, timeout: 5000, maximumAge: 60000 }
    );
  });
}

function vnLocalToIso(val: string): string | null {
  return val ? new Date(`${val}:00+07:00`).toISOString() : null;
}

export default function MyAttendancePage() {
  const myHistoryQuery = useMyAttendanceHistory(true);
  const myCorrectionsQuery = useMyAttendanceCorrections(true);
  const { checkInMutation, checkOutMutation } = useAttendanceMutations();
  const createCorrectionMutation = useCreateAttendanceCorrection();
  const cancelCorrectionMutation = useCancelAttendanceCorrection();
  const toast = useToast();

  const [notes, setNotes] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [now, setNow] = useState<Date>(() => new Date());

  // Correction Modal State
  const [correctionOpen, setCorrectionOpen] = useState(false);
  const [corrTargetDate, setCorrTargetDate] = useState('');
  const [corrType, setCorrType] = useState<CorrectionType>('WrongTime');
  const [corrArrival, setCorrArrival] = useState('');
  const [corrDeparture, setCorrDeparture] = useState('');
  const [corrReason, setCorrReason] = useState('');
  const [cancellingCorrection, setCancellingCorrection] =
    useState<AttendanceCorrectionRequestDto | null>(null);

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

  const openOvernightRecord = useMemo(() => {
    if (todayRecord) return null;
    const cutoffMs = now.getTime() - 24 * 60 * 60 * 1000;
    return (
      history.find(
        (rec) =>
          !rec.departureTime &&
          rec.status !== 'Absent' &&
          new Date(rec.arrivalTime).getTime() >= cutoffMs
      ) ?? null
    );
  }, [history, todayRecord, now]);

  const activeShiftRecord = todayRecord ?? openOvernightRecord;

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
      const geo = await captureGpsAndDevice();
      const res = await checkInMutation.mutateAsync({
        notes: notes.trim() || undefined,
        latitude: geo.latitude,
        longitude: geo.longitude,
        deviceInfo: geo.deviceInfo,
      });
      if (
        res.locationValidationStatus === 'OutsideGeofence' ||
        res.locationValidationStatus === 'UntrustedIp' ||
        res.locationValidationStatus === 'NotProvided'
      ) {
        toast.info(
          'Check-In thành công (Cảnh báo vị trí)',
          `Đã ghi nhận giờ vào ca với trạng thái xác thực: ${res.locationValidationStatus}.`
        );
      } else {
        toast.success('Check-In thành công', 'Đã ghi nhận giờ vào ca làm việc hôm nay.');
      }
      setNotes('');
    } catch (err) {
      toast.error('Check-In thất bại', getErrorMessage(err));
    }
  };

  const handleCheckOut = async () => {
    try {
      const geo = await captureGpsAndDevice();
      await checkOutMutation.mutateAsync({
        notes: notes.trim() || undefined,
        latitude: geo.latitude,
        longitude: geo.longitude,
        deviceInfo: geo.deviceInfo,
      });
      toast.success('Check-Out thành công', 'Đã ghi nhận giờ ra về và tổng kết công.');
      setNotes('');
    } catch (err) {
      toast.error('Check-Out thất bại', getErrorMessage(err));
    }
  };

  const openCorrectionModal = (presetDate?: string, presetType?: CorrectionType) => {
    const target = presetDate || vnTodayStr;
    setCorrTargetDate(target);
    setCorrType(presetType || 'WrongTime');
    setCorrArrival(`${target}T08:30`);
    setCorrDeparture(`${target}T17:30`);
    setCorrReason('');
    setCorrectionOpen(true);
  };

  const handleCreateCorrection = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await createCorrectionMutation.mutateAsync({
        targetDate: corrTargetDate,
        correctionType: corrType,
        requestedArrivalTime: corrArrival ? vnLocalToIso(corrArrival) : null,
        requestedDepartureTime: corrDeparture ? vnLocalToIso(corrDeparture) : null,
        reason: corrReason.trim(),
      });
      toast.success('Đã gửi đơn giải trình', 'Đơn giải trình chấm công đang chờ quản lý/HR duyệt.');
      setCorrectionOpen(false);
    } catch (err) {
      toast.error('Gửi giải trình thất bại', getErrorMessage(err));
    }
  };

  const handleCancelCorrection = async () => {
    if (!cancellingCorrection) return;
    try {
      await cancelCorrectionMutation.mutateAsync(cancellingCorrection.id);
      toast.success('Đã hủy đơn giải trình', `Đơn #${cancellingCorrection.id} đã được hủy.`);
      setCancellingCorrection(null);
    } catch (err) {
      toast.error('Hủy đơn giải trình thất bại', getErrorMessage(err));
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
  const hasCheckedOutActive = Boolean(activeShiftRecord?.departureTime);
  const myCorrections = myCorrectionsQuery.data ?? [];

  return (
    <div className="space-y-8">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Chấm Công Cá Nhân</h1>
          <p className="text-sm text-slate-500 mt-1">
            Thực hiện Check-In / Check-Out theo ca làm việc, gửi giải trình chấm công và theo dõi lịch sử cá nhân.
          </p>
        </div>

        <button
          type="button"
          onClick={() => openCorrectionModal()}
          className="px-4 py-2.5 bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer self-start"
        >
          <Plus className="w-4 h-4" />
          <span>Gửi giải trình chấm công</span>
        </button>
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

          <div className="bg-slate-50 rounded-xl border border-slate-200 p-4 min-w-[235px] space-y-1.5">
            <div className="text-xs font-semibold text-slate-500 uppercase">
              {openOvernightRecord ? 'Ca qua đêm đang mở' : 'Trạng thái hôm nay'}
            </div>
            <div className="flex flex-wrap items-center gap-1.5">
              <StatusBadge status={activeShiftRecord ? activeShiftRecord.status : 'NotCheckedIn'} />
              {activeShiftRecord && (
                <StatusBadge status={activeShiftRecord.locationValidationStatus} />
              )}
            </div>
            {activeShiftRecord && (
              <div className="text-xs text-slate-600 space-y-0.5 tabular-nums pt-1">
                <div>
                  Vào ca:{' '}
                  <strong>
                    {new Date(activeShiftRecord.arrivalTime).toLocaleString('vi-VN', {
                      timeZone: 'Asia/Ho_Chi_Minh',
                    })}
                  </strong>
                </div>
                {activeShiftRecord.departureTime && (
                  <div>
                    Ra về:{' '}
                    <strong>
                      {new Date(activeShiftRecord.departureTime).toLocaleTimeString('vi-VN', {
                        timeZone: 'Asia/Ho_Chi_Minh',
                      })}
                    </strong>
                  </div>
                )}
                {activeShiftRecord.workShiftName && (
                  <div className="text-slate-500">Ca: {activeShiftRecord.workShiftName}</div>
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
            <p className="mt-1.5 inline-flex items-center gap-1.5 text-[11px] text-slate-500">
              <MapPin className="w-3.5 h-3.5 text-slate-400" aria-hidden="true" />
              <span>Trình duyệt sẽ tự động đính kèm tọa độ GPS (nếu được cấp phép) và IP để xác thực vị trí.</span>
            </p>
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
              disabled={
                checkOutMutation.isPending ||
                !activeShiftRecord ||
                activeShiftRecord.status === 'Absent'
              }
              className="py-3.5 px-5 bg-orange-600 hover:bg-orange-700 text-white font-bold rounded-xl shadow-sm transition-colors flex items-center justify-center gap-2 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed"
            >
              <LogOut className="w-5 h-5" aria-hidden="true" />
              <span>
                {checkOutMutation.isPending
                  ? 'Đang xử lý...'
                  : openOvernightRecord
                  ? 'Check-Out Ca Qua Đêm'
                  : hasCheckedOutActive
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
                  <th className="px-5 py-3.5">Xác thực vị trí</th>
                  <th className="px-5 py-3.5">Ghi chú</th>
                  <th className="px-5 py-3.5 text-right">Giải trình</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {filteredHistory.map((rec) => {
                  const recDateVn = getVnDateString(new Date(rec.arrivalTime));
                  return (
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
                      <td
                        className="px-5 py-3.5"
                        title={[
                          rec.checkInIp ? `IP In: ${rec.checkInIp}` : null,
                          rec.checkInLatitude != null && rec.checkInLongitude != null
                            ? `GPS: ${rec.checkInLatitude}, ${rec.checkInLongitude}`
                            : null,
                        ]
                          .filter(Boolean)
                          .join(' | ')}
                      >
                        <StatusBadge status={rec.locationValidationStatus} />
                      </td>
                      <td className="px-5 py-3.5 text-xs text-slate-500 max-w-[200px] truncate">
                        {rec.notes || '—'}
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        <button
                          type="button"
                          onClick={() =>
                            openCorrectionModal(
                              recDateVn,
                              !rec.departureTime ? 'ForgotCheckOut' : 'WrongTime'
                            )
                          }
                          className="px-2.5 py-1 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                        >
                          <FileWarning className="w-3.5 h-3.5" /> Giải trình
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {/* My Corrections Table */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        <div className="p-5 sm:p-6 border-b border-slate-200 flex items-center justify-between gap-4">
          <div>
            <h2 className="text-lg font-bold text-slate-900">Đơn Giải Trình Chấm Công Của Tôi</h2>
            <p className="text-xs text-slate-500 mt-0.5">
              Theo dõi tình trạng giải trình quên Check-In / Check-Out hoặc sai giờ công.
            </p>
          </div>
        </div>

        {myCorrectionsQuery.isLoading ? (
          <LoadingState label="Đang tải danh sách đơn giải trình..." />
        ) : myCorrections.length === 0 ? (
          <EmptyState
            title="Chưa có đơn giải trình nào"
            description="Nhấn 'Gửi giải trình chấm công' khi bạn quên chấm công hoặc cần điều chỉnh giờ làm."
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-5 py-3.5">Ngày công</th>
                  <th className="px-5 py-3.5">Loại giải trình</th>
                  <th className="px-5 py-3.5">Giờ đề xuất</th>
                  <th className="px-5 py-3.5">Lý do</th>
                  <th className="px-5 py-3.5">Trạng thái</th>
                  <th className="px-5 py-3.5">Ghi chú duyệt</th>
                  <th className="px-5 py-3.5 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {myCorrections.map((item) => (
                  <tr key={item.id} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 font-mono text-xs font-semibold text-slate-900">
                      {item.targetDate}
                    </td>
                    <td className="px-5 py-3.5">
                      <StatusBadge status={item.correctionType} />
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs tabular-nums">
                      <div>
                        Vào:{' '}
                        {item.requestedArrivalTime
                          ? new Date(item.requestedArrivalTime).toLocaleTimeString('vi-VN', {
                              timeZone: 'Asia/Ho_Chi_Minh',
                              hour: '2-digit',
                              minute: '2-digit',
                            })
                          : '—'}
                      </div>
                      <div>
                        Ra:{' '}
                        {item.requestedDepartureTime
                          ? new Date(item.requestedDepartureTime).toLocaleTimeString('vi-VN', {
                              timeZone: 'Asia/Ho_Chi_Minh',
                              hour: '2-digit',
                              minute: '2-digit',
                            })
                          : '—'}
                      </div>
                    </td>
                    <td className="px-5 py-3.5 text-xs max-w-xs truncate">{item.reason}</td>
                    <td className="px-5 py-3.5">
                      <StatusBadge status={item.status} />
                    </td>
                    <td className="px-5 py-3.5 text-xs text-slate-500 max-w-xs truncate">
                      {item.approverNotes || '—'}
                    </td>
                    <td className="px-5 py-3.5 text-right">
                      {item.status === 'Pending' && (
                        <button
                          type="button"
                          onClick={() => setCancellingCorrection(item)}
                          className="px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                        >
                          <Ban className="w-3.5 h-3.5" /> Hủy đơn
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

      {/* Create Correction Modal */}
      <Modal
        open={correctionOpen}
        onClose={() => setCorrectionOpen(false)}
        title="Gửi Đơn Giải Trình Chấm Công"
        subtitle="Sau khi được duyệt, hệ thống tự động cập nhật bảng công và tính lại giờ làm."
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleCreateCorrection} className="space-y-4">
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày công *</label>
              <input
                type="date"
                required
                max={vnTodayStr}
                value={corrTargetDate}
                onChange={(e) => setCorrTargetDate(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Loại giải trình *</label>
              <select
                value={corrType}
                onChange={(e) => setCorrType(e.target.value as CorrectionType)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
              >
                <option value="ForgotCheckIn">Quên Check-In</option>
                <option value="ForgotCheckOut">Quên Check-Out</option>
                <option value="WrongTime">Sai giờ công</option>
                <option value="MissingRecord">Bổ sung công thiếu</option>
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Giờ vào ca đề xuất
              </label>
              <input
                type="datetime-local"
                value={corrArrival}
                onChange={(e) => setCorrArrival(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-xs"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Giờ ra về đề xuất
              </label>
              <input
                type="datetime-local"
                value={corrDeparture}
                onChange={(e) => setCorrDeparture(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-xs"
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do giải trình *</label>
            <textarea
              required
              rows={3}
              maxLength={500}
              value={corrReason}
              onChange={(e) => setCorrReason(e.target.value)}
              placeholder="Mô tả lý do quên chấm công hoặc cần điều chỉnh giờ..."
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>

          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setCorrectionOpen(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={createCorrectionMutation.isPending}
              className="px-4 py-2 bg-indigo-600 hover:bg-indigo-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {createCorrectionMutation.isPending ? 'Đang gửi...' : 'Gửi giải trình'}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(cancellingCorrection)}
        onClose={() => setCancellingCorrection(null)}
        onConfirm={handleCancelCorrection}
        title="Xác nhận hủy đơn giải trình"
        description={
          cancellingCorrection
            ? `Bạn có chắc chắn muốn hủy đơn giải trình ngày ${cancellingCorrection.targetDate}?`
            : ''
        }
        confirmLabel="Hủy đơn"
        isLoading={cancelCorrectionMutation.isPending}
      />
    </div>
  );
}
