import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { catchError, Observable, switchMap, tap, throwError } from 'rxjs';
import { AccountCreatedError } from './account-created-error';
import { AuthResponse, LoginRequest, RegisterRequest, User } from './auth.models';
import { TokenStorage } from './token-storage';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly storage = inject(TokenStorage);

  private readonly auth = signal(this.storage.read());
  private readonly user = signal<User | null>(null);

  readonly currentUser = this.user.asReadonly();

  constructor() {
    this.storage.changedInAnotherTab
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.leaveChangedSession());
  }

  /** The stored token, or null when there is none or it has expired. */
  getToken(): string | null {
    const auth = this.auth();
    return auth && Date.parse(auth.expiresAt) > Date.now() ? auth.token : null;
  }

  isAuthenticated(): boolean {
    return this.getToken() !== null;
  }

  /** Refused credentials leave a session that already exists as it is, here and in other tabs. */
  login(request: LoginRequest): Observable<User> {
    return this.http.post<AuthResponse>('/api/auth/login', request).pipe(
      tap((auth) => this.startSession(auth)),
      switchMap(() =>
        this.loadCurrentUser().pipe(
          catchError((error: unknown) => {
            this.endSession();
            return throwError(() => error);
          }),
        ),
      ),
    );
  }

  /**
   * Registers and then logs in, because the API returns no token on registration.
   * Fails with AccountCreatedError when only the login fails.
   */
  register(request: RegisterRequest): Observable<User> {
    const { email, password } = request;
    return this.http
      .post<User>('/api/auth/register', request)
      .pipe(
        switchMap(() =>
          this.login({ email, password }).pipe(
            catchError((error: unknown) => throwError(() => new AccountCreatedError(error))),
          ),
        ),
      );
  }

  /** Loads the current user again after a page reload, when a valid token is stored. */
  restoreSession(): void {
    if (!this.isAuthenticated()) {
      this.endSession();
      return;
    }

    // A rejected token is handled by the interceptor. Any other failure keeps the session, without a name.
    this.loadCurrentUser().subscribe({ error: () => undefined });
  }

  logout(): void {
    this.endSession();
    void this.router.navigateByUrl('/login');
  }

  private loadCurrentUser(): Observable<User> {
    return this.http.get<User>('/api/auth/me').pipe(tap((user) => this.user.set(user)));
  }

  private startSession(auth: AuthResponse): void {
    this.storage.save(auth);
    this.auth.set(auth);
  }

  /** Leaves the storage as it is, because it may hold the new session of the other tab. */
  private leaveChangedSession(): void {
    if (this.auth()) {
      this.forgetSession();
      void this.router.navigateByUrl('/login');
    }
  }

  private endSession(): void {
    // Without a session here, the stored one belongs to another tab.
    if (this.auth()) {
      this.storage.clear();
      this.forgetSession();
    }
  }

  private forgetSession(): void {
    this.auth.set(null);
    this.user.set(null);
  }
}
