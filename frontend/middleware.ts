import { handleAgentRequest } from './src/lib/agent-negotiation.js';

export const config = {
  matcher: [
    '/((?!api/|\\.well-known/|llms\\.txt$|robots\\.txt$|sitemap\\.xml$|openapi\\.json$|favicon\\.ico$).*)',
  ],
};

// Returns a negotiated response (markdown, 406, or 404) when one applies;
// otherwise returns undefined so the request continues to the static Angular app.
// `Vary: Accept` for public routes is set via vercel.json headers.
export default function middleware(request: Request): Response | undefined {
  return handleAgentRequest(request) ?? undefined;
}
