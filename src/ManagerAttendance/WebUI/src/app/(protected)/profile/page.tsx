'use client';

import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Building2, KeyRound, Mail, Phone, Shield, UserCircle2 } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useEmployeeById } from '@/hooks/useEmployees';
import { getErrorMessage } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { StatusBadge } from '@/components/ui/StatusBadge';
import { LoadingState } from '@/components/ui/LoadingState';

const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Vui lòng nhập mật khẩu hiện tại.'),
    newPassword: z
      .string()
      .min(6, 'Mật khẩu mới phải có ít nhất 6 ký tự.')
      .regex(/[A-Z]/, 'Mật khẩu mới cần có ít nhất 1 chữ hoa.')
      .regex(/[a-z]/, 'Mật khẩu mới cần có ít nhất 1 chữ thường.')
      .regex(/[0-9]/, 'Mật khẩu mới cần có ít nhất 1 chữ số.'),
    confirmNewPassword: z.string().min(1, 'Vui lòng xác nhận mật khẩu mới.'),
  })
  .refine((data) => data.newPassword !== data.currentPassword, {
    path: ['newPassword'],
    message: 'Mật khẩu mới phải khác mật khẩu hiện tại.',
  })
  .refine((data) => data.confirmNewPassword === data.newPassword, {
    path: ['confirmNewPassword'],
    message: 'Xác nhận mật khẩu không khớp.',
  });

type ChangePasswordValues = z.infer<typeof changePasswordSchema>;

