import { PageHarness } from '../../../testing/page-harness.testing';
import { Task } from '../task.models';
import { TaskForm } from './task-form';

const URL = '/api/tasks';

describe('TaskForm', () => {
  let page: PageHarness<TaskForm>;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-03-10T01:00:00Z') });
    page = await PageHarness.create(TaskForm);
  });

  afterEach(() => {
    page.http.verify();
    vi.useRealTimers();
  });

  it.each([
    ['Title', '', 'Title is required.'],
    ['Title', '   ', 'Title is required.'],
    ['Title', 'a'.repeat(101), 'Title must be at most 100 characters.'],
    ['Description', 'a'.repeat(1001), 'Description must be at most 1000 characters.'],
    ['Due date', '2026-03-09', 'Due date cannot be in the past.'],
  ])('submit_Invalid%s_ShowsFieldErrorWithoutRequest (%#)', async (label, value, message) => {
    await page.fill({ Title: 'Pay rent', [label]: value });
    await page.submit();

    page.http.expectNone(URL);
    expect(page.fieldError(label)).toBe(message);
    expect(page.input(label).getAttribute('aria-invalid')).toBe('true');
  });

  it('submit_AllFields_CreatesTaskAndReturnsToList', async () => {
    await page.fill({ Title: 'Pay rent', Description: 'Bank transfer', 'Due date': '2026-03-10' });
    await page.submit();

    const request = page.http.expectOne({ method: 'POST', url: URL });
    expect(request.request.body).toEqual({
      title: 'Pay rent',
      description: 'Bank transfer',
      dueDate: '2026-03-10',
    });
    expect(page.button.disabled).toBe(true);
    request.flush({ id: '1' }, { status: 201, statusText: 'Created' });
    await page.settle();

    expect(page.navigate).toHaveBeenCalledWith('/tasks');
  });

  it('submit_OnlyTitle_SendsNullForEmptyFields', async () => {
    await page.fill({ Title: 'Pay rent' });
    await page.submit();

    const request = page.http.expectOne({ method: 'POST', url: URL });
    expect(request.request.body).toEqual({ title: 'Pay rent', description: null, dueDate: null });
    request.flush({ id: '1' }, { status: 201, statusText: 'Created' });
  });

  it('submit_ApiRejects_ShowsMessageAndKeepsTypedData', async () => {
    await page.fill({ Title: 'Pay rent' });
    await page.submit();

    page.http
      .expectOne(URL)
      .flush(
        { detail: 'Due date cannot be in the past.' },
        { status: 400, statusText: 'Bad Request' },
      );
    await page.settle();

    expect(page.alert).toBe('Due date cannot be in the past.');
    expect(page.input('Title').value).toBe('Pay rent');
    expect(page.button.disabled).toBe(false);
    expect(page.navigate).not.toHaveBeenCalled();
  });

  // The browser gives an empty value for a half-typed date, and only "badInput" tells the truth.
  it('submit_HalfTypedDate_ShowsFieldErrorWithoutRequest', async () => {
    await page.fill({ Title: 'Pay rent' });
    Object.defineProperty(page.input('Due date'), 'validity', { value: { badInput: true } });
    await page.submit();

    page.http.expectNone(URL);
    expect(page.fieldError('Due date')).toBe('Enter a complete date or clear the field.');
  });
});

