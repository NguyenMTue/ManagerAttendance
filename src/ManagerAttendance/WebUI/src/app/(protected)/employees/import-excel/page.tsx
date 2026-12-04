'use client';

import { useState } from 'react';
import Link from 'next/link';
import {
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  FileCheck,
  FileSpreadsheet,
  Play,
  Save,
  Upload,
} from 'lucide-react';
import { useEmployeeMutations } from '@/hooks/useEmployees';
import { getErrorMessage } from '@/lib/auth-storage';
import { useToast } from '@/providers/ToastProvider';
import type { ExcelImportResultDto } from '@/types';

export default function ImportExcelPage() {
  const { importExcelMutation } = useEmployeeMutations();
  const toast = useToast();

  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [dryRunResult, setDryRunResult] = useState<ExcelImportResultDto | null>(null);
  const [activeTab, setActiveTab] = useState<'valid' | 'errors'>('valid');
  const [importSuccessMsg, setImportSuccessMsg] = useState<string | null>(null);
  const [isDragging, setIsDragging] = useState(false);

  const processFile = (file: File) => {
    const ext = file.name.split('.').pop()?.toLowerCase();
    if (ext === 'xlsx' || ext === 'xls') {
      setSelectedFile(file);
      setDryRunResult(null);
      setImportSuccessMsg(null);
    } else {
      toast.warning('Định dạng không hợp lệ', 'Vui lòng chỉ chọn file Excel (.xlsx hoặc .xls).');
    }
  };

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    if (e.target.files?.[0]) {
      processFile(e.target.files[0]);
    }
  };

  const handleDragOver = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDragging(true);
  };

  const handleDragLeave = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDragging(false);
  };

  const handleDrop = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    setIsDragging(false);
    if (e.dataTransfer.files?.[0]) {
      processFile(e.dataTransfer.files[0]);
    }
  };

  const handleDryRun = async () => {
    if (!selectedFile) return;
    setImportSuccessMsg(null);
    try {
      const result = await importExcelMutation.mutateAsync({ file: selectedFile, dryRun: true });
      setDryRunResult(result);
      setActiveTab(result.errorCount > 0 ? 'errors' : 'valid');
      toast.info('Đã hoàn tất kiểm tra Dry-Run', `Hợp lệ: ${result.successCount} • Lỗi: ${result.errorCount}`);
    } catch (err) {
      toast.error('Kiểm tra Dry-Run thất bại', getErrorMessage(err));
    }
  };

  const handleOfficialImport = async () => {
    if (!selectedFile) return;
    try {
      const result = await importExcelMutation.mutateAsync({ file: selectedFile, dryRun: false });
      const msg = `Đã thêm thành công ${result.successCount} nhân viên vào cơ sở dữ liệu!`;
      setImportSuccessMsg(msg);
      toast.success('Import thành công', msg);
      setSelectedFile(null);
      setDryRunResult(null);
    } catch (err) {
      toast.error('Import dữ liệu thất bại', getErrorMessage(err));
    }
  };

  return (
    <div className="space-y-8 max-w-6xl mx-auto">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Nhập Nhân Viên Từ Excel (.xlsx)</h1>
          <p className="text-sm text-slate-500 mt-1">
            Hỗ trợ kiểm tra dữ liệu (Dry-Run Preview) trước khi lưu hàng loạt trong Transaction.
          </p>
        </div>

        <Link
          href="/employees"
          className="px-4 py-2 border border-slate-300 bg-white hover:bg-slate-50 rounded-xl text-sm font-semibold text-slate-700 inline-flex items-center gap-2 self-start"
        >
          <ArrowLeft className="w-4 h-4" />
          Quay lại danh sách
        </Link>
      </div>

      {importSuccessMsg && (
        <div className="p-4 bg-emerald-50 border border-emerald-200 text-emerald-800 rounded-xl flex items-center gap-3">
          <CheckCircle2 className="w-5 h-5 text-emerald-600 shrink-0" />
          <span className="font-semibold text-sm">{importSuccessMsg}</span>
        </div>
      )}

      {/* Upload Zone */}
      <div
        onDragOver={handleDragOver}
        onDragLeave={handleDragLeave}
        onDrop={handleDrop}
        className={`p-10 rounded-2xl text-center transition-all border-2 border-dashed ${
          isDragging
            ? 'border-blue-500 bg-blue-50/70 shadow-lg'
            : selectedFile
            ? 'border-emerald-400 bg-emerald-50/30 shadow-xs'
            : 'border-slate-300 hover:border-blue-400 bg-white shadow-xs'
        }`}
      >
        <div
          className={`w-16 h-16 rounded-2xl flex items-center justify-center mx-auto mb-4 transition-colors ${
            isDragging
              ? 'bg-blue-600 text-white'
              : selectedFile
              ? 'bg-emerald-100 text-emerald-600'
              : 'bg-blue-50 text-blue-600'
          }`}
        >
          {selectedFile ? <FileCheck className="w-8 h-8" /> : <FileSpreadsheet className="w-8 h-8" />}
        </div>

        <h3 className="text-lg font-bold text-slate-900">
          {isDragging
            ? 'Thả file Excel vào đây...'
            : selectedFile
            ? `Đã chọn file: ${selectedFile.name}`
            : 'Kéo & Thả file Excel vào đây hoặc Chọn từ máy'}
        </h3>
        <p className="text-sm text-slate-500 mt-1 mb-6">
          {selectedFile
            ? `Dung lượng: ${(selectedFile.size / 1024).toFixed(1)} KB`
            : 'Định dạng chấp nhận: .xlsx, .xls'}
        </p>

        <div className="flex flex-col sm:flex-row items-center justify-center gap-4">
          <label className="px-6 py-3 bg-slate-100 hover:bg-slate-200 text-slate-700 font-semibold rounded-xl cursor-pointer transition-colors flex items-center gap-2 text-sm">
            <Upload className="w-4 h-4" />
            <span>{selectedFile ? 'Thay đổi file khác' : 'Duyệt file trên máy'}</span>
            <input type="file" accept=".xlsx, .xls" onChange={handleFileChange} className="hidden" />
          </label>

          {selectedFile && (
            <button
              type="button"
              onClick={handleDryRun}
              disabled={importExcelMutation.isPending}
              className="px-6 py-3 bg-blue-600 hover:bg-blue-700 text-white font-semibold rounded-xl shadow-sm transition-colors flex items-center gap-2 cursor-pointer disabled:opacity-50 text-sm"
            >
              <Play className="w-4 h-4" />
              <span>{importExcelMutation.isPending ? 'Đang kiểm tra...' : 'Kiểm tra Dry-Run'}</span>
            </button>
          )}
        </div>
      </div>

      {/* Dry-Run Preview */}
      {dryRunResult && (
        <div className="bg-white rounded-2xl border border-slate-200 shadow-sm p-6 space-y-6">
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div className="bg-slate-50 p-4 rounded-xl border border-slate-200">
              <div className="text-xs font-semibold text-slate-500 uppercase">Tổng số dòng</div>
              <div className="text-2xl font-bold text-slate-900 mt-1 tabular-nums">{dryRunResult.totalRows}</div>
            </div>

            <div className="bg-emerald-50 p-4 rounded-xl border border-emerald-200">
              <div className="text-xs font-semibold text-emerald-700 uppercase">Hợp lệ</div>
              <div className="text-2xl font-bold text-emerald-700 mt-1 tabular-nums">{dryRunResult.successCount}</div>
            </div>

            <div className="bg-amber-50 p-4 rounded-xl border border-amber-200">
              <div className="text-xs font-semibold text-amber-700 uppercase">Dòng lỗi</div>
              <div className="text-2xl font-bold text-amber-700 mt-1 tabular-nums">{dryRunResult.errorCount}</div>
            </div>
          </div>

          <div className="p-4 bg-blue-50 border border-blue-200 rounded-xl flex flex-col sm:flex-row items-center justify-between gap-4">
            <div className="text-sm text-blue-900">
              {dryRunResult.errorCount > 0 ? (
                <span>
                  Phát hiện <strong className="text-amber-700">{dryRunResult.errorCount} dòng lỗi</strong>. Bạn có muốn bỏ qua lỗi và lưu{' '}
                  <strong className="text-emerald-700">{dryRunResult.successCount} nhân viên hợp lệ</strong>?
                </span>
              ) : (
                <span>
                  Tất cả <strong className="text-emerald-700">{dryRunResult.successCount} dòng đều hợp lệ</strong>!
                </span>
              )}
            </div>

            <div className="flex items-center gap-3">
              <button
                type="button"
                onClick={() => setDryRunResult(null)}
                className="px-4 py-2 border border-slate-300 bg-white rounded-xl text-slate-700 text-sm font-medium hover:bg-slate-50 cursor-pointer"
              >
                Hủy
              </button>
              <button
                type="button"
                onClick={handleOfficialImport}
                disabled={importExcelMutation.isPending || dryRunResult.successCount === 0}
                className="px-5 py-2 bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold rounded-xl shadow-xs cursor-pointer disabled:opacity-50 inline-flex items-center gap-2"
              >
                <Save className="w-4 h-4" />
                <span>{importExcelMutation.isPending ? 'Đang lưu...' : 'Lưu vào Database'}</span>
              </button>
            </div>
          </div>

          <div>
            <div className="flex border-b border-slate-200 gap-2">
              <button
                type="button"
                onClick={() => setActiveTab('valid')}
                className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
                  activeTab === 'valid'
                    ? 'border-emerald-600 text-emerald-700'
                    : 'border-transparent text-slate-500 hover:text-slate-700'
                }`}
              >
                <CheckCircle2 className="w-4 h-4" />
                Nhân viên hợp lệ ({dryRunResult.importedEmployees.length})
              </button>

              <button
                type="button"
                onClick={() => setActiveTab('errors')}
                className={`px-4 py-3 text-sm font-semibold border-b-2 transition-colors cursor-pointer inline-flex items-center gap-2 ${
                  activeTab === 'errors'
                    ? 'border-amber-600 text-amber-700'
                    : 'border-transparent text-slate-500 hover:text-slate-700'
                }`}
              >
                <AlertCircle className="w-4 h-4" />
                Danh sách dòng lỗi ({dryRunResult.errors.length})
              </button>
            </div>

            <div className="pt-4">
              {activeTab === 'valid' ? (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-slate-50 text-slate-700 text-xs font-semibold uppercase border-b border-slate-200">
                      <tr>
                        <th className="px-4 py-3">Họ và Tên</th>
                        <th className="px-4 py-3">Email</th>
                        <th className="px-4 py-3">Loại NV</th>
                        <th className="px-4 py-3">Phòng ban</th>
                        <th className="px-4 py-3">Cấp bậc</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {dryRunResult.importedEmployees.map((emp, i) => (
                        <tr key={`${emp.email}-${i}`} className="hover:bg-slate-50">
                          <td className="px-4 py-3 font-semibold text-slate-900">
                            {emp.firstName} {emp.lastName}
                          </td>
                          <td className="px-4 py-3">{emp.email}</td>
                          <td className="px-4 py-3 font-medium text-blue-600">{emp.employeeType}</td>
                          <td className="px-4 py-3">{emp.department}</td>
                          <td className="px-4 py-3">{emp.band}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm text-slate-600">
                    <thead className="bg-amber-50 text-amber-900 text-xs font-semibold uppercase border-b border-amber-200">
                      <tr>
                        <th className="px-4 py-3">Dòng Excel</th>
                        <th className="px-4 py-3">Cột bị lỗi</th>
                        <th className="px-4 py-3">Chi tiết lỗi</th>
                        <th className="px-4 py-3">Dữ liệu nhập</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-200">
                      {dryRunResult.errors.map((err, i) => (
                        <tr key={`${err.rowIndex}-${err.fieldName}-${i}`} className="hover:bg-amber-50/40">
                          <td className="px-4 py-3 font-bold text-amber-800">
                            {err.rowIndex > 0 ? `Dòng ${err.rowIndex}` : 'Hệ thống'}
                          </td>
                          <td className="px-4 py-3 font-semibold text-slate-900">{err.fieldName}</td>
                          <td className="px-4 py-3 text-rose-600">{err.errorMessage}</td>
                          <td className="px-4 py-3 font-mono text-xs text-slate-500">{err.rawData || '—'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
