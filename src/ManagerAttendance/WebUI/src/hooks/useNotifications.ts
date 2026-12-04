'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import type {
  ApiResponse,
  NotificationDto,
  NotificationQueryParameters,
  PagedResult,
  UnreadNotificationCountDto,
} from '@/types';

export function useNotifications(params: NotificationQueryParameters = {}, enabled = true) {
  const queryClient = useQueryClient();

  const notificationsQuery = useQuery<PagedResult<NotificationDto>>({
    queryKey: ['notifications', 'my', params],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<PagedResult<NotificationDto>>>('/notifications/my', {
        params: {
          page: params.page ?? 1,
          pageSize: params.pageSize ?? 20,
          unreadOnly: params.unreadOnly ?? false,
        },
      });
      return res.data.data;
    },
  });

  const unreadCountQuery = useQuery<number>({
    queryKey: ['notifications', 'unread-count'],
    enabled,
    queryFn: async () => {
      const res = await apiClient.get<ApiResponse<UnreadNotificationCountDto>>('/notifications/unread-count');
      return res.data.data.unreadCount;
    },
  });

  const markAsReadMutation = useMutation({
    mutationFn: async (id: number) => {
      await apiClient.put(`/notifications/${id}/read`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['notifications'] });
    },
  });

  const markAllAsReadMutation = useMutation({
    mutationFn: async () => {
      await apiClient.put('/notifications/read-all');
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['notifications'] });
    },
  });

  return {
    notificationsQuery,
    unreadCountQuery,
    markAsReadMutation,
    markAllAsReadMutation,
  };
}
