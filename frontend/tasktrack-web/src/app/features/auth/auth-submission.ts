import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { finalize, Observable } from 'rxjs';
import { User } from '../../core/auth/auth.models';
import { getErrorMessage, getRetryAfterSeconds } from '../../core/http/api-error';
import { AttemptLimit } from './attempt-limit';

/** What login and register have in common: loading, error and too-many-attempts states. */
@Injectable()
export class AuthSubmission {
  private readonly router = inject(Router);
  private readonly limit = inject(AttemptLimit);
  private readonly loading = signal(false);
  private readonly error = signal('');

  readonly isLoading = this.loading.asReadonly();
  readonly secondsLeft = this.limit.secondsLeft;
  readonly isBlocked = computed(() => this.loading() || this.limit.isActive());
  readonly errorMessage = computed(() => this.limit.message() || this.error());

  run(request: Observable<User>): void {
    this.error.set('');
    this.loading.set(true);
    request.pipe(finalize(() => this.loading.set(false))).subscribe({
      next: () => void this.router.navigateByUrl('/tasks'),
      error: (error: unknown) => this.fail(error),
    });
  }

  private fail(error: unknown): void {
    const message = getErrorMessage(error);
    const retryAfter = getRetryAfterSeconds(error);
    if (retryAfter === null) {
      this.error.set(message);
    } else {
      this.limit.start(retryAfter, message);
    }
  }
}
