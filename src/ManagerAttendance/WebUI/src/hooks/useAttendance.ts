'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  AbsenceEvaluationResultDto,
  ApiResponse,
  AttendanceQueryParameters,
  AttendanceRecordDto,
  CheckInDto,
  CheckOutDto,
  PagedResult,
  UpdateAttendanceDto,
} from '@/types';

export function useMyAttendanceHistory(enabled = true) {
  return useQuery<AttendanceRecordDto[]>({
    queryKey: ['attendance', 'my-history'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<AttendanceRecordDto[]>>('/attendance/my-history');
      return res.data.data;
    },
  });
}

export function usePagedAttendance(params: AttendanceQueryParameters, enabled = true) {
  return useQuery<PagedResult<AttendanceRecordDto>>({
    queryKey: ['attendance', 'paged', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number> = {
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 20,
      };
      if (params.search) cleanParams.search = params.search;
      if (params.employeeId) cleanParams.employeeId = params.employeeId;
      if (params.status) cleanParams.status = params.status;
      if (params.fromDate) cleanParams.fromDate = params.fromDate;
      if (params.toDate) cleanParams.toDate = params.toDate;
      if (params.sortBy) cleanParams.sortBy = params.sortBy;
      if (params.sortOrder) cleanParams.sortOrder = params.sortOrder;

      const res = await apiClient.get<ApiResponse<PagedResult<AttendanceRecordDto>>>('/attendance', {
        params: cleanParams,
      });
      return res.data.data;
    },
  });
}

export function useAttendanceMutations() {
  const queryClient = useQueryClient();

  const checkInMutation = useMutation({
    mutationFn: async (dto: CheckInDto) => {
      const res = await apiClient.post<ApiResponse<AttendanceRecordDto>>('/attendance/check-in', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const checkOutMutation = useMutation({
    mutationFn: async (dto: CheckOutDto) => {
      const res = await apiClient.post<ApiResponse<AttendanceRecordDto>>('/attendance/check-out', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const deleteAttendanceMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/attendance/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
    },
  });

  const evaluateAbsencesMutation = useMutation({
    mutationFn: async (date?: string) => {
      const res = await apiClient.post<ApiResponse<AbsenceEvaluationResultDto>>(
        '/attendance/evaluate-absences',
        null,
        { params: date ? { date } : undefined }
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports'] });
    },
  });

  const updateAttendanceMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateAttendanceDto }) => {
      const res = await apiClient.put<ApiResponse<AttendanceRecordDto>>(`/attendance/${id}`, dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
      queryClient.invalidateQueries({ queryKey: ['my-attendance'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-kpi'] });
    },
  });

  return {
    checkInMutation,
    checkOutMutation,
    updateAttendanceMutation,
    deleteAttendanceMutation,
    evaluateAbsencesMutation,
  };
}

export function useUpdateAttendance() {
  return useAttendanceMutations().updateAttendanceMutation;
}

export function useAttendance() {
  const myHistoryQuery = useMyAttendanceHistory();
  const mutations = useAttendanceMutations();
  return {
    myHistoryQuery,
    ...mutations,
  };
}
