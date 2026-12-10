'use client';

import { Suspense, useState } from 'react';
import { useSearchParams } from 'next/navigation';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Clock, Eye, EyeOff, Lock, Mail, ShieldCheck } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { getErrorMessage } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';

const loginSchema = z.object({
  email: z.string().trim().min(1, 'Vui lòng nhập Email.').email('Email không đúng định dạng.'),
  password: z.string().min(1, 'Vui lòng nhập Mật khẩu.'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

const showDemoAccounts =
  process.env.NEXT_PUBLIC_SHOW_DEMO_ACCOUNTS === 'true' ||
  (process.env.NODE_ENV !== 'production' && process.env.NEXT_PUBLIC_SHOW_DEMO_ACCOUNTS !== 'false');

function LoginFormContent() {
  const { login } = useAuth();
  const toast = useToast();
  const searchParams = useSearchParams();
  const redirectTarget = searchParams.get('redirect');
  const [showPassword, setShowPassword] = useState(false);
  const [serverError, setServerError] = useState('');

  const {
    register,
    handleSubmit,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  const onSubmit = async (values: LoginFormValues) => {
    setServerError('');
    try {
      await login(values, redirectTarget);
      toast.success('Đăng nhập thành công', `Chào mừng ${values.email} quay trở lại.`);
    } catch (err) {
      setServerError(
        getErrorMessage(err, 'Đăng nhập thất bại. Vui lòng kiểm tra lại Email hoặc Mật khẩu.')
      );
    }
  };

  const fillDemo = (email: string, password: string) => {
    setValue('email', email, { shouldValidate: true });
    setValue('password', password, { shouldValidate: true });
  };

  return (
    <div className="min-h-screen bg-gradient-to-br from-slate-100 via-blue-50/40 to-slate-100 flex items-center justify-center p-4">
      <div className="w-full max-w-md bg-white rounded-2xl shadow-xl border border-slate-200 p-8">
        <div className="text-center mb-8">
          <div className="w-14 h-14 bg-blue-600 text-white rounded-2xl flex items-center justify-center mx-auto mb-4 shadow-md shadow-blue-600/20">
            <Clock className="w-7 h-7" aria-hidden="true" />
          </div>
          <h1 className="text-2xl font-bold text-slate-900 tracking-tight">ManagerAttendance</h1>
          <p className="text-sm text-slate-500 mt-1">
            Đăng nhập hệ thống Quản lý Nhân sự & Chấm công
          </p>
        </div>

        {serverError && (
          <div
            role="alert"
            className="mb-6 p-3.5 bg-rose-50 border border-rose-200 text-rose-800 text-sm rounded-xl font-medium"
          >
            {serverError}
          </div>
        )}

        <form onSubmit={handleSubmit(onSubmit)} className="space-y-5" noValidate>
          <div>
            <label htmlFor="login-email" className="block text-sm font-semibold text-slate-700 mb-1.5">
              Địa chỉ Email
            </label>
            <div className="relative">
              <Mail
                className="w-4.5 h-4.5 absolute left-3.5 top-1/2 -translate-y-1/2 text-slate-400"
                aria-hidden="true"
              />
              <input
                id="login-email"
                type="email"
                autoComplete="email"
                placeholder="admin@attendance.com"
                {...register('email')}
                className="w-full pl-10 pr-4 py-2.5 border border-slate-300 rounded-xl text-sm text-slate-900 focus:outline-hidden focus:ring-2 focus:ring-blue-600 focus:border-blue-600"
              />
            </div>
            {errors.email && (
              <p className="text-xs text-rose-600 mt-1.5 font-medium">{errors.email.message}</p>
            )}
          </div>

          <div>
            <label htmlFor="login-password" className="block text-sm font-semibold text-slate-700 mb-1.5">
              Mật khẩu
            </label>
            <div className="relative">
              <Lock
                className="w-4.5 h-4.5 absolute left-3.5 top-1/2 -translate-y-1/2 text-slate-400"
                aria-hidden="true"
              />
              <input
                id="login-password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="current-password"
                placeholder="••••••••"
                {...register('password')}
                className="w-full pl-10 pr-11 py-2.5 border border-slate-300 rounded-xl text-sm text-slate-900 focus:outline-hidden focus:ring-2 focus:ring-blue-600 focus:border-blue-600"
              />
              <button
                type="button"
                onClick={() => setShowPassword((prev) => !prev)}
                aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                className="absolute right-3 top-1/2 -translate-y-1/2 text-slate-400 hover:text-slate-700 p-1 cursor-pointer"
              >
                {showPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
              </button>
            </div>
            {errors.password && (
              <p className="text-xs text-rose-600 mt-1.5 font-medium">{errors.password.message}</p>
            )}
          </div>

          <button
            type="submit"
            disabled={isSubmitting}
            className="w-full py-3 bg-blue-600 hover:bg-blue-700 text-white font-semibold rounded-xl shadow-md shadow-blue-600/20 transition-colors disabled:opacity-50 cursor-pointer"
          >
            {isSubmitting ? 'Đang xác thực...' : 'Đăng nhập'}
          </button>
        </form>

        {showDemoAccounts && (
          <div className="mt-6 pt-5 border-t border-slate-200 space-y-2.5">
            <div className="flex items-center justify-center gap-1.5 text-xs font-semibold text-slate-500">
              <ShieldCheck className="w-4 h-4 text-blue-600" aria-hidden="true" />
              <span>Tài khoản mẫu (Seed Data)</span>
            </div>
            <div className="grid grid-cols-2 gap-2 text-xs">
              <button
                type="button"
                onClick={() => fillDemo('admin@attendance.com', 'Admin123!')}
                className="px-3 py-2 rounded-lg border border-slate-200 bg-slate-50 hover:bg-blue-50 hover:border-blue-200 text-slate-700 font-medium transition-colors cursor-pointer text-left"
              >
                <div className="font-bold text-slate-900">Admin</div>
                <div className="truncate text-[11px] text-slate-500">admin@attendance.com</div>
              </button>
              <button
                type="button"
                onClick={() => fillDemo('director@attendance.com', 'Director123!')}
                className="px-3 py-2 rounded-lg border border-slate-200 bg-slate-50 hover:bg-blue-50 hover:border-blue-200 text-slate-700 font-medium transition-colors cursor-pointer text-left"
              >
                <div className="font-bold text-slate-900">Director</div>
                <div className="truncate text-[11px] text-slate-500">director@attendance.com</div>
              </button>
              <button
                type="button"
                onClick={() => fillDemo('hr@attendance.com', 'Hr123456!')}
                className="px-3 py-2 rounded-lg border border-slate-200 bg-slate-50 hover:bg-blue-50 hover:border-blue-200 text-slate-700 font-medium transition-colors cursor-pointer text-left"
              >
                <div className="font-bold text-slate-900">HR</div>
                <div className="truncate text-[11px] text-slate-500">hr@attendance.com</div>
              </button>
              <button
                type="button"
                onClick={() => fillDemo('manager.it@attendance.com', 'Manager123!')}
                className="px-3 py-2 rounded-lg border border-slate-200 bg-slate-50 hover:bg-blue-50 hover:border-blue-200 text-slate-700 font-medium transition-colors cursor-pointer text-left"
              >
                <div className="font-bold text-slate-900">Manager</div>
                <div className="truncate text-[11px] text-slate-500">manager.it@attendance.com</div>
              </button>
              <button
                type="button"
                onClick={() => fillDemo('dev.backend@attendance.com', 'Employee123!')}
                className="col-span-2 px-3 py-2 rounded-lg border border-slate-200 bg-slate-50 hover:bg-blue-50 hover:border-blue-200 text-slate-700 font-medium transition-colors cursor-pointer text-left"
              >
                <div className="font-bold text-slate-900">Employee (Developer)</div>
                <div className="truncate text-[11px] text-slate-500">dev.backend@attendance.com</div>
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

export default function LoginPage() {
  return (
    <Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-slate-100 text-sm text-slate-600">
          Đang tải trang đăng nhập...
        </div>
      }
    >
      <LoginFormContent />
    </Suspense>
  );
}
