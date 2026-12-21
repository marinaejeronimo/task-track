import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../../core/auth/auth-service';
import { PageHarness } from '../../../testing/page-harness.testing';
import { Login } from './login';

const LOGIN_URL = '/api/auth/login';
const valid = { Email: 'jane@example.com', Password: 'Secret@123' };

describe('Login', () => {
  let page: PageHarness<Login>;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
    page = await PageHarness.create(Login);
  });

  afterEach(() => {
    page.http.verify();
    localStorage.clear();
    vi.useRealTimers();
  });

  it('submit_EmptyForm_ShowsFieldErrorsWithoutRequest', async () => {
    await page.submit();

    page.http.expectNone(LOGIN_URL);
    expect(page.fieldError('Email')).toBe('Email is required.');
    expect(page.fieldError('Password')).toBe('Password is required.');
    expect(page.input('Email').getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement?.id ?? '').toBe(page.input('Email').id);
  });

  it('submit_ValidCredentials_OpensTasks', async () => {
    await page.fill(valid);
    await page.submit();

    const login = page.http.expectOne(LOGIN_URL);
    expect(login.request.body).toEqual({ email: 'jane@example.com', password: 'Secret@123' });
    expect(page.button.disabled).toBe(true);
    login.flush({ token: 'jwt-token', expiresAt: '2999-01-01T00:00:00Z' });
    page.http.expectOne('/api/auth/me').flush({ id: '1', email: valid.Email, name: 'Jane' });
    await page.settle();

    expect(page.navigate).toHaveBeenCalledWith('/tasks');
  });

  it('submit_PageLeftBeforeTheAnswer_LogsInWithoutOpeningTasks', async () => {
    await page.fill(valid);
    await page.submit();
    const login = page.http.expectOne(LOGIN_URL);
    page.leave();

    login.flush({ token: 'jwt-token', expiresAt: '2999-01-01T00:00:00Z' });
    page.http.expectOne('/api/auth/me').flush({ id: '1', email: valid.Email, name: 'Jane' });

    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(true);
    expect(page.navigate).not.toHaveBeenCalled();
  });

  it('submit_WrongCredentials_ShowsApiMessageAndAllowsRetry', async () => {
    await page.fill(valid);
    await page.submit();

    page.http
      .expectOne(LOGIN_URL)
      .flush(
        { detail: 'Email or password is incorrect.' },
        { status: 401, statusText: 'Unauthorized' },
      );
    await page.settle();

    expect(page.alert).toBe('Email or password is incorrect.');
    expect(page.button.disabled).toBe(false);
    expect(page.navigate).not.toHaveBeenCalled();
  });

  it('submit_TooManyAttempts_BlocksButtonUntilTheWaitEnds', async () => {
    await page.fill(valid);
    await page.submit();

    page.http.expectOne(LOGIN_URL).flush(null, {
      status: 429,
      statusText: 'Too Many Requests',
      headers: { 'Retry-After': '30' },
    });
    await page.settle();

    expect(page.alert).toBe('Too many attempts. Wait 30 seconds and try again.');
    expect(page.button.disabled).toBe(true);
    expect(page.button.textContent).toContain('30');

    vi.advanceTimersByTime(29_000);
    await page.settle();
    expect(page.button.disabled).toBe(true);
    expect(page.button.textContent).toContain('1');

    vi.advanceTimersByTime(1_000);
    await page.settle();
    expect(page.button.disabled).toBe(false);
    expect(page.button.textContent.trim()).toBe('Log in');
    expect(page.alert ?? '').toBe('');
  });
});
