import { Directive, ElementRef, inject } from '@angular/core';
import { NG_VALIDATORS, ValidationErrors, Validator } from '@angular/forms';

/**
 * Rejects a half-typed date. The browser reports it as an empty value, without an input event,
 * so the date would be lost silently.
 */
@Directive({
  selector: 'input[type=date][formControlName]',
  providers: [{ provide: NG_VALIDATORS, useExisting: DateInput, multi: true }],
  host: { '(blur)': 'validateAgain()' },
})
export class DateInput implements Validator {
  private readonly input = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;

  protected validateAgain: () => void = () => undefined;

  validate(): ValidationErrors | null {
    return this.input.validity.badInput ? { incompleteDate: true } : null;
  }

  registerOnValidatorChange(onChange: () => void): void {
    this.validateAgain = onChange;
  }
}
