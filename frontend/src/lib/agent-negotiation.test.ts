import { describe, expect, it } from 'vitest';
import {
  handleAgentRequest,
  negotiateFormat,
  normalizePathname,
  SITE_ORIGIN,
} from './agent-negotiation';

const PUBLIC_ROUTES = ['/', '/features', '/demo', '/developers', '/about', '/privacy'];

function makeRequest(path: string, accept?: string): Request {
  const headers = new Headers();
  if (accept !== undefined) {
    headers.set('accept', accept);
  }
  return new Request(`${SITE_ORIGIN}${path}`, { headers });
}

describe('agent-negotiation', () => {
  describe('normalizePathname', () => {
    it('normalizes trailing slashes and root path', () => {
      expect(normalizePathname('/')).toBe('/');
      expect(normalizePathname('/features/')).toBe('/features');
      expect(normalizePathname('/developers///')).toBe('/developers');
    });
  });

  describe('negotiateFormat', () => {
    it('defaults to html when Accept header is missing or wildcard', () => {
      expect(negotiateFormat(null)).toBe('html');
      expect(negotiateFormat('')).toBe('html');
      expect(negotiateFormat('*/*')).toBe('html');
      expect(negotiateFormat('text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8')).toBe(
        'html',
      );
    });

    it('prefers markdown when explicitly requested or higher quality than html', () => {
      expect(negotiateFormat('text/markdown')).toBe('markdown');
      expect(negotiateFormat('text/markdown, text/html;q=0.9')).toBe('markdown');
      expect(negotiateFormat('text/markdown;q=1.0, */*;q=0.8')).toBe('markdown');
    });

    it('prefers html when html has higher quality than markdown', () => {
      expect(negotiateFormat('text/html, text/markdown;q=0.5')).toBe('html');
    });

    it('returns not-acceptable for unsupported media types', () => {
      expect(negotiateFormat('application/xml')).toBe('not-acceptable');
      expect(negotiateFormat('image/png')).toBe('not-acceptable');
      expect(negotiateFormat('text/markdown;q=0, text/html;q=0')).toBe('not-acceptable');
    });
  });

  describe('handleAgentRequest', () => {
    for (const route of PUBLIC_ROUTES) {
      it(`serves text/markdown with Vary: Accept for ${route}`, async () => {
        const res = handleAgentRequest(makeRequest(route, 'text/markdown'));
        expect(res).not.toBeNull();
        expect(res?.status).toBe(200);
        expect(res?.headers.get('content-type')).toBe('text/markdown; charset=utf-8');
        expect(res?.headers.get('vary')).toBe('Accept');

        const body = await res!.text();
        expect(body).toContain('# ');
      });

      it(`passes through browser HTML requests for ${route}`, () => {
        const res = handleAgentRequest(
          makeRequest(route, 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8'),
        );
        expect(res).toBeNull();
      });

      it(`returns 406 Not Acceptable for unsupported Accept header on ${route}`, () => {
        const res = handleAgentRequest(makeRequest(route, 'application/xml'));
        expect(res).not.toBeNull();
        expect(res?.status).toBe(406);
        expect(res?.headers.get('vary')).toBe('Accept');
      });
    }

    it('returns real HTTP 404 HTML on unknown routes for browsers', async () => {
      const res = handleAgentRequest(makeRequest('/nonexistent-route', 'text/html'));
      expect(res).not.toBeNull();
      expect(res?.status).toBe(404);
      expect(res?.headers.get('content-type')).toBe('text/html; charset=utf-8');
      expect(res?.headers.get('vary')).toBe('Accept');

      const body = await res!.text();
      expect(body).toContain('404');
      expect(body).toContain('/llms.txt');
      expect(body).toContain('/developers');
    });

    it('returns real HTTP 404 Markdown on unknown routes for agents', async () => {
      const res = handleAgentRequest(makeRequest('/nonexistent-route', 'text/markdown'));
      expect(res).not.toBeNull();
      expect(res?.status).toBe(404);
      expect(res?.headers.get('content-type')).toBe('text/markdown; charset=utf-8');
      expect(res?.headers.get('vary')).toBe('Accept');

      const body = await res!.text();
      expect(body).toContain('# 404 Not Found');
      expect(body).toContain('/llms.txt');
    });

    it('passes through known SPA, API, and discovery routes', () => {
      const passthroughs = [
        '/app/dashboard',
        '/app/invoices/123',
        '/i/sample-token',
        '/login',
        '/register',
        '/api/health',
        '/llms.txt',
        '/.well-known/api-catalog',
        '/openapi.json',
        '/robots.txt',
        '/sitemap.xml',
      ];

      for (const path of passthroughs) {
        expect(handleAgentRequest(makeRequest(path, 'text/markdown'))).toBeNull();
      }
    });
  });
});
