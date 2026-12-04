'use client';

import { useCallback, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type { ApiResponse, DashboardKpiDto, MonthlyTimesheetReportDto } from '@/types';

export type ExportFormat = 'excel' | 'csv' | 'pdf';

export function useDashboardKpi(date?: string, departmentId?: number, enabled = true) {
  return useQuery<DashboardKpiDto>({
    queryKey: ['reports', 'dashboard', date ?? 'today', departmentId ?? 'all'],
    enabled,
    queryFn: async () => {
      const params: Record<string, string | number> = {};
      if (date) params.date = date;
      if (departmentId) params.departmentId = departmentId;

      const res = await apiClient.get<ApiResponse<DashboardKpiDto>>('/reports/dashboard', { params });
      return res.data.data;
    },
  });
}

export function useMonthlyTimesheet(
  year: number,
  month: number,
  departmentId?: number,
  employeeId?: number,
  enabled = true
) {
  return useQuery<MonthlyTimesheetReportDto>({
    queryKey: ['reports', 'monthly-timesheet', year, month, departmentId ?? 'all', employeeId ?? 'all'],
    enabled,
    queryFn: async () => {
      const params: Record<string, number> = { year, month };
      if (departmentId) params.departmentId = departmentId;
      if (employeeId) params.employeeId = employeeId;

      const res = await apiClient.get<ApiResponse<MonthlyTimesheetReportDto>>('/reports/monthly-timesheet', {
        params,
      });
      return res.data.data;
    },
  });
}

function parseFilenameFromHeader(headerValue?: string): string | null {
  if (!headerValue) return null;
  const utf8Match = /filename\*=UTF-8''([^;]+)/i.exec(headerValue);
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1]);
    } catch {
      return utf8Match[1];
    }
  }
  const normalMatch = /filename="?([^";]+)"?/i.exec(headerValue);
  return normalMatch?.[1] ?? null;
}

export function useReportExport() {
  const [exportingFormat, setExportingFormat] = useState<ExportFormat | null>(null);

  const exportTimesheet = useCallback(
    async (
      format: ExportFormat,
      year: number,
      month: number,
      departmentId?: number,
      employeeId?: number
    ): Promise<string> => {
      setExportingFormat(format);
      try {
        const params: Record<string, number> = { year, month };
        if (departmentId) params.departmentId = departmentId;
        if (employeeId) params.employeeId = employeeId;

        const response = await apiClient.get<Blob>(`/reports/export/${format}`, {
          params,
          responseType: 'blob',
        });

        const ext = format === 'excel' ? 'xlsx' : format;
        const fallbackName = `timesheet_${year}_${String(month).padStart(2, '0')}.${ext}`;
        const contentDisposition = response.headers['content-disposition'] as string | undefined;
        const fileName = parseFilenameFromHeader(contentDisposition) || fallbackName;

        const blobUrl = window.URL.createObjectURL(response.data);
        const anchor = document.createElement('a');
        anchor.href = blobUrl;
        anchor.download = fileName;
        document.body.appendChild(anchor);
        anchor.click();
        anchor.remove();
        window.URL.revokeObjectURL(blobUrl);

        return fileName;
      } finally {
        setExportingFormat(null);
      }
    },
    []
  );

  return {
    exportingFormat,
    exportTimesheet,
  };
}
