import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Task, TaskDetails, TaskStatus } from './task.models';

const TASKS_URL = '/api/tasks';

@Injectable({ providedIn: 'root' })
export class TaskService {
  private readonly http = inject(HttpClient);

  getTasks(): Observable<Task[]> {
    return this.http.get<Task[]>(TASKS_URL);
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
    return this.http.patch<Task>(`${getTaskUrl(id)}/status`, { status });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(getTaskUrl(id));
  }
}

/** The id can come from the address bar, so it must not be able to change the path. */
function getTaskUrl(id: string): string {
  return `${TASKS_URL}/${encodeURIComponent(id)}`;
}
