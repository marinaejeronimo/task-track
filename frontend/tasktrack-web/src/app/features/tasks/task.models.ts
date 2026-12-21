export type TaskStatus = 'Todo' | 'InProgress' | 'Done';

export interface Task {
  id: string;
  title: string;
  description: string | null;
  /** A date without time, as yyyy-MM-dd. */
  dueDate: string | null;
  status: TaskStatus;
  isOverdue: boolean;
}

/** The fields that the user can type. The API sets the others. */
export type TaskDetails = Pick<Task, 'title' | 'description' | 'dueDate'>;

const TASK_STATUS_LABELS: Readonly<Record<TaskStatus, string>> = {
  Todo: 'To do',
  InProgress: 'In progress',
  Done: 'Done',
};

/** Every status with its label, in the order of the columns. */
export const TASK_STATUSES = Object.entries(TASK_STATUS_LABELS) as [TaskStatus, string][];

/** The same rule as in the API: a task has to be started before it can be done. */
export function isMoveBlocked(from: TaskStatus, to: TaskStatus): boolean {
  return from === 'Todo' && to === 'Done';
}
