'use client';

import { useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { getHubBaseUrl, isManagementRole } from '@/lib/auth-storage';
import { useAuth } from '@/hooks/useAuth';
import { useToast } from '@/providers/ToastProvider';
import type { AttendanceRecordDto, NotificationDto } from '@/types';

export type SignalRConnectionStatus = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

async function fetchSignalRToken(): Promise<string> {
  try {
    const res = await fetch('/api/session/hub-token', {
      method: 'GET',
      credentials: 'include',
      cache: 'no-store',
    });
    if (!res.ok) return '';
    const data = (await res.json()) as { token?: string | null };
    return data.token || '';
  } catch {
    return '';
  }
}

export function useSignalR() {
  const { isAuthenticated, user } = useAuth();
  const queryClient = useQueryClient();
  const toast = useToast();
  const [status, setStatus] = useState<SignalRConnectionStatus>('disconnected');

  useEffect(() => {
    if (!isAuthenticated || typeof window === 'undefined') {
      return;
    }

    let disposed = false;
    const hubUrl = `${getHubBaseUrl()}/hubs/notifications`;

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: () => fetchSignalRToken(),
      })
      .withAutomaticReconnect([0, 2000, 5000, 15000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.on('ReceiveNotification', (notification: NotificationDto) => {
      toast.info(notification.title, notification.message);
      queryClient.invalidateQueries({ queryKey: ['notifications'] });
      queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });

      if (notification.relatedEntity === 'LeaveRequest') {
        queryClient.invalidateQueries({ queryKey: ['leave'] });
      } else if (notification.relatedEntity === 'OvertimeRequest') {
        queryClient.invalidateQueries({ queryKey: ['overtime'] });
      } else if (notification.relatedEntity === 'AttendanceRecord') {
        queryClient.invalidateQueries({ queryKey: ['attendance'] });
      } else if (notification.relatedEntity === 'AttendanceCorrectionRequest') {
        queryClient.invalidateQueries({ queryKey: ['attendance-corrections'] });
        queryClient.invalidateQueries({ queryKey: ['my-attendance-corrections'] });
        queryClient.invalidateQueries({ queryKey: ['attendance'] });
      }
    });

    connection.on('EmployeeCheckedIn', (record: AttendanceRecordDto) => {
      if (isManagementRole(user?.role)) {
        const timeStr = new Date(record.arrivalTime).toLocaleTimeString('vi-VN', {
          hour: '2-digit',
          minute: '2-digit',
        });
        toast.success(
          `${record.employeeName} vừa Check-In`,
          `Lúc ${timeStr} • Trạng thái: ${record.status}`
        );
        queryClient.invalidateQueries({ queryKey: ['reports', 'dashboard'] });
        queryClient.invalidateQueries({ queryKey: ['attendance'] });
      }
    });

    connection.onreconnecting(() => {
      if (!disposed) setStatus('reconnecting');
    });

    connection.onreconnected(() => {
      if (!disposed) {
        setStatus('connected');
        queryClient.invalidateQueries({ queryKey: ['notifications'] });
      }
    });

    connection.onclose(() => {
      if (!disposed) setStatus('disconnected');
    });

    void (async () => {
      await Promise.resolve();
      if (disposed) return;
      setStatus('connecting');
      try {
        await connection.start();
        if (!disposed) {
          setStatus('connected');
        }
      } catch {
        if (!disposed) {
          setStatus('disconnected');
        }
      }
    })();

    return () => {
      disposed = true;
      void connection.stop().catch(() => undefined);
    };
  }, [isAuthenticated, user?.role, queryClient, toast]);

  return { status: isAuthenticated ? status : 'disconnected' };
}
