import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { catchError, Observable, throwError } from 'rxjs';
import { AccountCreatedError } from '../../../core/auth/account-created-error';
import { User } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth-service';
import { FieldError } from '../../../shared/field-error/field-error';
import { focusFirstInvalid } from '../../../shared/focus-first-invalid';
import { emailAddress, notBlank } from '../../../shared/validators';
import { AuthSubmission } from '../auth-submission';

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  providers: [AuthSubmission],
  templateUrl: './register.html',
  styleUrl: '../auth-page.css',
})
export class Register {
  private readonly authService = inject(AuthService);
  protected readonly submission = inject(AuthSubmission);
  protected readonly accountCreated = signal(false);

  // The same limits as the API.
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [notBlank, Validators.maxLength(100)]],
    email: ['', [notBlank, emailAddress, Validators.maxLength(254)]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected submit(form: HTMLFormElement): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      focusFirstInvalid(form);
      return;
    }

    if (!this.submission.isBlocked()) {
      this.submission.run(this.register());
    }
  }

  private register(): Observable<User> {
    return this.authService.register(this.form.getRawValue()).pipe(
      catchError((error: unknown) => {
        if (error instanceof AccountCreatedError) {
          this.accountCreated.set(true);
          // The cause can be a 429, and the login page has to wait too.
          return throwError(() => error.cause);
        }

        return throwError(() => error);
      }),
    );
  }
}
