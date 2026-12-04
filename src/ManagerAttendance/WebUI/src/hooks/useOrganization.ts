'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  CreateDepartmentDto,
  CreatePositionDto,
  DepartmentDto,
  PositionDto,
  UpdateDepartmentDto,
  UpdatePositionDto,
} from '@/types';

export function useDepartments(includeInactive = false, enabled = true) {
  return useQuery<DepartmentDto[]>({
    queryKey: ['departments', includeInactive],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<DepartmentDto[]>>('/departments', {
        params: { includeInactive },
      });
      return res.data.data;
    },
  });
}

export function useDepartmentMutations() {
  const queryClient = useQueryClient();

  const createDepartmentMutation = useMutation({
    mutationFn: async (dto: CreateDepartmentDto) => {
      const res = await apiClient.post<ApiResponse<DepartmentDto>>('/departments', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['departments'] });
    },
  });

  const updateDepartmentMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateDepartmentDto }) => {
      await apiClient.put(`/departments/${id}`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['departments'] });
    },
  });

  const deleteDepartmentMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/departments/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['departments'] });
    },
  });

  return {
    createDepartmentMutation,
    updateDepartmentMutation,
    deleteDepartmentMutation,
  };
}

export function usePositions(includeInactive = false, enabled = true) {
  return useQuery<PositionDto[]>({
    queryKey: ['positions', includeInactive],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<PositionDto[]>>('/positions', {
        params: { includeInactive },
      });
      return res.data.data;
    },
  });
}

export function usePositionMutations() {
  const queryClient = useQueryClient();

  const createPositionMutation = useMutation({
    mutationFn: async (dto: CreatePositionDto) => {
      const res = await apiClient.post<ApiResponse<PositionDto>>('/positions', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['positions'] });
    },
  });

  const updatePositionMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdatePositionDto }) => {
      await apiClient.put(`/positions/${id}`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['positions'] });
    },
  });

  const deletePositionMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/positions/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['positions'] });
    },
  });

  return {
    createPositionMutation,
    updatePositionMutation,
    deletePositionMutation,
  };
}
