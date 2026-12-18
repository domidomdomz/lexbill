import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { parseApiError } from './api-error';

describe('parseApiError', () => {
  it('parses RFC 7807 ProblemDetails with field errors', () => {
    const response = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'Bad Request',
        detail: 'One or more validation errors occurred.',
        status: 400,
        code: 'validation_error',
        errors: {
          email: ['Email is invalid.'],
        },
      },
    });

    const parsed = parseApiError(response);
    expect(parsed.status).toBe(400);
    expect(parsed.code).toBe('validation_error');
    expect(parsed.message).toBe('One or more validation errors occurred.');
    expect(parsed.fieldErrors['email']).toEqual(['Email is invalid.']);
  });

  it('handles network errors when status is 0', () => {
    const response = new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' });

    const parsed = parseApiError(response);
    expect(parsed.status).toBe(0);
    expect(parsed.code).toBe('network_error');
    expect(parsed.message).toContain('Unable to reach the server');
  });

  it('falls back gracefully for non-HTTP errors', () => {
    const parsed = parseApiError(new Error('Boom'));
    expect(parsed.code).toBe('client_error');
    expect(parsed.message).toBe('Boom');
  });
});
