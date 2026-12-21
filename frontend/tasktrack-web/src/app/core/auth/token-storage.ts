import { Injectable } from '@angular/core';
import { filter, fromEvent, map, Observable } from 'rxjs';
import { AuthResponse } from './auth.models';

const STORAGE_KEY = 'tasktrack.auth';

/** The only code that touches localStorage. */
@Injectable({ providedIn: 'root' })
export class TokenStorage {
  /** Emits when another tab saves or clears the session. The browser never tells the tab that did it. */
  readonly changedInAnotherTab: Observable<void> = fromEvent<StorageEvent>(window, 'storage').pipe(
    // Without a key, the whole storage was cleared.
    filter(({ key }) => key === STORAGE_KEY || key === null),
    map(() => undefined),
  );

  /** Returns null when nothing usable is stored, because the user can edit or damage the value. */
  read(): AuthResponse | null {
    try {
      const stored: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null');
      return isAuthResponse(stored) ? stored : null;
    } catch {
      return null;
    }
  }

  save(auth: AuthResponse): void {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(auth));
  }

  clear(): void {
    localStorage.removeItem(STORAGE_KEY);
  }
}

function isAuthResponse(value: unknown): value is AuthResponse {
  const auth = value as Partial<AuthResponse> | null;
  return typeof auth?.token === 'string' && typeof auth.expiresAt === 'string';
}
