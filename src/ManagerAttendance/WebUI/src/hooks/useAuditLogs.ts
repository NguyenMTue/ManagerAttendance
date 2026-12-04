'use client';

import { useQuery } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type { ApiResponse, AuditLogDto, AuditLogQueryParameters, PagedResult } from '@/types';

export function useAuditLogs(params: AuditLogQueryParameters = {}, enabled = true) {
  return useQuery<PagedResult<AuditLogDto>>({
    queryKey: ['audit-logs', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number> = {
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 20,
      };
      if (params.entityName) cleanParams.entityName = params.entityName;
      if (params.action) cleanParams.action = params.action;
      if (params.userEmail) cleanParams.userEmail = params.userEmail;
      if (params.search) cleanParams.search = params.search;
      if (params.fromDate) cleanParams.fromDate = params.fromDate;
      if (params.toDate) cleanParams.toDate = params.toDate;

      const res = await apiClient.get<ApiResponse<PagedResult<AuditLogDto>>>('/audit-logs', {
        params: cleanParams,
      });
      return res.data.data;
    },
  });
}
