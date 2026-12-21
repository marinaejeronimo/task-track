import { AbstractControl, ValidationErrors } from '@angular/forms';

/** The same rule as the API: one "@", no spaces, and a dot in the domain. */
const EMAIL_PATTERN = /^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$/;

/** Like Validators.required, but also rejects text made only of spaces. */
export function notBlank(control: AbstractControl<string>): ValidationErrors | null {
  return control.value.trim() ? null : { required: true };
}

export function emailAddress(control: AbstractControl<string>): ValidationErrors | null {
  const email = control.value.trim();
  return !email || EMAIL_PATTERN.test(email) ? null : { email: true };
}

/** For yyyy-MM-dd dates. Today is the UTC date, as in the API. */
export function notInPast(control: AbstractControl<string>): ValidationErrors | null {
  const today = new Date().toISOString().slice(0, 10);
  return !control.value || control.value >= today ? null : { past: true };
}
