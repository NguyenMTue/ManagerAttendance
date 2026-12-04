'use client';

import { useMemo, useState } from 'react';
import { Briefcase, Pencil, Plus, Search, Trash2 } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { usePositionMutations, usePositions } from '@/hooks/useOrganization';
import { getErrorMessage, isAdminOrHR, isAdminRole } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { PositionDto } from '@/types';

export default function PositionsPage() {
  const { user } = useAuth();
  const toast = useToast();
  const canEdit = isAdminOrHR(user?.role);
  const isAdmin = isAdminRole(user?.role);

  const [includeInactive, setIncludeInactive] = useState(false);
  const [search, setSearch] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<PositionDto | null>(null);
  const [deleting, setDeleting] = useState<PositionDto | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [level, setLevel] = useState(1);
  const [description, setDescription] = useState('');
  const [isActive, setIsActive] = useState(true);

  const positionsQuery = usePositions(includeInactive, true);
  const { createPositionMutation, updatePositionMutation, deletePositionMutation } =
    usePositionMutations();

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return (positionsQuery.data ?? []).filter(
      (p) => !q || p.code.toLowerCase().includes(q) || p.name.toLowerCase().includes(q)
    );
  }, [positionsQuery.data, search]);

  const openCreate = () => {
    setEditing(null);
    setCode('');
    setName('');
    setLevel(1);
    setDescription('');
    setIsActive(true);
    setModalOpen(true);
  };

  const openEdit = (pos: PositionDto) => {
    setEditing(pos);
    setCode(pos.code);
    setName(pos.name);
    setLevel(pos.level);
    setDescription(pos.description || '');
    setIsActive(pos.isActive);
    setModalOpen(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (editing) {
        await updatePositionMutation.mutateAsync({
          id: editing.id,
          dto: {
            name: name.trim(),
            level: Number(level),
            description: description.trim() || undefined,
            isActive,
          },
        });
        toast.success('Cập nhật thành công', `Đã cập nhật chức vụ ${name}.`);
      } else {
        await createPositionMutation.mutateAsync({
          code: code.trim().toUpperCase(),
          name: name.trim(),
          level: Number(level),
          description: description.trim() || undefined,
        });
        toast.success('Tạo chức vụ thành công', `Chức vụ ${name} đã được tạo.`);
      }
      setModalOpen(false);
    } catch (err) {
      toast.error('Lưu chức vụ thất bại', getErrorMessage(err));
    }
  };

  const handleDelete = async () => {
    if (!deleting) return;
    try {
      await deletePositionMutation.mutateAsync(deleting.id);
      toast.success('Đã xóa chức vụ', `Chức vụ ${deleting.name} đã bị xóa.`);
      setDeleting(null);
    } catch (err) {
      toast.error('Xóa chức vụ thất bại', getErrorMessage(err));
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Chức Vụ</h1>
          <p className="text-sm text-slate-500 mt-1">
            Danh mục chức danh, cấp bậc vị trí (Level 1–20) và mô tả công việc.
          </p>
        </div>

        {canEdit && (
          <button
            type="button"
            onClick={openCreate}
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer"
          >
            <Plus className="w-4 h-4" />
            <span>Thêm chức vụ</span>
          </button>
        )}
      </div>

      <div className="bg-white p-4 rounded-2xl border border-slate-200 shadow-xs flex flex-col sm:flex-row items-center justify-between gap-4">
        <div className="relative w-full sm:max-w-sm">
          <Search className="w-4.5 h-4.5 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Tìm theo mã hoặc tên chức vụ..."
            className="w-full pl-9 pr-3 py-2 border border-slate-300 rounded-xl text-sm focus:ring-2 focus:ring-blue-600 focus:outline-hidden"
          />
        </div>

        <label className="flex items-center gap-2 text-xs font-semibold text-slate-600 cursor-pointer">
          <input
            type="checkbox"
            checked={includeInactive}
            onChange={(e) => setIncludeInactive(e.target.checked)}
            className="w-4 h-4 text-blue-600"
          />
          Hiển thị chức vụ đã ngừng sử dụng
        </label>
      </div>

      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {positionsQuery.isLoading ? (
          <LoadingState label="Đang tải danh mục chức vụ..." />
        ) : filtered.length === 0 ? (
          <EmptyState
            icon={<Briefcase className="w-6 h-6" />}
            title="Chưa có chức vụ nào"
            description="Không tìm thấy chức vụ khớp điều kiện."
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-5 py-3.5">Mã</th>
                  <th className="px-5 py-3.5">Tên chức vụ</th>
                  <th className="px-5 py-3.5">Cấp bậc (Level)</th>
                  <th className="px-5 py-3.5">Mô tả</th>
                  <th className="px-5 py-3.5">Trạng thái</th>
                  {canEdit && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {filtered.map((pos) => (
                  <tr key={pos.id} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 font-mono text-xs font-bold text-blue-700">{pos.code}</td>
                    <td className="px-5 py-3.5 font-semibold text-slate-900">{pos.name}</td>
                    <td className="px-5 py-3.5">
                      <span className="px-2.5 py-0.5 bg-indigo-50 text-indigo-700 border border-indigo-200 rounded-md text-xs font-semibold tabular-nums">
                        Level {pos.level}
                      </span>
                    </td>
                    <td className="px-5 py-3.5 text-xs text-slate-500 max-w-sm truncate">
                      {pos.description || '—'}
                    </td>
                    <td className="px-5 py-3.5">
                      <span
                        className={`inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold border ${
                          pos.isActive
                            ? 'bg-emerald-100 text-emerald-800 border-emerald-200'
                            : 'bg-slate-100 text-slate-600 border-slate-200'
                        }`}
                      >
                        {pos.isActive ? 'Hoạt động' : 'Ngừng'}
                      </span>
                    </td>
                    {canEdit && (
                      <td className="px-5 py-3.5 text-right space-x-1 whitespace-nowrap">
                        <button
                          type="button"
                          onClick={() => openEdit(pos)}
                          title="Chỉnh sửa"
                          className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() => setDeleting(pos)}
                            title="Xóa chức vụ"
                            className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer"
                          >
                            <Trash2 className="w-4 h-4" />
                          </button>
                        )}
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
        title={editing ? 'Cập Nhật Chức Vụ' : 'Thêm Chức Vụ Mới'}
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Mã chức vụ *</label>
            <input
              type="text"
              required
              disabled={Boolean(editing)}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="VD: SWE-SR"
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm uppercase disabled:bg-slate-100"
            />
          </div>
          <div className="grid grid-cols-3 gap-3">
            <div className="col-span-2">
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên chức vụ *</label>
              <input
                type="text"
                required
                value={name}
                onChange={(e) => setName(e.target.value)}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Cấp (1–20) *</label>
              <input
                type="number"
                min={1}
                max={20}
                required
                value={level}
                onChange={(e) => setLevel(Number(e.target.value))}
                className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
              />
            </div>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả</label>
            <textarea
              rows={3}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          {editing && (
            <label className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                checked={isActive}
                onChange={(e) => setIsActive(e.target.checked)}
                className="w-4 h-4 text-blue-600"
              />
              Chức vụ đang hoạt động
            </label>
          )}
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
              disabled={createPositionMutation.isPending || updatePositionMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {editing ? 'Lưu thay đổi' : 'Tạo chức vụ'}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        onConfirm={handleDelete}
        title="Xác nhận xóa chức vụ"
        description={
          deleting
            ? `Bạn có chắc chắn muốn xóa chức vụ "${deleting.name}" (${deleting.code})?`
            : ''
        }
        confirmLabel="Xóa chức vụ"
        isLoading={deletePositionMutation.isPending}
      />
    </div>
  );
}
