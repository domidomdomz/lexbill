import { isPlatformBrowser } from '@angular/common';
import { ErrorHandler, Injectable, PLATFORM_ID, inject } from '@angular/core';

interface ParsedSentryDsn {
  publicKey: string;
  envelopeUrl: string;
}

declare global {
  interface Window {
    __LEXBILL_SENTRY_DSN__?: string;
  }
}

export function parseSentryDsn(dsn: string | null | undefined): ParsedSentryDsn | null {
  if (!dsn) {
    return null;
  }

  try {
    const url = new URL(dsn.trim());
    const publicKey = url.username;
    const projectId = url.pathname.replace(/^\/+/, '').split('/')[0];
    if (!publicKey || !projectId) {
      return null;
    }

    const basePath = url.pathname
      .replace(/^\/+/, '')
      .split('/')
      .slice(0, -1)
      .join('/');
    const prefix = basePath ? `/${basePath}` : '';
    return {
      publicKey,
      envelopeUrl: `${url.protocol}//${url.host}${prefix}/api/${projectId}/envelope/`,
    };
  } catch {
    return null;
  }
}

function readConfiguredDsn(): string | null {
  if (typeof window === 'undefined' || typeof document === 'undefined') {
    return null;
  }

  if (window.__LEXBILL_SENTRY_DSN__) {
    return window.__LEXBILL_SENTRY_DSN__;
  }

  const meta = document.querySelector<HTMLMetaElement>('meta[name="sentry-dsn"]');
  return meta?.content?.trim() || null;
}

@Injectable()
export class SentryErrorHandler implements ErrorHandler {
  private readonly platformId = inject(PLATFORM_ID);

  handleError(error: unknown): void {
    console.error(error);

    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    const parsed = parseSentryDsn(readConfiguredDsn());
    if (!parsed) {
      return;
    }

    const err = error instanceof Error ? error : new Error(String(error));
    const eventId = crypto.randomUUID().replaceAll('-', '');
    const sentAt = new Date().toISOString();
    const header = JSON.stringify({
      event_id: eventId,
      sent_at: sentAt,
      dsn: readConfiguredDsn(),
    });
    const itemHeader = JSON.stringify({ type: 'event' });
    const payload = JSON.stringify({
      event_id: eventId,
      timestamp: Date.now() / 1000,
      platform: 'javascript',
      level: 'error',
      exception: {
        values: [
          {
            type: err.name || 'Error',
            value: err.message,
          },
        ],
      },
      request: {
        url: window.location.href,
      },
    });

    const envelope = `${header}\n${itemHeader}\n${payload}`;
    const endpoint = `${parsed.envelopeUrl}?sentry_key=${encodeURIComponent(parsed.publicKey)}&sentry_version=7`;

    try {
      void fetch(endpoint, {
        method: 'POST',
        body: envelope,
        keepalive: true,
        mode: 'cors',
      });
    } catch {
      // Never throw from error reporting
    }
  }
}
