'use client';

interface StatusBadgeProps {
  status?: string | null;
  className?: string;
}

const STATUS_MAP: Record<string, { label: string; style: string }> = {
  Present: { label: 'Đúng giờ', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  Late: { label: 'Đi muộn', style: 'bg-amber-100 text-amber-800 border-amber-200' },
  LeftEarly: { label: 'Về sớm', style: 'bg-orange-100 text-orange-800 border-orange-200' },
  Absent: { label: 'Vắng mặt', style: 'bg-rose-100 text-rose-800 border-rose-200' },
  OnLeave: { label: 'Nghỉ phép', style: 'bg-sky-100 text-sky-800 border-sky-200' },
  NotCheckedIn: { label: 'Chưa Check-In', style: 'bg-slate-100 text-slate-700 border-slate-200' },

  Pending: { label: 'Chờ duyệt', style: 'bg-amber-100 text-amber-800 border-amber-200' },
  PendingExecutive: { label: 'Chờ Giám đốc', style: 'bg-indigo-100 text-indigo-800 border-indigo-200' },
  Approved: { label: 'Đã duyệt', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  Rejected: { label: 'Từ chối', style: 'bg-rose-100 text-rose-800 border-rose-200' },
  Cancelled: { label: 'Đã hủy', style: 'bg-slate-100 text-slate-600 border-slate-200' },

  Active: { label: 'Đang làm việc', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  Probation: { label: 'Thử việc', style: 'bg-sky-100 text-sky-800 border-sky-200' },
  Terminated: { label: 'Đã nghỉ việc', style: 'bg-rose-100 text-rose-800 border-rose-200' },

  Create: { label: 'Tạo mới', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  Update: { label: 'Cập nhật', style: 'bg-blue-100 text-blue-800 border-blue-200' },
  Approve: { label: 'Phê duyệt', style: 'bg-indigo-100 text-indigo-800 border-indigo-200' },
  Reject: { label: 'Từ chối', style: 'bg-orange-100 text-orange-800 border-orange-200' },
  Cancel: { label: 'Hủy bỏ', style: 'bg-slate-100 text-slate-700 border-slate-200' },
  Delete: { label: 'Xóa', style: 'bg-rose-100 text-rose-800 border-rose-200' },

  Verified: { label: 'Hợp lệ (GPS/IP)', style: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  OutsideGeofence: { label: 'Ngoài vùng GPS', style: 'bg-rose-100 text-rose-800 border-rose-200' },
  UntrustedIp: { label: 'IP ngoài văn phòng', style: 'bg-amber-100 text-amber-800 border-amber-200' },
  NotProvided: { label: 'Thiếu tọa độ GPS', style: 'bg-orange-100 text-orange-800 border-orange-200' },
  NotRequired: { label: 'Không kiểm tra', style: 'bg-slate-100 text-slate-600 border-slate-200' },

  ForgotCheckIn: { label: 'Quên Check-In', style: 'bg-amber-100 text-amber-800 border-amber-200' },
  ForgotCheckOut: { label: 'Quên Check-Out', style: 'bg-orange-100 text-orange-800 border-orange-200' },
  WrongTime: { label: 'Sai giờ công', style: 'bg-sky-100 text-sky-800 border-sky-200' },
  MissingRecord: { label: 'Bổ sung công thiếu', style: 'bg-indigo-100 text-indigo-800 border-indigo-200' },

  FullDay: { label: 'Cả ngày', style: 'bg-slate-100 text-slate-700 border-slate-200' },
  Morning: { label: 'Buổi sáng (0.5)', style: 'bg-sky-100 text-sky-800 border-sky-200' },
  Afternoon: { label: 'Buổi chiều (0.5)', style: 'bg-indigo-100 text-indigo-800 border-indigo-200' },
};

export function StatusBadge({ status, className = '' }: StatusBadgeProps) {
  const key = status || '';
  const config = STATUS_MAP[key] ?? {
    label: key || 'Không xác định',
    style: 'bg-slate-100 text-slate-700 border-slate-200',
  };

  return (
    <span
      className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold border whitespace-nowrap ${config.style} ${className}`}
    >
      {config.label}
    </span>
  );
}
