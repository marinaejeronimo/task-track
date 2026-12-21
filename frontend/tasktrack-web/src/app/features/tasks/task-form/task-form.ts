import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { catchError, EMPTY, Observable, Subscription, switchMap } from 'rxjs';
import { getErrorMessage } from '../../../core/http/api-error';
import { DateInput } from '../../../shared/date-input';
import { FieldError } from '../../../shared/field-error/field-error';
import { focusFirstInvalid } from '../../../shared/focus-first-invalid';
import { notBlank, notInPast } from '../../../shared/validators';
import { TaskService } from '../task-service';
import { Task, TaskDetails } from '../task.models';

@Component({
  selector: 'app-task-form',
  imports: [ReactiveFormsModule, RouterLink, DateInput, FieldError],
  templateUrl: './task-form.html',
  styleUrl: './task-form.css',
})
export class TaskForm {
  private readonly taskService = inject(TaskService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private savedDueDate: string | null = null;
  private saveRequest: Subscription | undefined;

  /** The task to edit, from the route. Without it, the form creates a task. */
  readonly id = input<string>();

  protected readonly state = signal<'loading' | 'failed' | 'ready'>('ready');
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal('');

  // The same limits as the API.
  protected readonly form = inject(NonNullableFormBuilder).group({
    title: ['', [notBlank, Validators.maxLength(100)]],
    description: ['', Validators.maxLength(1000)],
    dueDate: ['', (control: AbstractControl<string>) => this.validateDueDate(control)],
  });

  constructor() {
    // The router keeps this page when only the id changes, for example with the browser history.
    toObservable(this.id)
      .pipe(
        switchMap((id) => {
          this.reset();
          return id ? this.load(id) : EMPTY;
        }),
        takeUntilDestroyed(),
      )
      .subscribe((task) => {
        this.fill(task);
        this.state.set('ready');
      });
  }

  protected submit(form: HTMLFormElement): void {
    // Enter submits without leaving the field, so a half-typed date was not checked yet.
    this.form.controls.dueDate.updateValueAndValidity();

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      focusFirstInvalid(form);
      return;
    }

    if (!this.isSaving()) {
      this.save();
    }
  }

  /** Forgets everything about the previous task, including a save that is still running. */
  private reset(): void {
    this.saveRequest?.unsubscribe();
    this.isSaving.set(false);
    this.errorMessage.set('');
    this.savedDueDate = null;
    this.form.reset();
    this.state.set('ready');
  }

  private load(id: string): Observable<Task> {
    this.state.set('loading');
    return this.taskService.getTask(id).pipe(
      catchError((error: unknown) => {
        this.errorMessage.set(getErrorMessage(error));
        this.state.set('failed');
        return EMPTY;
      }),
    );
  }

  private fill({ title, description, dueDate }: Task): void {
    this.savedDueDate = dueDate;
    this.form.setValue({ title, description: description ?? '', dueDate: dueDate ?? '' });
  }

  private save(): void {
    const id = this.id();
    const details = this.getDetails();

    this.errorMessage.set('');
    this.isSaving.set(true);
    this.saveRequest = (
      id ? this.taskService.update(id, details) : this.taskService.create(details)
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => void this.router.navigateByUrl('/tasks'),
        error: (error: unknown) => {
          this.errorMessage.set(getErrorMessage(error));
          this.isSaving.set(false);
        },
      });
  }

  /** An overdue task can keep its date, as in the API. */
  private validateDueDate(control: AbstractControl<string>): ValidationErrors | null {
    return control.value === this.savedDueDate ? null : notInPast(control);
  }

  private getDetails(): TaskDetails {
    const { title, description, dueDate } = this.form.getRawValue();
    return {
      title: title.trim(),
      description: description.trim() || null,
      dueDate: dueDate || null,
    };
  }
}
