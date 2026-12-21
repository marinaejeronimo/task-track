import { HttpErrorResponse } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AsyncSubject, finalize, Observable } from 'rxjs';
import { getErrorMessage } from '../../../core/http/api-error';
import { ConfirmDialog } from '../../../shared/confirm-dialog/confirm-dialog';
import { ScrollRow } from '../scroll-row/scroll-row';
import { TaskCard } from '../task-card/task-card';
import { TaskService } from '../task-service';
import { Task, TASK_STATUSES, TaskStatus } from '../task.models';

const CHANGED_ELSEWHERE =
  'This task was changed or deleted somewhere else. The list is now up to date.';

/** The failures that mean that the list may be out of date, with what to tell the user. */
const OUTDATED_LIST_MESSAGES: Readonly<Record<number, string>> = {
  400: 'This status change is not allowed. The list is now up to date.',
  404: CHANGED_ELSEWHERE,
  409: CHANGED_ELSEWHERE,
};

@Component({
  selector: 'app-task-list',
  imports: [RouterLink, TaskCard, ConfirmDialog, ScrollRow],
  templateUrl: './task-list.html',
  styleUrl: './task-list.css',
})
export class TaskList {
  private readonly taskService = inject(TaskService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly cards = viewChildren(TaskCard);
  private readonly loading = signal(false);

  private readonly tasks = signal<Task[]>([]);
  protected readonly titleFilter = signal('');
  protected readonly taskToDelete = signal<Task | null>(null);
  protected readonly isSaving = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly errorMessage = signal('');

  private readonly visibleTasks = computed(() => {
    const text = toSearchText(this.titleFilter());
    return this.tasks().filter((task) => toSearchText(task.title).includes(text));
  });

  /** One column per status. Without tasks to show, the message is enough. */
  protected readonly columns = computed(() => {
    const tasks = this.visibleTasks();
    return tasks.length > 0
      ? TASK_STATUSES.map(([status, label]) => ({
          status,
          label,
          tasks: tasks.filter((task) => task.status === status),
        }))
      : [];
  });

  protected readonly statusMessage = computed(() => {
    if (this.loading()) {
      return 'Loading tasks…';
    }

    if (this.loadFailed() || this.visibleTasks().length > 0) {
      return '';
    }

    return this.tasks().length > 0 ? 'No tasks match this title.' : 'You have no tasks yet.';
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.tasks.set([]);
    this.errorMessage.set('');
    this.loadFailed.set(false);
    this.loading.set(true);
    this.taskService
      .getTasks()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tasks) => {
          this.tasks.set(tasks);
          this.loading.set(false);
        },
        error: (error: unknown) => {
          this.errorMessage.set(getErrorMessage(error));
          this.loadFailed.set(true);
          this.loading.set(false);
        },
      });
  }

  protected changeStatus(task: Task, status: TaskStatus): void {
    this.save(this.taskService.changeStatus(task.id, status), (changed) => {
      this.replace(changed);
      this.focusCard(changed.id);
    });
  }

  protected delete(task: Task): void {
    this.save(this.taskService.delete(task.id), () => {
      this.tasks.update((tasks) => tasks.filter(({ id }) => id !== task.id));
      // The focused button is gone, so keyboard users continue from the top of the list.
      this.heading().nativeElement.focus();
    });
  }

  private replace(changed: Task): void {
    this.tasks.update((tasks) => tasks.map((task) => (task.id === changed.id ? changed : task)));
  }

  /** The card moved to another column, which removed the focused button from the page. */
  private focusCard(id: string): void {
    afterNextRender(
      () =>
        this.cards()
          .find((card) => card.task().id === id)
          ?.focusStatus(),
      { injector: this.injector },
    );
  }

  private save<T>(request: Observable<T>, onSuccess: (result: T) => void): void {
    this.errorMessage.set('');
    this.isSaving.set(true);
    // The subject keeps the request running when the user leaves, because only the page stops listening.
    const response = new AsyncSubject<T>();
    request.subscribe(response);
    response
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.isSaving.set(false)),
      )
      .subscribe({ next: onSuccess, error: (error: unknown) => this.handleSaveError(error) });
  }

  private handleSaveError(error: unknown): void {
    const outdatedMessage =
      error instanceof HttpErrorResponse ? OUTDATED_LIST_MESSAGES[error.status] : undefined;
    if (outdatedMessage) {
      this.load();
    }
    this.errorMessage.set(outdatedMessage ?? getErrorMessage(error));
  }
}

/** Ignores capital letters, accents and outer spaces: "medico" finds "Médico". */
function toSearchText(text: string): string {
  return text
    .trim()
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();
}
