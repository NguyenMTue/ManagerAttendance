'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type { ApiResponse, CreateHolidayDto, HolidayDto, UpdateHolidayDto } from '@/types';

export function useHolidays(year?: number, enabled = true) {
  return useQuery<HolidayDto[]>({
    queryKey: ['holidays', year ?? 'all'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<HolidayDto[]>>('/holidays', {
        params: year ? { year } : undefined,
      });
      return res.data.data;
    },
  });
}

export function useHolidayMutations() {
  const queryClient = useQueryClient();

  const createHolidayMutation = useMutation({
    mutationFn: async (dto: CreateHolidayDto) => {
      const res = await apiClient.post<ApiResponse<HolidayDto>>('/holidays', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['holidays'] });
    },
  });

  const updateHolidayMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateHolidayDto }) => {
      await apiClient.put(`/holidays/${id}`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['holidays'] });
    },
  });

  const deleteHolidayMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/holidays/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['holidays'] });
    },
  });

  return {
    createHolidayMutation,
    updateHolidayMutation,
    deleteHolidayMutation,
  };
}
