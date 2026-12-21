import { DatePipe } from '@angular/common';
import { Component, ElementRef, input, output, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { isMoveBlocked, Task, TASK_STATUSES, TaskStatus } from '../task.models';

@Component({
  selector: 'app-task-card',
  imports: [DatePipe, RouterLink],
  templateUrl: './task-card.html',
  styleUrl: './task-card.css',
})
export class TaskCard {
  readonly task = input.required<Task>();
  readonly disabled = input(false);
  readonly statusChange = output<TaskStatus>();
  readonly deleteRequest = output();

  private readonly statusSelect = viewChild.required<ElementRef<HTMLSelectElement>>('statusSelect');

  protected readonly statuses = TASK_STATUSES;
  protected readonly isMoveBlocked = isMoveBlocked;

  focusStatus(): void {
    this.statusSelect().nativeElement.focus();
  }

  protected chooseStatus(select: HTMLSelectElement): void {
    const status = select.value as TaskStatus;
    // Shows the saved status until the API accepts the new one, so a failure needs no undo.
    select.value = this.task().status;
    this.statusChange.emit(status);
  }
}
