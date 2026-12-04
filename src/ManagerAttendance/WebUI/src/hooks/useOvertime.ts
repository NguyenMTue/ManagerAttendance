'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  CreateOvertimeRequestDto,
  OvertimeQueryParameters,
  OvertimeRequestDto,
  PagedResult,
  ReviewRequestDto,
} from '@/types';

export function useMyOvertimeRequests(enabled = true) {
  return useQuery<OvertimeRequestDto[]>({
    queryKey: ['overtime', 'my-requests'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<OvertimeRequestDto[]>>('/overtime/my-requests');
      return res.data.data;
    },
  });
}

export function usePagedOvertimeRequests(params: OvertimeQueryParameters = {}, enabled = true) {
  return useQuery<PagedResult<OvertimeRequestDto>>({
    queryKey: ['overtime', 'paged', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number> = {
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 20,
      };
      if (params.employeeId) cleanParams.employeeId = params.employeeId;
      if (params.status) cleanParams.status = params.status;
      if (params.fromDate) cleanParams.fromDate = params.fromDate;
      if (params.toDate) cleanParams.toDate = params.toDate;

      const res = await apiClient.get<ApiResponse<PagedResult<OvertimeRequestDto>>>('/overtime', {
        params: cleanParams,
      });
      return res.data.data;
    },
  });
}

export function useOvertimeMutations() {
  const queryClient = useQueryClient();

  const createOvertimeMutation = useMutation({
    mutationFn: async (dto: CreateOvertimeRequestDto) => {
      const res = await apiClient.post<ApiResponse<OvertimeRequestDto>>('/overtime', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['overtime'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const approveOvertimeMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<OvertimeRequestDto>>(`/overtime/${id}/approve`, dto ?? {});
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['overtime'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const rejectOvertimeMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<OvertimeRequestDto>>(`/overtime/${id}/reject`, dto ?? {});
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['overtime'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const cancelOvertimeMutation = useMutation({
    mutationFn: async (id: number) => {
      const res = await apiClient.put<ApiResponse<OvertimeRequestDto>>(`/overtime/${id}/cancel`);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['overtime'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  return {
    createOvertimeMutation,
    approveOvertimeMutation,
    rejectOvertimeMutation,
    cancelOvertimeMutation,
  };
}
