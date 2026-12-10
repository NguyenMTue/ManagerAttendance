'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  CreateLeaveRequestDto,
  CreateLeaveTypeDto,
  LeaveBalanceDto,
  LeaveRequestDto,
  LeaveRequestQueryParameters,
  LeaveRolloverRequestDto,
  LeaveRolloverResultDto,
  LeaveTypeDto,
  PagedResult,
  ReviewRequestDto,
  UpsertLeaveBalanceDto,
} from '@/types';

export function useLeaveTypes(includeInactive = false, enabled = true) {
  return useQuery<LeaveTypeDto[]>({
    queryKey: ['leave', 'types', includeInactive],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<LeaveTypeDto[]>>('/leave/types', {
        params: { includeInactive },
      });
      return res.data.data;
    },
  });
}

export function useMyLeaveBalances(year?: number, enabled = true) {
  return useQuery<LeaveBalanceDto[]>({
    queryKey: ['leave', 'my-balances', year],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<LeaveBalanceDto[]>>('/leave/my-balances', {
        params: year ? { year } : undefined,
      });
      return res.data.data;
    },
  });
}

export function useEmployeeLeaveBalances(employeeId?: number | null, year?: number, enabled = true) {
  return useQuery<LeaveBalanceDto[]>({
    queryKey: ['leave', 'balances', employeeId, year],
    enabled: enabled && Boolean(employeeId),
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<LeaveBalanceDto[]>>(`/leave/balances/${employeeId}`, {
        params: year ? { year } : undefined,
      });
      return res.data.data;
    },
  });
}

export function useMyLeaveRequests(enabled = true) {
  return useQuery<LeaveRequestDto[]>({
    queryKey: ['leave', 'my-requests'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<LeaveRequestDto[]>>('/leave/my-requests');
      return res.data.data;
    },
  });
}

export function usePagedLeaveRequests(params: LeaveRequestQueryParameters = {}, enabled = true) {
  return useQuery<PagedResult<LeaveRequestDto>>({
    queryKey: ['leave', 'requests', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number> = {
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 20,
      };
      if (params.employeeId) cleanParams.employeeId = params.employeeId;
      if (params.status) cleanParams.status = params.status;
      if (params.leaveTypeId) cleanParams.leaveTypeId = params.leaveTypeId;
      if (params.fromDate) cleanParams.fromDate = params.fromDate;
      if (params.toDate) cleanParams.toDate = params.toDate;

      const res = await apiClient.get<ApiResponse<PagedResult<LeaveRequestDto>>>('/leave/requests', {
        params: cleanParams,
      });
      return res.data.data;
    },
  });
}

export function useLeaveMutations() {
  const queryClient = useQueryClient();

  const createLeaveTypeMutation = useMutation({
    mutationFn: async (dto: CreateLeaveTypeDto) => {
      const res = await apiClient.post<ApiResponse<LeaveTypeDto>>('/leave/types', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave', 'types'] });
    },
  });

  const upsertLeaveBalanceMutation = useMutation({
    mutationFn: async (dto: UpsertLeaveBalanceDto) => {
      const res = await apiClient.put<ApiResponse<LeaveBalanceDto>>('/leave/balances', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const createLeaveRequestMutation = useMutation({
    mutationFn: async (dto: CreateLeaveRequestDto) => {
      const res = await apiClient.post<ApiResponse<LeaveRequestDto>>('/leave/requests', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const approveLeaveRequestMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<LeaveRequestDto>>(`/leave/requests/${id}/approve`, dto ?? {});
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const rejectLeaveRequestMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<LeaveRequestDto>>(`/leave/requests/${id}/reject`, dto ?? {});
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const cancelLeaveRequestMutation = useMutation({
    mutationFn: async (id: number) => {
      const res = await apiClient.put<ApiResponse<LeaveRequestDto>>(`/leave/requests/${id}/cancel`);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const rolloverLeaveBalancesMutation = useMutation({
    mutationFn: async (dto?: LeaveRolloverRequestDto) => {
      const res = await apiClient.post<ApiResponse<LeaveRolloverResultDto>>('/leave/rollover', dto ?? {});
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['leave'] });
      queryClient.invalidateQueries({ queryKey: ['leave-balances'] });
      queryClient.invalidateQueries({ queryKey: ['my-leave-balances'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-kpi'] });
    },
  });

  return {
    createLeaveTypeMutation,
    upsertLeaveBalanceMutation,
    createLeaveRequestMutation,
    approveLeaveRequestMutation,
    rejectLeaveRequestMutation,
    cancelLeaveRequestMutation,
    rolloverLeaveBalancesMutation,
  };
}

export function useRolloverLeaveBalances() {
  return useLeaveMutations().rolloverLeaveBalancesMutation;
}
