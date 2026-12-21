import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { BehaviorSubject, defer, finalize, first, Observable, switchMap } from 'rxjs';
import { Task, TaskDetails, TaskStatus } from './task.models';

const TASKS_URL = '/api/tasks';

@Injectable({ providedIn: 'root' })
export class TaskService {
  private readonly http = inject(HttpClient);
  private readonly runningChanges = new BehaviorSubject(0);

  /** Waits for the changes still being saved, because the list would not have them yet. */
  getTasks(): Observable<Task[]> {
    return this.runningChanges.pipe(
      first((count) => count === 0),
      switchMap(() => this.http.get<Task[]>(TASKS_URL)),
    );
  }

  getTask(id: string): Observable<Task> {
    return this.http.get<Task>(getTaskUrl(id));
  }

  create(details: TaskDetails): Observable<Task> {
    return this.http.post<Task>(TASKS_URL, details);
  }

  update(id: string, details: TaskDetails): Observable<Task> {
    return this.http.put<Task>(getTaskUrl(id), details);
  }

  changeStatus(id: string, status: TaskStatus): Observable<Task> {
    return this.track(this.http.patch<Task>(`${getTaskUrl(id)}/status`, { status }));
  }

  delete(id: string): Observable<void> {
    return this.track(this.http.delete<void>(getTaskUrl(id)));
  }

  /** Counts a change that keeps running after the user leaves the list. */
  private track<T>(change: Observable<T>): Observable<T> {
    return defer(() => {
      this.runningChanges.next(this.runningChanges.value + 1);
      return change.pipe(finalize(() => this.runningChanges.next(this.runningChanges.value - 1)));
    });
  }
}

/** The id can come from the address bar, so it must not be able to change the path. */
function getTaskUrl(id: string): string {
  return `${TASKS_URL}/${encodeURIComponent(id)}`;
}
