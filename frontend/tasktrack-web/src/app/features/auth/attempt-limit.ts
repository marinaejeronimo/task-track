import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';

/** The wait after a 429. Shared by login and register, because the API limits them together. */
@Injectable({ providedIn: 'root' })
export class AttemptLimit {
  private readonly remaining = signal(0);
  private readonly text = signal('');
  private timer: ReturnType<typeof setInterval> | undefined;

  readonly secondsLeft = this.remaining.asReadonly();
  readonly isActive = computed(() => this.remaining() > 0);
  readonly message = computed(() => (this.isActive() ? this.text() : ''));

  constructor() {
    inject(DestroyRef).onDestroy(() => clearInterval(this.timer));
  }

  start(seconds: number, message: string): void {
    // Compares with the clock, because browsers slow down timers in background tabs.
    const end = Date.now() + seconds * 1000;
    clearInterval(this.timer);
    this.text.set(message);
    this.remaining.set(seconds);
    this.timer = setInterval(() => {
      this.remaining.set(Math.max(0, Math.ceil((end - Date.now()) / 1000)));
      if (!this.isActive()) {
        clearInterval(this.timer);
      }
    }, 1000);
  }
}
