import { PageHarness } from '../../../testing/page-harness.testing';
import { Task } from '../task.models';
import { TaskList } from './task-list';

const rent: Task = {
  id: '1',
  title: 'Pay rent',
  description: 'Bank transfer',
  dueDate: '2026-03-09',
  status: 'InProgress',
  isOverdue: true,
};
const book: Task = {
  id: '2',
  title: 'Read a book',
  description: null,
  dueDate: null,
  status: 'Todo',
  isOverdue: false,
};

describe('TaskList', () => {
  let page: PageHarness<TaskList>;

  beforeEach(async () => {
    page = await PageHarness.create(TaskList);
  });

  afterEach(() => page.http.verify());

  function items(): string[] {
    return Array.from(page.element.querySelectorAll('li')).map((item) => item.textContent);
  }

  function item(title: string): string {
    return items().find((text) => text.includes(title))!;
  }

  /** The list on the card that shows and changes the status of the task. */
  function statusOf(title: string): HTMLSelectElement {
    return page.element.querySelector(`select[aria-label="Status of ${title}"]`)!;
  }

  /** The status that the user reads on the card. */
  function shownStatus(title: string): string {
    return statusOf(title).selectedOptions[0].text.trim();
  }

  async function chooseStatus(title: string, label: string): Promise<void> {
    const select = statusOf(title);
    const options = Array.from(select.options);
    select.selectedIndex = options.findIndex((option) => option.text.trim() === label);
    select.dispatchEvent(new Event('change'));
    await page.settle();
  }

  /** The columns from left to right, with the titles of their tasks. */
  function columns(): Record<string, string[]> {
    const sections = Array.from(page.element.querySelectorAll('section'));
    return Object.fromEntries(
      sections.map((section) => [
        section.querySelector('h2')!.textContent.trim(),
        Array.from(section.querySelectorAll('li h3')).map((title) => title.textContent),
      ]),
    );
  }

  it('create_WhileLoading_ShowsLoadingThenTasks', async () => {
    const request = page.http.expectOne('/api/tasks');
    expect(page.element.querySelector('[role=status]')?.textContent).toContain('Loading');

    request.flush([rent, book]);
    await page.settle();

    expect(page.element.querySelector('[role=status]')?.textContent.trim()).toBe('');
    expect(items()).toHaveLength(2);
    expect(item('Pay rent')).toBeDefined();
    expect(item('Pay rent')).toContain('Bank transfer');
    expect(item('Pay rent')).toContain('Mar 9, 2026');
    expect(shownStatus('Pay rent')).toBe('In progress');
  });

  it('create_OverdueTask_ShowsBadgeOnlyOnThatTask', async () => {
    page.http.expectOne('/api/tasks').flush([rent, book]);
    await page.settle();

    expect(item('Pay rent')).toContain('Overdue');
    expect(item('Read a book')).not.toContain('Overdue');
  });

  it('create_TitleWithHtml_ShowsItAsText', async () => {
    page.http.expectOne('/api/tasks').flush([{ ...book, title: '<img src=x>' }]);
    await page.settle();

    expect(items()[0]).toContain('<img src=x>');
    expect(page.element.querySelector('img')).toBeNull();
  });

  it('create_NoTasks_ShowsEmptyMessageAndNewTaskLink', async () => {
    page.http.expectOne('/api/tasks').flush([]);
    await page.settle();

    expect(page.element.textContent).toContain('You have no tasks yet.');
    expect(page.element.querySelector('a[href="/tasks/new"]')?.textContent).toContain('New task');
  });

  it('create_RequestFails_ShowsErrorAndTryAgainLoadsTasks', async () => {
    page.http.expectOne('/api/tasks').flush(null, { status: 500, statusText: 'Server Error' });
    await page.settle();

    expect(page.alert).toContain('Something went wrong. Try again.');
    const buttons = Array.from(page.element.querySelectorAll('button'));
    buttons.find((button) => button.textContent.trim() === 'Try again')!.click();
    await page.settle();
    page.http.expectOne('/api/tasks').flush([book]);
    await page.settle();

    expect(page.alert ?? '').toBe('');
    expect(items()).toHaveLength(1);
  });

  describe('with tasks', () => {
    const done: Task = { ...book, id: '3', title: 'Buy milk', status: 'Done' };
    const changedElsewhere =
      'This task was changed or deleted somewhere else. The list is now up to date.';

    beforeEach(async () => {
      page.http.expectOne('/api/tasks').flush([rent, book, done]);
      await page.settle();
    });

    it('create_AllStatuses_SeparatesTasksInOneColumnPerStatus', () => {
      expect(Object.entries(columns())).toEqual([
        ['To do', ['Read a book']],
        ['In progress', ['Pay rent']],
        ['Done', ['Buy milk']],
      ]);
    });

    it('changeStatus_Saved_MovesTaskToItsNewColumnWithTheFocus', async () => {
      await chooseStatus('Read a book', 'In progress');
      page.http.expectOne('/api/tasks/2/status').flush({ ...book, status: 'InProgress' });
      await page.settle();

      expect(columns()).toEqual({
        'To do': [],
        'In progress': ['Pay rent', 'Read a book'],
        Done: ['Buy milk'],
      });
      expect(page.element.querySelector('section')?.textContent).toContain('No tasks.');
      expect(document.activeElement?.getAttribute('aria-label')).toBe('Status of Read a book');
    });

    it('create_Tasks_LinksEachTaskToItsEditPage', () => {
      const link = page.element.querySelector('a[href="/tasks/1/edit"]');

      expect(link?.getAttribute('aria-label')).toBe('Edit Pay rent');
    });

    it('create_Tasks_OffersEveryStatusOnEachTask', () => {
      for (const { title } of [rent, book, done]) {
        const labels = Array.from(statusOf(title).options, (option) => option.text.trim());
        expect(labels).toEqual(['To do', 'In progress', 'Done']);
      }
    });

    it('create_Tasks_DisablesOnlyDoneOnTheToDoTask', () => {
      const disabledOn = ({ title }: Task) =>
        Array.from(statusOf(title).options)
          .filter((option) => option.disabled)
          .map((option) => option.text.trim());

      expect(disabledOn(book)).toEqual(['Done']);
      expect(disabledOn(rent)).toEqual([]);
      expect(disabledOn(done)).toEqual([]);
    });

    it('changeStatus_FromToDoToInProgress_ThenOffersDone', async () => {
      await chooseStatus('Read a book', 'In progress');
      page.http.expectOne('/api/tasks/2/status').flush({ ...book, status: 'InProgress' });
      await page.settle();

      expect(Array.from(statusOf('Read a book').options).at(-1)!.disabled).toBe(false);
    });

    it.each([
      [book, 'InProgress', 'In progress'],
      [rent, 'Todo', 'To do'],
      [rent, 'Done', 'Done'],
      [done, 'Todo', 'To do'],
      [done, 'InProgress', 'In progress'],
    ] as const)('changeStatus_AllowedMove_UpdatesTheTask (%#)', async (task, status, label) => {
      await chooseStatus(task.title, label);

      const request = page.http.expectOne({ method: 'PATCH', url: `/api/tasks/${task.id}/status` });
      expect(request.request.body).toEqual({ status });
      expect(statusOf(task.title).disabled).toBe(true);
      request.flush({ ...task, status, isOverdue: false });
      await page.settle();

      expect(items()).toHaveLength(3);
      expect(columns()[label]).toContain(task.title);
      expect(shownStatus(task.title)).toBe(label);
      expect(item(task.title)).not.toContain('Overdue');
    });

    it.each([404, 409])(
      'changeStatus_ChangedElsewhere_ReloadsListAndExplains (%i)',
      async (status) => {
        await chooseStatus('Read a book', 'In progress');
        page.http.expectOne('/api/tasks/2/status').flush(null, { status, statusText: 'Error' });
        await page.settle();

        page.http.expectOne('/api/tasks').flush([rent]);
        await page.settle();

        expect(page.alert).toBe(changedElsewhere);
        expect(items()).toHaveLength(1);
      },
    );

    it('changeStatus_RefusedByTheApi_ReloadsListAndSaysTheMoveIsNotAllowed', async () => {
      await chooseStatus('Pay rent', 'To do');
      page.http
        .expectOne('/api/tasks/1/status')
        .flush(null, { status: 400, statusText: 'Bad Request' });
      await page.settle();

      page.http.expectOne('/api/tasks').flush([rent, book, done]);
      await page.settle();

      expect(page.alert).toBe('This status change is not allowed. The list is now up to date.');
      expect(shownStatus('Pay rent')).toBe('In progress');
    });

    it('changeStatus_ServerFails_ShowsErrorAndTheUnchangedStatus', async () => {
      await chooseStatus('Read a book', 'In progress');
      page.http
        .expectOne('/api/tasks/2/status')
        .flush(null, { status: 500, statusText: 'Server Error' });
      await page.settle();

      expect(page.alert).toBe('Something went wrong. Try again.');
      expect(items()).toHaveLength(3);
      expect(shownStatus('Read a book')).toBe('To do');
      expect(statusOf('Read a book').disabled).toBe(false);
    });

    // afterEach also checks that a page that is gone sends no other request, such as a reload.
    it.each([200, 409, 500])(
      'changeStatus_PageLeftWhileSaving_StillSavesTheChange (%i)',
      async (status) => {
        await chooseStatus('Read a book', 'In progress');
        const request = page.http.expectOne('/api/tasks/2/status');
        page.leave();

        expect(request.cancelled).toBe(false);
        request.flush({ ...book, status: 'InProgress' }, { status, statusText: 'Any' });
      },
    );

    it.each([200, 500])(
      'create_WhileAStatusChangeIsStillSaving_LoadsTheListAfterIt (%i)',
      async (status) => {
        await chooseStatus('Read a book', 'In progress');
        const request = page.http.expectOne('/api/tasks/2/status');
        page.leave();
        page = await PageHarness.open(TaskList);

        page.http.expectNone('/api/tasks');
        expect(page.element.querySelector('[role=status]')?.textContent).toContain('Loading');
        const changed: Task = { ...book, status: 'InProgress' };
        request.flush(changed, { status, statusText: 'Any' });
        await page.settle();

        page.http.expectOne('/api/tasks').flush([changed]);
        await page.settle();
        expect(columns()['In progress']).toEqual(['Read a book']);
      },
    );

    it('create_WhileADeleteIsStillRunning_LoadsTheListAfterIt', async () => {
      await page.click('Delete Pay rent');
      await page.click('Delete', page.dialog!);
      const request = page.http.expectOne('/api/tasks/1');
      page.leave();
      page = await PageHarness.open(TaskList);

      page.http.expectNone('/api/tasks');
      request.flush(null, { status: 204, statusText: 'No Content' });
      await page.settle();

      page.http.expectOne('/api/tasks').flush([book]);
      await page.settle();
      expect(items()).toHaveLength(1);
    });

    it('delete_PageLeftWhileDeleting_StillDeletesTheTask', async () => {
      await page.click('Delete Pay rent');
      await page.click('Delete', page.dialog!);
      const request = page.http.expectOne('/api/tasks/1');
      page.leave();

      expect(request.cancelled).toBe(false);
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('delete_Clicked_AsksForConfirmationWithoutRequest', async () => {
      await page.click('Delete Pay rent');

      page.http.expectNone('/api/tasks/1');
      expect(page.dialog?.textContent).toContain('Pay rent');
    });

    it('delete_Cancelled_KeepsTheTask', async () => {
      await page.click('Delete Pay rent');
      await page.click('Cancel', page.dialog!);

      page.http.expectNone('/api/tasks/1');
      expect(page.dialog).toBeNull();
      expect(items()).toHaveLength(3);
    });

    it('delete_Confirmed_RemovesTheTaskAndMovesFocusToTheHeading', async () => {
      await page.click('Delete Pay rent');
      await page.click('Delete', page.dialog!);

      page.http
        .expectOne({ method: 'DELETE', url: '/api/tasks/1' })
        .flush(null, { status: 204, statusText: 'No Content' });
      await page.settle();

      expect(page.dialog).toBeNull();
      expect(items()).toHaveLength(2);
      expect(document.activeElement?.textContent).toBe('My tasks');
    });

    it('delete_AlreadyDeletedElsewhere_ReloadsListAndExplains', async () => {
      await page.click('Delete Pay rent');
      await page.click('Delete', page.dialog!);

      page.http.expectOne('/api/tasks/1').flush(null, { status: 404, statusText: 'Not Found' });
      await page.settle();
      page.http.expectOne('/api/tasks').flush([book]);
      await page.settle();

      expect(page.alert).toBe(changedElsewhere);
      expect(items()).toHaveLength(1);
    });

    describe('title filter', () => {
      const label = 'Filter by title';

      it('filter_PartOfATitle_ShowsOnlyMatchingTasksWithoutRequest', async () => {
        await page.fill({ [label]: 'rent' });

        page.http.expectNone(() => true);
        expect(columns()).toEqual({ 'To do': [], 'In progress': ['Pay rent'], Done: [] });
      });

      it.each(['READ', '  book  ', 'réad'])(
        'filter_CaseSpacesOrAccentsDiffer_StillMatches (%s)',
        async (text) => {
          await page.fill({ [label]: text });

          expect(items()).toHaveLength(1);
          expect(item('Read a book')).toBeDefined();
        },
      );

      it('filter_NoTitleMatches_ExplainsWithoutColumns', async () => {
        await page.fill({ [label]: 'holiday' });

        expect(columns()).toEqual({});
        expect(page.element.querySelector('[role=status]')?.textContent.trim()).toBe(
          'No tasks match this title.',
        );
      });

      it('filter_Cleared_ShowsAllTasksAgain', async () => {
        await page.fill({ [label]: 'rent' });
        await page.fill({ [label]: '' });

        expect(items()).toHaveLength(3);
      });

      it('changeStatus_WithFilter_KeepsTheFilter', async () => {
        await page.fill({ [label]: 'book' });
        await chooseStatus('Read a book', 'In progress');
        page.http.expectOne('/api/tasks/2/status').flush({ ...book, status: 'InProgress' });
        await page.settle();

        expect(page.input(label).value).toBe('book');
        expect(columns()).toEqual({ 'To do': [], 'In progress': ['Read a book'], Done: [] });
      });
    });

    // On narrow screens the tasks of each status sit side by side, in a row with its own arrows.
    describe('row arrows', () => {
      const previous = 'Show previous To do tasks';
      const next = 'Show next To do tasks';
      const pageWidth = 300;
      let scrolls: { row: string; left: number }[];

      beforeEach(() => {
        // jsdom has no layout, so it cannot scroll.
        scrolls = [];
        Element.prototype.scrollBy = function (this: Element, options?: unknown) {
          const row = this.closest('section')!.querySelector('h2')!.textContent;
          scrolls.push({ row, left: (options as ScrollToOptions).left! });
        } as typeof Element.prototype.scrollBy;
      });

      /** Gives the "To do" row three pages of tasks and shows one of them, as a swipe does. */
      async function showPage(index: number): Promise<void> {
        const row = page.element.querySelector('section ul')!;
        const layout = {
          clientWidth: pageWidth,
          scrollWidth: 3 * pageWidth,
          scrollLeft: index * pageWidth,
        };
        for (const [name, value] of Object.entries(layout)) {
          Object.defineProperty(row, name, { value, configurable: true });
        }
        row.dispatchEvent(new Event('scroll'));
        await page.settle();
      }

      // Not the "disabled" attribute, because it would drop the keyboard focus at the last task.
      function isDisabled(name: string): boolean {
        return page.buttonNamed(name)!.getAttribute('aria-disabled') === 'true';
      }

      it('row_TooManyTasksToFit_ShowsArrowsOnlyInThatRow', async () => {
        expect(page.buttonNamed(next)).toBeUndefined();

        await showPage(0);

        expect(page.buttonNamed(previous)).toBeDefined();
        expect(page.buttonNamed(next)).toBeDefined();
        expect(page.buttonNamed('Show next In progress tasks')).toBeUndefined();
      });

      it('row_AtTheStart_DisablesOnlyThePreviousArrow', async () => {
        await showPage(0);

        expect(isDisabled(previous)).toBe(true);
        expect(isDisabled(next)).toBe(false);
      });

      it('next_Clicked_MovesOnlyThatRowForward', async () => {
        await showPage(0);
        await page.click(next);

        expect(scrolls).toEqual([{ row: 'To do', left: pageWidth }]);
      });

      it('previous_AfterSwipingToTheEnd_MovesTheRowBack', async () => {
        await showPage(2);
        expect(isDisabled(previous)).toBe(false);
        expect(isDisabled(next)).toBe(true);

        await page.click(previous);

        expect(scrolls).toEqual([{ row: 'To do', left: -pageWidth }]);
      });

      it('arrows_AtTheEnds_DoNothing', async () => {
        await showPage(0);
        await page.click(previous);
        await showPage(2);
        await page.click(next);

        expect(scrolls).toEqual([]);
      });
    });
  });
});
