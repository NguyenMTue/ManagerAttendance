'use client';

import { useMemo, useState } from 'react';
import { Building2, Pencil, Plus, Search, Trash2, Users } from 'lucide-react';
import { useAuth } from '@/hooks/useAuth';
import { useDepartmentMutations, useDepartments } from '@/hooks/useOrganization';
import { useAllEmployees } from '@/hooks/useEmployees';
import { getErrorMessage, isAdminOrHR, isAdminRole } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import { Modal } from '@/components/ui/Modal';
import { ConfirmDialog } from '@/components/ui/ConfirmDialog';
import { EmptyState } from '@/components/ui/EmptyState';
import { LoadingState } from '@/components/ui/LoadingState';
import type { DepartmentDto } from '@/types';

export default function DepartmentsPage() {
  const { user } = useAuth();
  const toast = useToast();
  const canEdit = isAdminOrHR(user?.role);
  const isAdmin = isAdminRole(user?.role);

  const [includeInactive, setIncludeInactive] = useState(false);
  const [search, setSearch] = useState('');
  const [modalOpen, setModalOpen] = useState(false);
  const [editing, setEditing] = useState<DepartmentDto | null>(null);
  const [deleting, setDeleting] = useState<DepartmentDto | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [managerId, setManagerId] = useState('');
  const [isActive, setIsActive] = useState(true);

  const departmentsQuery = useDepartments(includeInactive, true);
  const employeesQuery = useAllEmployees(canEdit);
  const { createDepartmentMutation, updateDepartmentMutation, deleteDepartmentMutation } =
    useDepartmentMutations();

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return (departmentsQuery.data ?? []).filter(
      (d) =>
        !q ||
        d.code.toLowerCase().includes(q) ||
        d.name.toLowerCase().includes(q) ||
        (d.managerName?.toLowerCase().includes(q) ?? false)
    );
  }, [departmentsQuery.data, search]);

  const openCreate = () => {
    setEditing(null);
    setCode('');
    setName('');
    setDescription('');
    setManagerId('');
    setIsActive(true);
    setModalOpen(true);
  };

  const openEdit = (dept: DepartmentDto) => {
    setEditing(dept);
    setCode(dept.code);
    setName(dept.name);
    setDescription(dept.description || '');
    setManagerId(dept.managerId ? String(dept.managerId) : '');
    setIsActive(dept.isActive);
    setModalOpen(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      if (editing) {
        await updateDepartmentMutation.mutateAsync({
          id: editing.id,
          dto: {
            name: name.trim(),
            description: description.trim() || undefined,
            managerId: managerId ? Number(managerId) : null,
            isActive,
          },
        });
        toast.success('Cập nhật thành công', `Đã cập nhật phòng ban ${name}.`);
      } else {
        await createDepartmentMutation.mutateAsync({
          code: code.trim().toUpperCase(),
          name: name.trim(),
          description: description.trim() || undefined,
          managerId: managerId ? Number(managerId) : null,
        });
        toast.success('Tạo phòng ban thành công', `Phòng ban ${name} đã sẵn sàng.`);
      }
      setModalOpen(false);
    } catch (err) {
      toast.error('Lưu phòng ban thất bại', getErrorMessage(err));
    }
  };

  const handleDelete = async () => {
    if (!deleting) return;
    try {
      await deleteDepartmentMutation.mutateAsync(deleting.id);
      toast.success('Đã xóa phòng ban', `Phòng ban ${deleting.name} đã bị xóa.`);
      setDeleting(null);
    } catch (err) {
      toast.error('Xóa phòng ban thất bại', getErrorMessage(err));
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Quản Lý Phòng Ban</h1>
          <p className="text-sm text-slate-500 mt-1">
            Cơ cấu tổ chức phòng ban và trưởng đơn vị phụ trách.
          </p>
        </div>

        {canEdit && (
          <button
            type="button"
            onClick={openCreate}
            className="px-4 py-2.5 bg-blue-600 hover:bg-blue-700 text-white text-sm font-semibold rounded-xl shadow-xs inline-flex items-center gap-2 cursor-pointer"
          >
            <Plus className="w-4 h-4" />
            <span>Thêm phòng ban</span>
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
            placeholder="Tìm theo mã, tên phòng ban hoặc trưởng phòng..."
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
          Hiển thị phòng ban đã ngừng hoạt động
        </label>
      </div>

      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        {departmentsQuery.isLoading ? (
          <LoadingState label="Đang tải danh sách phòng ban..." />
        ) : filtered.length === 0 ? (
          <EmptyState
            icon={<Building2 className="w-6 h-6" />}
            title="Chưa có phòng ban phù hợp"
            description="Không tìm thấy phòng ban khớp điều kiện."
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm text-slate-600">
              <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                <tr>
                  <th className="px-5 py-3.5">Mã</th>
                  <th className="px-5 py-3.5">Tên phòng ban</th>
                  <th className="px-5 py-3.5">Trưởng phòng</th>
                  <th className="px-5 py-3.5">Mô tả</th>
                  <th className="px-5 py-3.5">Trạng thái</th>
                  {canEdit && <th className="px-5 py-3.5 text-right">Thao tác</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200">
                {filtered.map((dept) => (
                  <tr key={dept.id} className="hover:bg-slate-50/80 transition-colors">
                    <td className="px-5 py-3.5 font-mono text-xs font-bold text-blue-700">{dept.code}</td>
                    <td className="px-5 py-3.5 font-semibold text-slate-900">{dept.name}</td>
                    <td className="px-5 py-3.5">
                      {dept.managerName ? (
                        <span className="inline-flex items-center gap-1.5 text-slate-800 font-medium">
                          <Users className="w-3.5 h-3.5 text-slate-400" />
                          {dept.managerName}
                        </span>
                      ) : (
                        <span className="text-slate-400 text-xs">Chưa chỉ định</span>
                      )}
                    </td>
                    <td className="px-5 py-3.5 text-xs text-slate-500 max-w-xs truncate">
                      {dept.description || '—'}
                    </td>
                    <td className="px-5 py-3.5">
                      <span
                        className={`inline-flex px-2.5 py-0.5 rounded-full text-xs font-semibold border ${
                          dept.isActive
                            ? 'bg-emerald-100 text-emerald-800 border-emerald-200'
                            : 'bg-slate-100 text-slate-600 border-slate-200'
                        }`}
                      >
                        {dept.isActive ? 'Hoạt động' : 'Ngừng'}
                      </span>
                    </td>
                    {canEdit && (
                      <td className="px-5 py-3.5 text-right space-x-1 whitespace-nowrap">
                        <button
                          type="button"
                          onClick={() => openEdit(dept)}
                          title="Chỉnh sửa"
                          className="p-1.5 text-slate-600 hover:text-blue-600 hover:bg-blue-50 rounded-lg cursor-pointer"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() => setDeleting(dept)}
                            title="Xóa phòng ban"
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
        title={editing ? 'Cập Nhật Phòng Ban' : 'Thêm Phòng Ban Mới'}
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Mã phòng ban *</label>
            <input
              type="text"
              required
              disabled={Boolean(editing)}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="VD: ENG, HR, FIN"
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm uppercase disabled:bg-slate-100"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Tên phòng ban *</label>
            <input
              type="text"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm"
            />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-700 mb-1">Trưởng phòng</label>
            <select
              value={managerId}
              onChange={(e) => setManagerId(e.target.value)}
              className="w-full p-2.5 border border-slate-300 rounded-xl text-sm bg-white"
            >
              <option value="">-- Chưa chỉ định --</option>
              {(employeesQuery.data ?? []).map((emp) => (
                <option key={emp.id} value={emp.id}>
                  {emp.firstName} {emp.lastName} ({emp.email})
                </option>
              ))}
            </select>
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
              Phòng ban đang hoạt động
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
              disabled={createDepartmentMutation.isPending || updateDepartmentMutation.isPending}
              className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-xl text-sm font-semibold cursor-pointer disabled:opacity-50"
            >
              {editing ? 'Lưu thay đổi' : 'Tạo phòng ban'}
            </button>
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        onConfirm={handleDelete}
        title="Xác nhận xóa phòng ban"
        description={
          deleting
            ? `Bạn có chắc chắn muốn xóa phòng ban "${deleting.name}" (${deleting.code})? Không thể xóa phòng ban đang có nhân viên hoạt động.`
            : ''
        }
        confirmLabel="Xóa phòng ban"
        isLoading={deleteDepartmentMutation.isPending}
      />
    </div>
  );
}
