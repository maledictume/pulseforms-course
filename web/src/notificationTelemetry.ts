export type NotificationContext = { id: string; traceParent?: string | null; correlationId?: string | null };

export function notificationHeaders(notification: NotificationContext): Record<string, string> {
  const headers: Record<string, string> = {};
  const parent = notification.traceParent;
  if (parent && /^00-[0-9a-f]{32}-[0-9a-f]{16}-0[01]$/.test(parent) && !parent.startsWith('00-' + '0'.repeat(32)) && parent.slice(36, 52) !== '0'.repeat(16)) headers.traceparent = parent;
  if (notification.correlationId && /^[a-zA-Z0-9-]{1,64}$/.test(notification.correlationId)) headers['X-Correlation-ID'] = notification.correlationId;
  return headers;
}

// The receipt's HTTP span continues the context received through SignalR.
export async function acknowledgeNotification(notification: NotificationContext): Promise<void> {
  await fetch(`/realtime/inbox/${encodeURIComponent(notification.id)}/received`, { method: 'POST', credentials: 'same-origin', headers: notificationHeaders(notification), keepalive: true });
}
