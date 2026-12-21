import { handleAgentRequest, isPublicMarkdownRoute } from './src/lib/agent-negotiation';

export const config = {
  matcher: [
    '/((?!api/|\\.well-known/|llms\\.txt$|robots\\.txt$|sitemap\\.xml$|openapi\\.json$|favicon\\.ico$).*)',
  ],
};

export default function middleware(request: Request): Response | undefined {
  const response = handleAgentRequest(request);
  if (response) {
    return response;
  }

  const url = new URL(request.url);
  if (isPublicMarkdownRoute(url.pathname)) {
    return new Response(null, {
      headers: {
        'x-middleware-next': '1',
        Vary: 'Accept',
      },
    });
  }

  return undefined;
}
