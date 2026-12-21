import { ApplicationConfig, ErrorHandler, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { provideClientHydration, withEventReplay } from '@angular/platform-browser';

import { routes } from './app.routes';
import { coldStartInterceptor } from './core/http/cold-start.interceptor';
import { SentryErrorHandler } from './core/observability/sentry';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: SentryErrorHandler },
    provideHttpClient(withFetch(), withInterceptors([coldStartInterceptor])),
    provideRouter(routes),
    provideClientHydration(withEventReplay()),
  ],
};
