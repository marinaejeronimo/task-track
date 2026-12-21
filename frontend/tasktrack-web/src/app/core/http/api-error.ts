import { HttpErrorResponse } from '@angular/common/http';

const DEFAULT_RETRY_SECONDS = 60;
const GENERIC_MESSAGE = 'Something went wrong. Try again.';

/** The parts of the API's ProblemDetails that are written for the user. */
interface Problem {
  detail?: string;
  errors?: Record<string, string[]>;
}

/** How long to wait after a 429 (too many attempts), or null for any other error. */
export function getRetryAfterSeconds(error: unknown): number | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 429) {
    return null;
  }

  const seconds = Number(error.headers.get('Retry-After'));
  return seconds > 0 ? seconds : DEFAULT_RETRY_SECONDS;
}

/** The message to show to the user when an API call fails. */
export function getErrorMessage(error: unknown): string {
  const retryAfter = getRetryAfterSeconds(error);
  if (retryAfter !== null) {
    return `Too many attempts. Wait ${retryAfter} seconds and try again.`;
  }

  if (!(error instanceof HttpErrorResponse)) {
    return GENERIC_MESSAGE;
  }

  if (error.status === 0) {
    return 'Cannot reach the server. Check your connection and try again.';
  }

  return (error.status < 500 && getProblemMessage(error.error)) || GENERIC_MESSAGE;
}

function getProblemMessage(body: unknown): string | undefined {
  const problem = body as Problem | null;
  return problem?.detail ?? (problem?.errors && Object.values(problem.errors).flat().join(' '));
}