describe('TaskForm editing', () => {
  const task: Task = {
    id: '1',
    title: 'Pay rent',
    description: 'Bank transfer',
    dueDate: '2026-03-01',
    status: 'InProgress',
    isOverdue: true,
  };
  let page: PageHarness<TaskForm>;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-03-10T01:00:00Z') });
    page = await PageHarness.create(TaskForm, { id: '1' });
  });

  afterEach(() => {
    page.http.verify();
    vi.useRealTimers();
  });

  async function load(): Promise<void> {
    page.http.expectOne({ method: 'GET', url: '/api/tasks/1' }).flush(task);
    await page.settle();
  }

  it('create_WithId_ShowsLoadingThenTheTask', async () => {
    expect(page.element.querySelector('[role=status]')?.textContent).toContain('Loading');
    expect(page.element.querySelector('form')).toBeNull();

    await load();

    expect(page.element.querySelector('h1')?.textContent).toBe('Edit task');
    expect(page.input('Title').value).toBe('Pay rent');
    expect(page.input('Description').value).toBe('Bank transfer');
    expect(page.input('Due date').value).toBe('2026-03-01');
    expect(page.button.textContent.trim()).toBe('Save changes');
  });

  it('create_TaskNotFound_ShowsMessageWithoutForm', async () => {
    page.http
      .expectOne('/api/tasks/1')
      .flush({ detail: 'Task was not found.' }, { status: 404, statusText: 'Not Found' });
    await page.settle();

    expect(page.alert).toBe('Task was not found.');
    expect(page.element.querySelector('form')).toBeNull();
    expect(page.element.querySelector('a[href="/tasks"]')).not.toBeNull();
  });

  it('submit_OverdueTaskWithSameDate_SavesAndReturnsToList', async () => {
    await load();
    await page.fill({ Title: 'Pay the rent', Description: '' });
    await page.submit();

    const request = page.http.expectOne({ method: 'PUT', url: '/api/tasks/1' });
    expect(request.request.body).toEqual({
      title: 'Pay the rent',
      description: null,
      dueDate: '2026-03-01',
    });
    request.flush(task);
    await page.settle();

    expect(page.navigate).toHaveBeenCalledWith('/tasks');
  });

  it('submit_OtherPastDate_ShowsFieldErrorWithoutRequest', async () => {
    await load();
    await page.fill({ 'Due date': '2026-03-02' });
    await page.submit();

    page.http.expectNone({ method: 'PUT', url: '/api/tasks/1' });
    expect(page.fieldError('Due date')).toBe('Due date cannot be in the past.');
  });

  // The router keeps the same page when only the id in the address changes.
  describe('another task opened on the same page', () => {
    const other: Task = {
      ...task,
      id: '2',
      title: 'Read a book',
      description: null,
      dueDate: null,
    };

    async function loadOther(): Promise<void> {
      page.http.expectOne({ method: 'GET', url: '/api/tasks/2' }).flush(other);
      await page.settle();
    }

    it('changeId_TaskLoaded_ShowsAndSavesTheOtherTask', async () => {
      await load();
      await page.setInput('id', '2');
      expect(page.element.querySelector('form')).toBeNull();
      await loadOther();

      expect(page.input('Title').value).toBe('Read a book');
      await page.submit();

      const request = page.http.expectOne({ method: 'PUT', url: '/api/tasks/2' });
      expect(request.request.body).toEqual({
        title: 'Read a book',
        description: null,
        dueDate: null,
      });
      request.flush(other);
    });

    it('changeId_FirstTaskStillLoading_IgnoresTheFirstTask', async () => {
      const first = page.http.expectOne('/api/tasks/1');
      await page.setInput('id', '2');
      await loadOther();

      expect(first.cancelled).toBe(true);
      expect(page.input('Title').value).toBe('Read a book');
    });

    it('changeId_WhileSaving_CancelsTheSaveAndStaysOnTheOtherTask', async () => {
      await load();
      await page.submit();
      const save = page.http.expectOne({ method: 'PUT', url: '/api/tasks/1' });

      await page.setInput('id', '2');
      await loadOther();

      expect(save.cancelled).toBe(true);
      expect(page.button.disabled).toBe(false);
      expect(page.navigate).not.toHaveBeenCalled();
    });

    it('changeId_AfterFailedSave_ClearsTheError', async () => {
      await load();
      await page.submit();
      page.http
        .expectOne({ method: 'PUT', url: '/api/tasks/1' })
        .flush(null, { status: 500, statusText: 'Server Error' });
      await page.settle();
      expect(page.alert).toBe('Something went wrong. Try again.');

      await page.setInput('id', '2');
      await loadOther();

      expect(page.alert).toBe('');
      expect(page.button.disabled).toBe(false);
    });
  });
});
