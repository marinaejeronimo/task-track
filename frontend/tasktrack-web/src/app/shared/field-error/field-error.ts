import { Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, ValidationErrors } from '@angular/forms';
import { switchMap } from 'rxjs';

/** The validation message of one field. Link the input to it with aria-describedby. */
@Component({
  selector: 'app-field-error',
  template: '{{ message() }}',
  host: { class: 'field-error' },
})
export class FieldError {
  readonly control = input.required<AbstractControl>();
  readonly label = input.required<string>();

  // Form controls are not signals, so their events tell when to compute the message again.
  private readonly changes = toSignal(
    toObservable(this.control).pipe(switchMap((control) => control.events)),
  );

  protected readonly message = computed(() => {
    this.changes();
    const { touched, errors } = this.control();
    return touched && errors ? describe(errors, this.label()) : '';
  });
}

function describe(errors: ValidationErrors, label: string): string {
  if (errors['required']) {
    return `${label} is required.`;
  }

  if (errors['email']) {
    return 'Enter a valid email address.';
  }

  if (errors['incompleteDate']) {
    return 'Enter a complete date or clear the field.';
  }

  if (errors['past']) {
    return `${label} cannot be in the past.`;
  }

  const { minlength, maxlength } = errors as Record<string, { requiredLength: number } | undefined>;
  if (minlength) {
    return `${label} must be at least ${minlength.requiredLength} characters.`;
  }

  if (maxlength) {
    return `${label} must be at most ${maxlength.requiredLength} characters.`;
  }

  return `${label} is not valid.`;
}
