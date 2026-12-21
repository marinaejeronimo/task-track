import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { authInterceptor } from './auth-interceptor';
import { AuthService } from './auth-service';

describe('authInterceptor', () => {
  const authService = { getToken: vi.fn<() => string | null>(), logout: vi.fn() };
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    authService.getToken.mockReset().mockReturnValue('jwt-token');
    authService.logout.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: authService },
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Sends a request that fails and returns the error the caller receives. */
  function failWith(status: number, url: string): HttpErrorResponse {
    const error = vi.fn();
    client.get(url).subscribe({ error });
    http.expectOne(url).flush(null, { status, statusText: 'Error' });
    return error.mock.calls[0][0] as HttpErrorResponse;
  }

  it('request_LoggedIn_SendsBearerToken', () => {
    client.get('/api/tasks').subscribe();

    const { request } = http.expectOne('/api/tasks');
    expect(request.headers.get('Authorization')).toBe('Bearer jwt-token');
  });

  it('request_NotLoggedIn_SendsNoAuthorizationHeader', () => {
    authService.getToken.mockReturnValue(null);

    client.get('/api/tasks').subscribe();

    const { request } = http.expectOne('/api/tasks');
    expect(request.headers.has('Authorization')).toBe(false);
  });

  it.each(['https://evil.example/api/tasks', '//evil.example/api/tasks', '/assets/data.json'])(
    'request_OutsideTheApi_DoesNotLeakToken (%s)',
    (url) => {
      client.get(url).subscribe();

      const { request } = http.expectOne(url);
      expect(request.headers.has('Authorization')).toBe(false);
    },
  );

  it('response_401FromApi_LogsOutAndReportsError', () => {
    const error = failWith(401, '/api/tasks');

    expect(authService.logout).toHaveBeenCalledOnce();
    expect(error.status).toBe(401);
  });

  it('response_401ForAnOldToken_KeepsTheNewSession', () => {
    const error = vi.fn();
    client.get('/api/tasks').subscribe({ error });
    authService.getToken.mockReturnValue('new-token');

    http.expectOne('/api/tasks').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authService.logout).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalledOnce();
  });

  it('response_401AfterTheTokenExpired_LogsOut', () => {
    client.get('/api/tasks').subscribe({ error: () => undefined });
    authService.getToken.mockReturnValue(null);

    http.expectOne('/api/tasks').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authService.logout).toHaveBeenCalledOnce();
  });

  it.each(['/api/auth/login', '/api/auth/register'])(
    'response_401FromCredentials_DoesNotLogOut (%s)',
    (url) => {
      const error = failWith(401, url);

      expect(authService.logout).not.toHaveBeenCalled();
      expect(error.status).toBe(401);
    },
  );

  it('response_401OutsideTheApi_DoesNotLogOut', () => {
    failWith(401, 'https://other.example/data');

    expect(authService.logout).not.toHaveBeenCalled();
  });

  it.each([400, 404, 409, 429, 500])('response_OtherError_DoesNotLogOut (%i)', (status) => {
    const error = failWith(status, '/api/tasks');

    expect(authService.logout).not.toHaveBeenCalled();
    expect(error.status).toBe(status);
  });
});
