import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth-service';
import { FieldError } from '../../../shared/field-error/field-error';
import { focusFirstInvalid } from '../../../shared/focus-first-invalid';
import { emailAddress, notBlank } from '../../../shared/validators';
import { AuthSubmission } from '../auth-submission';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  providers: [AuthSubmission],
  templateUrl: './login.html',
  styleUrl: '../auth-page.css',
})
export class Login {
  private readonly authService = inject(AuthService);
  protected readonly submission = inject(AuthSubmission);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [notBlank, emailAddress]],
    password: ['', Validators.required],
  });

  protected submit(form: HTMLFormElement): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      focusFirstInvalid(form);
      return;
    }

    if (!this.submission.isBlocked()) {
      this.submission.run(this.authService.login(this.form.getRawValue()));
    }
  }
}
