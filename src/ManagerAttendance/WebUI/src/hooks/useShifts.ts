'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  CreateEmployeeScheduleDto,
  CreateWorkShiftDto,
  EmployeeScheduleDto,
  UpdateWorkShiftDto,
  WorkShiftDto,
} from '@/types';

export function useWorkShifts(includeInactive = false, enabled = true) {
  return useQuery<WorkShiftDto[]>({
    queryKey: ['workshifts', includeInactive],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<WorkShiftDto[]>>('/workshifts', {
        params: { includeInactive },
      });
      return res.data.data;
    },
  });
}

export function useEmployeeSchedules(employeeId?: number | null, enabled = true) {
  return useQuery<EmployeeScheduleDto[]>({
    queryKey: ['workshifts', 'schedules', employeeId],
    enabled: enabled && Boolean(employeeId),
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<EmployeeScheduleDto[]>>(
        `/workshifts/schedules/employee/${employeeId}`
      );
      return res.data.data;
    },
  });
}

export function useShiftMutations() {
  const queryClient = useQueryClient();

  const createShiftMutation = useMutation({
    mutationFn: async (dto: CreateWorkShiftDto) => {
      const res = await apiClient.post<ApiResponse<WorkShiftDto>>('/workshifts', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['workshifts'] });
    },
  });

  const updateShiftMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateWorkShiftDto }) => {
      await apiClient.put(`/workshifts/${id}`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['workshifts'] });
    },
  });

  const deleteShiftMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/workshifts/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['workshifts'] });
    },
  });

  const assignScheduleMutation = useMutation({
    mutationFn: async (dto: CreateEmployeeScheduleDto) => {
      const res = await apiClient.post<ApiResponse<EmployeeScheduleDto>>('/workshifts/schedules', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['workshifts', 'schedules'] });
    },
  });

  const deleteScheduleMutation = useMutation({
    mutationFn: async (scheduleId: number) => {
      await apiClient.delete(`/workshifts/schedules/${scheduleId}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['workshifts', 'schedules'] });
    },
  });

  return {
    createShiftMutation,
    updateShiftMutation,
    deleteShiftMutation,
    assignScheduleMutation,
    deleteScheduleMutation,
  };
}
