/** Moves the focus to the first field with an error, so keyboard and screen reader users find it. */
export function focusFirstInvalid(form: HTMLFormElement): void {
  form.querySelector<HTMLElement>('.ng-invalid[formControlName]')?.focus();
}
