import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TaskService } from './task-service';
import { Task } from './task.models';

const task: Task = {
  id: '1',
  title: 'Pay rent',
  description: null,
  dueDate: null,
  status: 'Todo',
  isOverdue: false,
};

describe('TaskService', () => {
  let service: TaskService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TaskService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getTasks_Called_ReturnsAllTasks', () => {
    let result: Task[] | undefined;
    service.getTasks().subscribe((tasks) => (result = tasks));

    http.expectOne({ method: 'GET', url: '/api/tasks' }).flush([task]);

    expect(result).toEqual([task]);
  });

  it('create_Details_PostsThemAndReturnsTask', () => {
    const details = { title: 'Pay rent', description: null, dueDate: null };
    let result: Task | undefined;
    service.create(details).subscribe((created) => (result = created));

    const request = http.expectOne({ method: 'POST', url: '/api/tasks' });
    expect(request.request.body).toEqual(details);
    request.flush(task, { status: 201, statusText: 'Created' });

    expect(result).toEqual(task);
  });

  it('getTask_Id_RequestsThatTask', () => {
    let result: Task | undefined;
    service.getTask('1').subscribe((found) => (result = found));

    http.expectOne({ method: 'GET', url: '/api/tasks/1' }).flush(task);

    expect(result).toEqual(task);
  });

  it('update_Details_PutsThem', () => {
    const details = { title: 'Pay rent', description: 'Today', dueDate: '2026-03-10' };
    service.update('1', details).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/tasks/1' });
    expect(request.request.body).toEqual(details);
    request.flush(task);
  });

  it('changeStatus_NewStatus_PatchesOnlyTheStatus', () => {
    service.changeStatus('1', 'InProgress').subscribe();

    const request = http.expectOne({ method: 'PATCH', url: '/api/tasks/1/status' });
    expect(request.request.body).toEqual({ status: 'InProgress' });
    request.flush(task);
  });

  it('delete_Id_DeletesThatTask', () => {
    service.delete('1').subscribe();

    http
      .expectOne({ method: 'DELETE', url: '/api/tasks/1' })
      .flush(null, { status: 204, statusText: 'No Content' });
  });
});
