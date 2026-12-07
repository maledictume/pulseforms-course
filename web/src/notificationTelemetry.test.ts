import { describe, expect, it, vi } from 'vitest';
import { acknowledgeNotification, notificationHeaders } from './notificationTelemetry';
describe('SignalR context propagation', () => {
  it('preserves valid context and drops invalid trace/correlation headers', () => {
    const traceParent = '00-' + 'a'.repeat(32) + '-' + 'b'.repeat(16) + '-01';
    expect(notificationHeaders({ id: 'notice', traceParent, correlationId: 'course-request-1' })).toEqual({ traceparent: traceParent, 'X-Correlation-ID': 'course-request-1' });
    expect(notificationHeaders({ id: 'notice', traceParent: '00-' + '0'.repeat(32) + '-' + 'b'.repeat(16) + '-01', correlationId: 'bad\r\nvalue' })).toEqual({});
  });
  it('sends an authenticated receipt with the received parent context', async () => {
    const fetch = vi.fn().mockResolvedValue({ status: 204 }); vi.stubGlobal('fetch', fetch);
    try { await acknowledgeNotification({ id: 'notice', correlationId: 'request-1' }); expect(fetch).toHaveBeenCalledWith('/realtime/inbox/notice/received', expect.objectContaining({ method: 'POST', credentials: 'same-origin', headers: { 'X-Correlation-ID': 'request-1' } })); }
    finally { vi.unstubAllGlobals(); }
  });
});
