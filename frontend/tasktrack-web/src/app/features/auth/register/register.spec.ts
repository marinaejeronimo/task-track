import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../../core/auth/auth-service';
import { PageHarness } from '../../../testing/page-harness.testing';
import { AttemptLimit } from '../attempt-limit';
import { Register } from './register';

const REGISTER_URL = '/api/auth/register';
const valid = { Name: 'Jane Doe', Email: 'jane@example.com', Password: 'Secret@123' };

describe('Register', () => {
  let page: PageHarness<Register>;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
    page = await PageHarness.create(Register);
  });

  afterEach(() => {
    page.http.verify();
    localStorage.clear();
    vi.useRealTimers();
  });

  it.each([
    ['Name', '   ', 'Name is required.'],
    ['Name', 'a'.repeat(101), 'Name must be at most 100 characters.'],
    ['Email', '', 'Email is required.'],
    ['Email', 'jane@example', 'Enter a valid email address.'],
    ['Password', '1234567', 'Password must be at least 8 characters.'],
    ['Password', ' '.repeat(8), 'Password is required.'],
  ])('submit_Invalid%s_ShowsFieldErrorWithoutRequest (%#)', async (label, value, message) => {
    await page.fill({ ...valid, [label]: value });
    await page.submit();

    page.http.expectNone(REGISTER_URL);
    expect(page.fieldError(label)).toBe(message);
  });

  it('submit_ValidData_RegistersLogsInAndOpensTasks', async () => {
    await page.fill(valid);
    await page.submit();

    const register = page.http.expectOne(REGISTER_URL);
    expect(register.request.body).toEqual({
      name: 'Jane Doe',
      email: 'jane@example.com',
      password: 'Secret@123',
    });
    const user = { id: '1', email: valid.Email, name: valid.Name };
    register.flush(user, { status: 201, statusText: 'Created' });
    page.http
      .expectOne('/api/auth/login')
      .flush({ token: 'jwt-token', expiresAt: '2999-01-01T00:00:00Z' });
    page.http.expectOne('/api/auth/me').flush(user);
    await page.settle();

    expect(page.navigate).toHaveBeenCalledWith('/tasks');
  });

  it('submit_PageLeftBeforeTheAnswer_LogsInWithoutOpeningTasks', async () => {
    const user = { id: '1', email: valid.Email, name: valid.Name };
    await page.fill(valid);
    await page.submit();
    const register = page.http.expectOne(REGISTER_URL);
    page.leave();

    register.flush(user, { status: 201, statusText: 'Created' });
    page.http
      .expectOne('/api/auth/login')
      .flush({ token: 'jwt-token', expiresAt: '2999-01-01T00:00:00Z' });
    page.http.expectOne('/api/auth/me').flush(user);

    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(true);
    expect(page.navigate).not.toHaveBeenCalled();
  });

  it('submit_DuplicateEmail_ShowsApiMessage', async () => {
    await page.fill(valid);
    await page.submit();

    page.http
      .expectOne(REGISTER_URL)
      .flush({ detail: 'Email is already registered.' }, { status: 409, statusText: 'Conflict' });
    await page.settle();

    expect(page.alert).toBe('Email is already registered.');
  });

  it('submit_TooManyAttempts_ShowsMessageAndBlocksButton', async () => {
    await page.fill(valid);
    await page.submit();

    page.http.expectOne(REGISTER_URL).flush(null, {
      status: 429,
      statusText: 'Too Many Requests',
      headers: { 'Retry-After': '30' },
    });
    await page.settle();

    expect(page.alert).toBe('Too many attempts. Wait 30 seconds and try again.');
    expect(page.button.disabled).toBe(true);
  });

  describe('account created but login failed', () => {
    const user = { id: '1', email: valid.Email, name: valid.Name };
    const accountCreated = 'Your account was created, but we could not log you in.';

    beforeEach(async () => {
      await page.fill(valid);
      await page.submit();
      page.http.expectOne(REGISTER_URL).flush(user, { status: 201, statusText: 'Created' });
    });

    function expectAccountCreatedWithLinkToLogin(): void {
      expect(page.alert).toBe(accountCreated);
      // Without the form, nobody registers the same email again.
      expect(page.element.querySelector('form')).toBeNull();
      expect(page.element.querySelector('a[href="/login"]')).not.toBeNull();
      expect(page.navigate).not.toHaveBeenCalledWith('/tasks');
    }

    it('submit_LoginFails_ExplainsThatTheAccountExists', async () => {
      page.http
        .expectOne('/api/auth/login')
        .flush(null, { status: 500, statusText: 'Server Error' });
      await page.settle();

      expectAccountCreatedWithLinkToLogin();
    });

    it('submit_CurrentUserCannotBeLoaded_ExplainsThatTheAccountExists', async () => {
      page.http
        .expectOne('/api/auth/login')
        .flush({ token: 'jwt-token', expiresAt: '2999-01-01T00:00:00Z' });
      page.http.expectOne('/api/auth/me').flush(null, { status: 500, statusText: 'Server Error' });
      await page.settle();

      expectAccountCreatedWithLinkToLogin();
    });

    it('submit_LoginHasTooManyAttempts_AlsoStartsTheWaitForTheLoginPage', async () => {
      page.http.expectOne('/api/auth/login').flush(null, {
        status: 429,
        statusText: 'Too Many Requests',
        headers: { 'Retry-After': '30' },
      });
      await page.settle();

      expectAccountCreatedWithLinkToLogin();
      expect(TestBed.inject(AttemptLimit).secondsLeft()).toBe(30);
    });
  });
});
