'use client';

import { useState } from 'react';
import { CalendarDays, Pencil, Plus, Repeat, Trash2 } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useHolidayMutations, useHolidays } from '@/hooks/useHolidays';
import { getErrorMessage, isAdminOrHR } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { HolidayDto } from '@/types';

export default function HolidaysPage() {
  const { user } = useAuth();
  const toast = useToast();
  const canEdit = isAdminOrHR(user?.role);

  const currentYear = new Date().getFullYear();
  const [selectedYear, setSelectedYear] = useState<number>(currentYear);
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<HolidayDto | null>(null);
  const [deleting, setDeleting] = useState<HolidayDto | null>(null);

  const [name, setName] = useState('');
  const [date, setDate] = useState(`${currentYear}-01-01`);
  const [isRecurringAnnually, setIsRecurringAnnually] = useState(true);
  const [description, setDescription] = useState('');

  const holidaysQuery = useHolidays(selectedYear, true);
  const { createHolidayMutation, updateHolidayMutation, deleteHolidayMutation } =
    useHolidayMutations();

  const openCreate = () => {
    setEditing(null);
    setName('');
    setDate(`${selectedYear}-01-01`);
    setIsRecurringAnnually(true);
    setDescription('');
    setModalOpen(true);
  };

  const openEdit = (item: HolidayDto) => {
    setEditing(item);
    setName(item.name);
    setDate(item.date);
    setIsRecurringAnnually(item.isRecurringAnnually);
    setDescription(item.description || '');
    setModalOpen(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (editing) {
        await updateHolidayMutation.mutateAsync({
          id: editing.id,
          dto: {
            name: name.trim(),
            date,
            isRecurringAnnually,
            description: description.trim() || undefined,
          },
        });
        toast.success('Cập nhật ngày lễ thành công', name);
      } else {
        await createHolidayMutation.mutateAsync({
          name: name.trim(),
          date,
          isRecurringAnnually,
          description: description.trim() || undefined,
        });
        toast.success('Thêm ngày lễ thành công', name);
      }
      setModalOpen(false);
    } catch (err) {
      toast.error('Lưu ngày lễ thất bại', getErrorMessage(err));
    }
  };

  const handleDelete = async () => {
    if (!deleting) return;
    try {
      await deleteHolidayMutation.mutateAsync(deleting.id);
      toast.success('Đã xóa ngày nghỉ lễ', deleting.name);
      setDeleting(null);
    } catch (err) {
      toast.error('Xóa ngày lễ thất bại', getErrorMessage(err));
    }
  };

  const holidays = holidaysQuery.data ?? [];
  const yearOptions = [currentYear - 1, currentYear, currentYear + 1, currentYear + 2];

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Lịch Ngày Nghỉ Lễ</h1>
          <p className="text-sm text-slate-500 mt-1">
            Danh sách ngày lễ được tự động miễn trừ đánh dấu vắng mặt (Absent) và trừ khỏi ngày nghỉ phép.
          </p>
        </div>

        <div className="flex items-center gap-3">
          <select
            aria-label="Chọn năm"
            value={selectedYear}
            onChange={(e) => setSelectedYear(Number(e.target.value))}
            className="px-3.5 py-2.5 bg-white border border-slate-300 rounded-xl text-sm font-semibold text-slate-700"
          >
            {yearOptions.map((y) => (
              <option key={y} value={y}>
                Năm {y}
              </option>
            ))}
          </select>

          {canEdit && (
            <button
              type="button"
              onClick={openCreate}
              className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer"
            >
              <Plus className="w-4 h-4" />
              <span>Thêm ngày lễ</span>
            </button>
          )}
        </div>
      </div>

      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {holidaysQuery.isLoading ? (
          <LoadingState label="Đang tải danh sách ngày lễ..." />
        ) : holidays.length === 0 ? (
          <EmptyState
            icon={<CalendarDays className="w-6 h-6" />}
            title={`Chưa có ngày lễ trong năm ${selectedYear}`}
            description="Admin hoặc HR có thể thêm các ngày lễ quốc gia hoặc ngày nghỉ công ty."
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-5 py-3.5">Ngày</th>
                  <th className="px-5 py-3.5">Tên ngày lễ</th>
                  <th className="px-5 py-3.5">Chu kỳ</th>
                  <th className="px-5 py-3.5">Mô tả</th>
                  {canEdit && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {holidays.map((item) => (
                  <tr key={item.id} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 font-mono text-xs font-bold text-slate-900 tabular-nums whitespace-nowrap">
                      {item.date}
                    </td>
                    <td className="px-5 py-3.5 font-semibold text-slate-900">{item.name}</td>
                    <td className="px-5 py-3.5">
                      {item.isRecurringAnnually ? (
                        <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-semibold bg-sky-100 text-sky-800 border border-sky-200">
                          <Repeat className="w-3 h-3" /> Hằng năm
                        </span>
                      ) : (
                        <span className="inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold bg-slate-100 text-slate-700 border border-slate-200">
                          Một lần
                        </span>
                      )}
                    </td>
                    <td className="px-5 py-3.5 text-xs text-slate-500 max-w-sm truncate">
                      {item.description || '—'}
                    </td>
                    {canEdit && (
                      <td className="px-5 py-3.5 text-right space-x-1 whitespace-nowrap">
                        <button
                          type="button"
                          onClick={() => openEdit(item)}
                          className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                        <button
                          type="button"
                          onClick={() => setDeleting(item)}
                          className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title={editing ? 'Cập Nhật Ngày Nghỉ Lễ' : 'Thêm Ngày Nghỉ Lễ'}
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Tên ngày lễ *</label>
            <input
              type="text"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="VD: Ngày Quốc Khánh 2/9"
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày *</label>
            <input
              type="date"
              required
              value={date}
              onChange={(e) => setDate(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
            <input
              type="checkbox"
              checked={isRecurringAnnually}
              onChange={(e) => setIsRecurringAnnually(e.target.checked)}
              className="w-4 h-4 text-blue-600"
            />
            Lặp lại hằng năm theo ngày/tháng dương lịch
          </label>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả</label>
            <textarea
              rows={2}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div className="flex justify-end gap-3 pt-3 border-t border-slate-200">
            <button
              type="button"
              onClick={() => setModalOpen(false)}
              className="px-4 py-2 border border-slate-300 rounded-xl text-sm text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Hủy
            </button>
            <button
              type="submit"
              disabled={createHolidayMutation.isPending || updateHolidayMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {editing ? 'Lưu thay đổi' : 'Thêm ngày lễ'}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        onConfirm={handleDelete}
        title="Xác nhận xóa ngày lễ"
        description={
          deleting ? `Bạn có chắc chắn muốn xóa ngày lễ "${deleting.name}" (${deleting.date})?` : ''
        }
        confirmLabel="Xóa"
        isLoading={deleteHolidayMutation.isPending}
      />
    </div>
  );
}
