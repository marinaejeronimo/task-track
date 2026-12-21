import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { getErrorMessage, getRetryAfterSeconds } from './api-error';

function response(status: number, error: unknown = null, headers = {}): HttpErrorResponse {
  return new HttpErrorResponse({ status, error, headers: new HttpHeaders(headers) });
}

describe('getErrorMessage', () => {
  it('getErrorMessage_ProblemWithDetail_ReturnsDetail', () => {
    const error = response(401, { detail: 'Email or password is incorrect.' });

    expect(getErrorMessage(error)).toBe('Email or password is incorrect.');
  });

  it('getErrorMessage_ValidationErrors_ReturnsTheirMessages', () => {
    const errors = { Email: ['Email is required.'], Password: ['Password is required.'] };

    expect(getErrorMessage(response(400, { errors }))).toBe(
      'Email is required. Password is required.',
    );
  });

  it('getErrorMessage_TooManyAttempts_TellsHowLongToWait', () => {
    const error = response(429, { status: 429 }, { 'Retry-After': '42' });

    expect(getErrorMessage(error)).toBe('Too many attempts. Wait 42 seconds and try again.');
  });

  it('getErrorMessage_NoConnection_SaysServerCannotBeReached', () => {
    expect(getErrorMessage(response(0, new ProgressEvent('error')))).toBe(
      'Cannot reach the server. Check your connection and try again.',
    );
  });

  it.each([
    response(500, { detail: 'internal detail' }),
    response(500, 'proxy error text'),
    response(400, 'plain text'),
    response(404),
    new Error('internal detail'),
    null,
  ])('getErrorMessage_NoMessageForTheUser_ReturnsGenericMessage (%#)', (error) => {
    expect(getErrorMessage(error)).toBe('Something went wrong. Try again.');
  });
});

describe('getRetryAfterSeconds', () => {
  it('getRetryAfterSeconds_TooManyAttempts_ReturnsHeaderValue', () => {
    expect(getRetryAfterSeconds(response(429, null, { 'Retry-After': '42' }))).toBe(42);
  });

  it.each([{}, { 'Retry-After': 'soon' }, { 'Retry-After': '0' }])(
    'getRetryAfterSeconds_MissingOrInvalidHeader_ReturnsOneMinute (%#)',
    (headers) => {
      expect(getRetryAfterSeconds(response(429, null, headers))).toBe(60);
    },
  );

  it('getRetryAfterSeconds_OtherError_ReturnsNull', () => {
    expect(getRetryAfterSeconds(response(401, null, { 'Retry-After': '42' }))).toBeNull();
    expect(getRetryAfterSeconds(new Error())).toBeNull();
  });
});