export default function ProfilePage() {
  const { user, currentUser, changePassword, logout } = useAuth();
  const toast = useToast();
  const [passwordChangedSuccess, setPasswordChangedSuccess] = useState(false);

  const employeeQuery = useEmployeeById(user?.employeeId, Boolean(user?.employeeId));

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: {
      currentPassword: '',
      newPassword: '',
      confirmNewPassword: '',
    },
  });

  const onSubmitPassword = async (values: ChangePasswordValues) => {
    try {
      await changePassword(values);
      reset();
      setPasswordChangedSuccess(true);
      toast.success(
        'Đổi mật khẩu thành công',
        'Toàn bộ phiên đăng nhập cũ đã được thu hồi. Bạn có thể đăng nhập lại với mật khẩu mới.'
      );
    } catch (err) {
      toast.error('Đổi mật khẩu thất bại', getErrorMessage(err));
    }
  };

  const emp = employeeQuery.data;
  const fullName =
    emp
      ? `${emp.firstName} ${emp.lastName}`
      : currentUser?.firstName || currentUser?.lastName
      ? `${currentUser.firstName ?? ''} ${currentUser.lastName ?? ''}`.trim()
      : user?.email;

  return (
    <div className="space-y-6 max-w-5xl mx-auto">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Hồ Sơ Cá Nhân & Bảo Mật</h1>
        <p className="text-sm text-slate-500 mt-1">
          Xem thông tin tài khoản, chi tiết hồ sơ nhân sự và cập nhật mật khẩu định kỳ.
        </p>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        {/* Profile Card */}
        <div className="lg:col-span-7 bg-white rounded-2xl border border-slate-200 shadow-xs p-6 space-y-6">
          <div className="flex items-center gap-4 pb-5 border-b border-slate-100">
            <div className="w-16 h-16 rounded-2xl bg-blue-100 text-blue-700 font-extrabold text-xl flex items-center justify-center border border-blue-200 shrink-0">
              {(fullName || 'MA').substring(0, 2).toUpperCase()}
            </div>
            <div>
              <h2 className="text-xl font-bold text-slate-900">{fullName}</h2>
              <div className="flex flex-wrap items-center gap-2 mt-1">
                <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold bg-blue-50 text-blue-700 border border-blue-200">
                  <Shield className="w-3 h-3" /> {user?.role}
                </span>
                {emp && <StatusBadge status={emp.employmentStatus} />}
              </div>
            </div>
          </div>

          {employeeQuery.isLoading ? (
            <LoadingState label="Đang tải chi tiết nhân viên..." />
          ) : (
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
              <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200/80">
                <div className="text-xs font-semibold text-slate-500 flex items-center gap-1.5">
                  <Mail className="w-3.5 h-3.5" /> Email
                </div>
                <div className="font-semibold text-slate-900 mt-1 break-all">{user?.email}</div>
              </div>

              <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200/80">
                <div className="text-xs font-semibold text-slate-500 flex items-center gap-1.5">
                  <UserCircle2 className="w-3.5 h-3.5" /> Mã nhân viên / Loại NV
                </div>
                <div className="font-semibold text-slate-900 mt-1">
                  {emp?.employeeCode || (user?.employeeId ? `#${user.employeeId}` : 'Chưa gắn hồ sơ')}
                  {emp?.employeeType ? ` • ${emp.employeeType}` : ''}
                </div>
              </div>

              <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200/80">
                <div className="text-xs font-semibold text-slate-500 flex items-center gap-1.5">
                  <Building2 className="w-3.5 h-3.5" /> Phòng ban & Chức vụ
                </div>
                <div className="font-semibold text-slate-900 mt-1">
                  {emp?.departmentName || emp?.department || currentUser?.department || '—'}
                  {emp?.positionName ? ` • ${emp.positionName}` : ''}
                </div>
              </div>

              <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200/80">
                <div className="text-xs font-semibold text-slate-500 flex items-center gap-1.5">
                  <Phone className="w-3.5 h-3.5" /> Số điện thoại & Cấp bậc
                </div>
                <div className="font-semibold text-slate-900 mt-1">
                  {emp?.phoneNumber || 'Chưa cập nhật'} • {emp?.band || currentUser?.band || '—'}
                </div>
              </div>

              {emp?.directManagerName && (
                <div className="sm:col-span-2 p-3.5 rounded-xl bg-slate-50 border border-slate-200/80">
                  <div className="text-xs font-semibold text-slate-500">Quản lý trực tiếp</div>
                  <div className="font-semibold text-slate-900 mt-1">{emp.directManagerName}</div>
                </div>
              )}
            </div>
          )}
        </div>

        {/* Change Password Form */}
        <div className="lg:col-span-5 bg-white rounded-2xl border border-slate-200 shadow-xs p-6 space-y-5">
          <div className="flex items-center gap-2.5">
            <div className="w-10 h-10 rounded-xl bg-orange-50 text-orange-600 flex items-center justify-center">
              <KeyRound className="w-5 h-5" />
            </div>
            <div>
              <h2 className="text-base font-bold text-slate-900">Đổi Mật Khẩu</h2>
              <p className="text-xs text-slate-500">Tối thiểu 6 ký tự gồm chữ hoa, thường và số</p>
            </div>
          </div>

          {passwordChangedSuccess && (
            <div className="p-3.5 bg-emerald-50 border border-emerald-200 rounded-xl text-xs text-emerald-800 space-y-2">
              <p className="font-semibold">Mật khẩu đã được cập nhật và Refresh Token đã thu hồi.</p>
              <button
                type="button"
                onClick={logout}
                className="px-3 py-1.5 bg-emerald-600 hover:bg-emerald-700 text-white font-semibold rounded-lg cursor-pointer"
              >
                Đăng xuất & Đăng nhập lại
              </button>
            </div>
          )}

          <form onSubmit={handleSubmit(onSubmitPassword)} className="space-y-4" noValidate>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mật khẩu hiện tại *</label>
              <input
                type="password"
                autoComplete="current-password"
                {...register('currentPassword')}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
              {errors.currentPassword && (
                <p className="text-xs text-rose-600 mt-1 font-medium">{errors.currentPassword.message}</p>
              )}
            </div>

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mật khẩu mới *</label>
              <input
                type="password"
                autoComplete="new-password"
                {...register('newPassword')}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
              {errors.newPassword && (
                <p className="text-xs text-rose-600 mt-1 font-medium">{errors.newPassword.message}</p>
              )}
            </div>

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Xác nhận mật khẩu mới *</label>
              <input
                type="password"
                autoComplete="new-password"
                {...register('confirmNewPassword')}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
              {errors.confirmNewPassword && (
                <p className="text-xs text-rose-600 mt-1 font-medium">{errors.confirmNewPassword.message}</p>
              )}
            </div>

            <button
              type="submit"
              disabled={isSubmitting}
              className="w-full py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl cursor-pointer disabled:opacity-50"
            >
              {isSubmitting ? 'Đang cập nhật...' : 'Cập nhật mật khẩu'}
            </button>
          </form>
        </div>
      </div>
    </div>
  );
}
