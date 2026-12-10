'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  AttendanceCorrectionQueryParameters,
  AttendanceCorrectionRequestDto,
  CreateAttendanceCorrectionDto,
  PagedResult,
  ReviewRequestDto,
} from '@/types';

export function useMyAttendanceCorrections(enabled = true) {
  return useQuery<AttendanceCorrectionRequestDto[]>({
    queryKey: ['my-attendance-corrections'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<AttendanceCorrectionRequestDto[]>>(
        '/attendance-corrections/my'
      );
      return res.data.data;
    },
  });
}

export function useAttendanceCorrections(
  params: AttendanceCorrectionQueryParameters = {},
  enabled = true
) {
  return useQuery<PagedResult<AttendanceCorrectionRequestDto>>({
    queryKey: ['attendance-corrections', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number> = {};
      if (params.page) cleanParams.page = params.page;
      if (params.pageSize) cleanParams.pageSize = params.pageSize;
      if (params.employeeId) cleanParams.employeeId = params.employeeId;
      if (params.status) cleanParams.status = params.status;
      if (params.correctionType) cleanParams.correctionType = params.correctionType;
      if (params.fromDate) cleanParams.fromDate = params.fromDate;
      if (params.toDate) cleanParams.toDate = params.toDate;

      const res = await apiClient.get<ApiResponse<PagedResult<AttendanceCorrectionRequestDto>>>(
        '/attendance-corrections',
        { params: cleanParams }
      );
      return res.data.data;
    },
  });
}

export function useCreateAttendanceCorrection() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (dto: CreateAttendanceCorrectionDto) => {
      const res = await apiClient.post<ApiResponse<AttendanceCorrectionRequestDto>>(
        '/attendance-corrections',
        dto
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['my-attendance-corrections'] });
      queryClient.invalidateQueries({ queryKey: ['attendance-corrections'] });
    },
  });
}

export function useApproveAttendanceCorrection() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<AttendanceCorrectionRequestDto>>(
        `/attendance-corrections/${id}/approve`,
        dto ?? {}
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance-corrections'] });
      queryClient.invalidateQueries({ queryKey: ['my-attendance-corrections'] });
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['my-attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-kpi'] });
    },
  });
}

export function useRejectAttendanceCorrection() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto?: ReviewRequestDto }) => {
      const res = await apiClient.put<ApiResponse<AttendanceCorrectionRequestDto>>(
        `/attendance-corrections/${id}/reject`,
        dto ?? {}
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance-corrections'] });
      queryClient.invalidateQueries({ queryKey: ['my-attendance-corrections'] });
    },
  });
}

export function useCancelAttendanceCorrection() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async (id: number) => {
      const res = await apiClient.put<ApiResponse<AttendanceCorrectionRequestDto>>(
        `/attendance-corrections/${id}/cancel`
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['my-attendance-corrections'] });
      queryClient.invalidateQueries({ queryKey: ['attendance-corrections'] });
    },
  });
}
