'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  CreateDeveloperDto,
  CreateManagerDto,
  CreateQADto,
  EmployeeDto,
  EmployeeQueryParameters,
  ExcelImportResultDto,
  PagedResult,
  PromoteEmployeeDto,
  UpdateEmployeeDto,
  UpdateEmployeeStatusDto,
} from '@/types';

export function usePagedEmployees(params: EmployeeQueryParameters = {}, enabled = true) {
  return useQuery<PagedResult<EmployeeDto>>({
    queryKey: ['employees', 'paged', params],
    enabled,
    queryFn: async () => {
      const cleanParams: Record<string, string | number | boolean> = {
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 20,
      };
      if (params.search) cleanParams.search = params.search;
      if (params.department) cleanParams.department = params.department;
      if (params.departmentId) cleanParams.departmentId = params.departmentId;
      if (params.positionId) cleanParams.positionId = params.positionId;
      if (params.band) cleanParams.band = params.band;
      if (params.employmentStatus) cleanParams.employmentStatus = params.employmentStatus;
      if (params.isActive !== undefined) cleanParams.isActive = params.isActive;
      if (params.employeeType) cleanParams.employeeType = params.employeeType;
      if (params.sortBy) cleanParams.sortBy = params.sortBy;
      if (params.sortOrder) cleanParams.sortOrder = params.sortOrder;

      const res = await apiClient.get<ApiResponse<PagedResult<EmployeeDto>>>('/employee', {
        params: cleanParams,
      });
      return res.data.data;
    },
  });
}

export function useAllEmployees(enabled = true) {
  return useQuery<EmployeeDto[]>({
    queryKey: ['employees', 'all-list'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<PagedResult<EmployeeDto>>>('/employee', {
        params: { page: 1, pageSize: 100 },
      });
      return res.data.data.items;
    },
  });
}

export function useEmployeeById(id?: number | null, enabled = true) {
  return useQuery<EmployeeDto>({
    queryKey: ['employees', 'detail', id],
    enabled: enabled && Boolean(id),
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<EmployeeDto>>(`/employee/${id}`);
      return res.data.data;
    },
  });
}

export function useEmployeeMutations() {
  const queryClient = useQueryClient();

  const createDeveloperMutation = useMutation({
    mutationFn: async (dto: CreateDeveloperDto) => {
      const res = await apiClient.post<ApiResponse<EmployeeDto>>('/employee/developer', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const createQAMutation = useMutation({
    mutationFn: async (dto: CreateQADto) => {
      const res = await apiClient.post<ApiResponse<EmployeeDto>>('/employee/qa', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const createManagerMutation = useMutation({
    mutationFn: async (dto: CreateManagerDto) => {
      const res = await apiClient.post<ApiResponse<EmployeeDto>>('/employee/manager', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const updateEmployeeMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateEmployeeDto }) => {
      await apiClient.put(`/employee/${id}`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const promoteMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: PromoteEmployeeDto }) => {
      await apiClient.put(`/employee/${id}/promote`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const updateStatusMutation = useMutation({
    mutationFn: async ({ id, dto }: { id: number; dto: UpdateEmployeeStatusDto }) => {
      await apiClient.put(`/employee/${id}/status`, dto);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const deleteEmployeeMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/employee/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  const importExcelMutation = useMutation({
    mutationFn: async ({ file, dryRun }: { file: File; dryRun: boolean }) => {
      const formData = new FormData();
      formData.append('file', file);
      const res = await apiClient.post<ApiResponse<ExcelImportResultDto>>(
        `/employee/import-excel?dryRun=${dryRun}`,
        formData,
        {
          headers: { 'Content-Type': 'multipart/form-data' },
        }
      );
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
    },
  });

  return {
    createDeveloperMutation,
    createQAMutation,
    createManagerMutation,
    updateEmployeeMutation,
    promoteMutation,
    updateStatusMutation,
    deleteEmployeeMutation,
    importExcelMutation,
  };
}

export function useEmployees(enabled = true) {
  const employeesQuery = useAllEmployees(enabled);
  const mutations = useEmployeeMutations();
  return {
    employeesQuery,
    ...mutations,
  };
}
