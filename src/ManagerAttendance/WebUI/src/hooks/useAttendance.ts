'use client';

import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import { ApiResponse, PagedResult, AttendanceRecordDto, CheckInDto, CheckOutDto } from '@/types';

export function useAttendance() {
  const queryClient = useQueryClient();

  const myHistoryQuery = useQuery<AttendanceRecordDto[]>({
    queryKey: ['attendance', 'my-history'],
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<AttendanceRecordDto[]>>('/attendance/my-history');
      return res.data.data;
    },
  });

  const allAttendanceQuery = useQuery<AttendanceRecordDto[]>({
    queryKey: ['attendance', 'all'],
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<PagedResult<AttendanceRecordDto>>>('/attendance?page=1&pageSize=100');
      return res.data.data.items;
    },
  });

  const checkInMutation = useMutation({
    mutationFn: async (dto: CheckInDto) => {
      const res = await apiClient.post<ApiResponse<AttendanceRecordDto>>('/attendance/check-in', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
    },
  });

  const checkOutMutation = useMutation({
    mutationFn: async (dto: CheckOutDto) => {
      const res = await apiClient.post<ApiResponse<AttendanceRecordDto>>('/attendance/check-out', dto);
      return res.data.data;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
    },
  });

  const deleteAttendanceMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.delete(`/attendance/${id}`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['attendance'] });
    },
  });

  return {
    myHistoryQuery,
    allAttendanceQuery,
    checkInMutation,
    checkOutMutation,
    deleteAttendanceMutation,
  };
}
