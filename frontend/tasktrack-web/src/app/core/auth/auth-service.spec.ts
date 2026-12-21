import { HttpErrorResponse } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from './auth-service';
import { AuthResponse, User } from './auth.models';

const LOGIN_URL = '/api/auth/login';
const REGISTER_URL = '/api/auth/register';
const ME_URL = '/api/auth/me';

const now = new Date('2026-03-10T12:00:00Z');
const jane: User = { id: '6f1c0a52', email: 'jane@example.com', name: 'Jane Doe' };
const auth: AuthResponse = { token: 'jwt-token', expiresAt: '2026-03-10T13:00:00Z' };
const credentials = { email: 'jane@example.com', password: 'Secret@123' };

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'], now });
    localStorage.clear();
    startApp();
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
    vi.useRealTimers();
  });

  /** Also simulates a page reload: everything in memory is lost, only localStorage remains. */
  function startApp(): void {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClientTesting(), provideRouter([])],
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  }

  function logIn(): void {
    service.login(credentials).subscribe();
    http.expectOne(LOGIN_URL).flush(auth);
    http.expectOne(ME_URL).flush(jane);
  }

  it('create_NothingStored_IsNotAuthenticated', () => {
    expect(service.isAuthenticated()).toBe(false);
    expect(service.getToken()).toBeNull();
    expect(service.currentUser()).toBeNull();
  });

  it('login_ValidCredentials_StoresTokenAndSetsCurrentUser', () => {
    const next = vi.fn();
    service.login(credentials).subscribe(next);

    const request = http.expectOne(LOGIN_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(credentials);
    request.flush(auth);
    http.expectOne(ME_URL).flush(jane);

    expect(next).toHaveBeenCalledExactlyOnceWith(jane);
    expect(service.isAuthenticated()).toBe(true);
    expect(service.getToken()).toBe('jwt-token');
    expect(service.currentUser()).toEqual(jane);
  });

  it('login_WrongCredentials_ReportsErrorAndStoresNothing', () => {
    const error = vi.fn();
    service.login(credentials).subscribe({ error });

    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect((error.mock.calls[0][0] as HttpErrorResponse).status).toBe(401);
    expect(service.isAuthenticated()).toBe(false);
    expect(localStorage).toHaveLength(0);
  });

  it('login_WrongCredentialsWhileLoggedIn_KeepsTheSession', () => {
    logIn();

    service.login(credentials).subscribe({ error: () => undefined });
    http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(service.getToken()).toBe('jwt-token');
    expect(service.currentUser()).toEqual(jane);
    expect(localStorage).toHaveLength(1);
  });

  it('login_CurrentUserCannotBeLoaded_ReportsErrorAndDiscardsToken', () => {
    const error = vi.fn();
    service.login(credentials).subscribe({ error });

    http.expectOne(LOGIN_URL).flush(auth);
    http.expectOne(ME_URL).flush(null, { status: 500, statusText: 'Server Error' });

    expect(error).toHaveBeenCalledOnce();
    expect(service.isAuthenticated()).toBe(false);
    expect(localStorage).toHaveLength(0);
  });

  it('register_NewEmail_RegistersAndLogsIn', () => {
    const next = vi.fn();
    const registration = { ...credentials, name: 'Jane Doe' };
    service.register(registration).subscribe(next);

    const request = http.expectOne(REGISTER_URL);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(registration);
    request.flush(jane, { status: 201, statusText: 'Created' });
    const login = http.expectOne(LOGIN_URL);
    expect(login.request.body).toEqual(credentials);
    login.flush(auth);
    http.expectOne(ME_URL).flush(jane);

    expect(next).toHaveBeenCalledExactlyOnceWith(jane);
    expect(service.isAuthenticated()).toBe(true);
  });

  it('register_DuplicateEmail_ReportsErrorWithoutLoggingIn', () => {
    const error = vi.fn();
    service.register({ ...credentials, name: 'Jane Doe' }).subscribe({ error });

    http.expectOne(REGISTER_URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect((error.mock.calls[0][0] as HttpErrorResponse).status).toBe(409);
    http.expectNone(LOGIN_URL);
    expect(service.isAuthenticated()).toBe(false);
  });

  it('isAuthenticated_TokenExpires_ReturnsFalse', () => {
    logIn();

    vi.setSystemTime(new Date(auth.expiresAt));

    expect(service.isAuthenticated()).toBe(false);
    expect(service.getToken()).toBeNull();
  });

  it('restoreSession_ValidStoredToken_LoadsCurrentUser', () => {
    logIn();
    startApp();

    expect(service.isAuthenticated()).toBe(true);
    expect(service.currentUser()).toBeNull();
    service.restoreSession();
    http.expectOne(ME_URL).flush(jane);

    expect(service.currentUser()).toEqual(jane);
  });

  it('restoreSession_ApiUnavailable_KeepsToken', () => {
    logIn();
    startApp();

    service.restoreSession();
    http.expectOne(ME_URL).error(new ProgressEvent('error'));

    expect(service.isAuthenticated()).toBe(true);
    expect(service.currentUser()).toBeNull();
  });

  it('restoreSession_NothingStored_SendsNoRequest', () => {
    service.restoreSession();

    http.expectNone(ME_URL);
    expect(service.currentUser()).toBeNull();
  });

  it('restoreSession_ExpiredStoredToken_RemovesItWithoutRequest', () => {
    logIn();
    vi.setSystemTime(new Date('2026-03-11T12:00:00Z'));
    startApp();

    service.restoreSession();

    http.expectNone(ME_URL);
    expect(localStorage).toHaveLength(0);
  });

  it('create_CorruptedStorage_IsNotAuthenticated', () => {
    logIn();
    const key = localStorage.key(0)!;

    for (const value of ['not json', 'null', '{}', '{"token":1,"expiresAt":"never"}']) {
      localStorage.setItem(key, value);
      startApp();

      expect(service.isAuthenticated(), value).toBe(false);
      expect(service.getToken(), value).toBeNull();
    }
  });

  it('logout_LoggedIn_ClearsEverythingAndGoesToLogin', () => {
    logIn();

    service.logout();

    expect(service.isAuthenticated()).toBe(false);
    expect(service.currentUser()).toBeNull();
    expect(localStorage).toHaveLength(0);
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/login');
  });

  describe('session changed in another tab', () => {
    /** The browser sends this event only to the other tabs, after the storage has changed. */
    function notifyChange(key: string | null): void {
      window.dispatchEvent(new StorageEvent('storage', { key, storageArea: localStorage }));
    }

    function expectLoggedOut(): void {
      expect(service.isAuthenticated()).toBe(false);
      expect(service.currentUser()).toBeNull();
      expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/login');
    }

    it('otherTab_LogsOut_LogsOutHereToo', () => {
      logIn();
      const key = localStorage.key(0)!;

      localStorage.removeItem(key);
      notifyChange(key);

      expectLoggedOut();
    });

    it('otherTab_ClearsAllStorage_LogsOutHereToo', () => {
      logIn();

      localStorage.clear();
      notifyChange(null);

      expectLoggedOut();
    });

    it('otherTab_LogsInAgain_LogsOutHereAndKeepsTheNewSession', () => {
      logIn();
      const key = localStorage.key(0)!;
      const newSession = JSON.stringify({ ...auth, token: 'token-of-another-user' });

      localStorage.setItem(key, newSession);
      notifyChange(key);

      expectLoggedOut();
      expect(localStorage.getItem(key)).toBe(newSession);
    });

    it('login_WrongCredentialsWhileOtherTabIsLoggedIn_KeepsTheOtherSession', () => {
      localStorage.setItem('tasktrack.auth', JSON.stringify(auth));
      notifyChange('tasktrack.auth');

      service.login(credentials).subscribe({ error: () => undefined });
      http.expectOne(LOGIN_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(localStorage.getItem('tasktrack.auth')).toBe(JSON.stringify(auth));
    });

    // A late 401 for the old session also calls logout.
    it('logout_AfterOtherTabLoggedInAgain_KeepsTheNewSession', () => {
      logIn();
      const key = localStorage.key(0)!;
      const newSession = JSON.stringify({ ...auth, token: 'token-of-another-user' });
      localStorage.setItem(key, newSession);
      notifyChange(key);

      service.logout();

      expect(localStorage.getItem(key)).toBe(newSession);
    });

    it('otherTab_ChangesSomethingElse_KeepsTheSession', () => {
      logIn();

      notifyChange('another-key');

      expect(service.isAuthenticated()).toBe(true);
      expect(TestBed.inject(Router).navigateByUrl).not.toHaveBeenCalled();
    });

    it('otherTab_LogsOutWhileNotLoggedInHere_StaysOnThePage', () => {
      notifyChange(null);

      expect(TestBed.inject(Router).navigateByUrl).not.toHaveBeenCalled();
    });
  });
});
