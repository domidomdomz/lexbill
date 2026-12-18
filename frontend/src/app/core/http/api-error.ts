import { HttpErrorResponse } from '@angular/common/http';

export interface ApiError {
  status: number;
  code: string;
  message: string;
  fieldErrors: Record<string, string[]>;
}

interface ProblemDetailsPayload {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export function parseApiError(error: unknown): ApiError {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return {
        status: 0,
        code: 'network_error',
        message: 'Unable to reach the server. Please check your connection and try again.',
        fieldErrors: {},
      };
    }

    const payload =
      error.error && typeof error.error === 'object'
        ? (error.error as ProblemDetailsPayload)
        : null;

    return {
      status: payload?.status ?? error.status,
      code: payload?.code ?? `http_${error.status}`,
      message:
        payload?.detail ??
        payload?.title ??
        error.message ??
        'An unexpected error occurred.',
      fieldErrors: payload?.errors ?? {},
    };
  }

  if (error instanceof Error) {
    return {
      status: 0,
      code: 'client_error',
      message: error.message,
      fieldErrors: {},
    };
  }

  return {
    status: 0,
    code: 'unknown_error',
    message: 'An unexpected error occurred.',
    fieldErrors: {},
  };
}
