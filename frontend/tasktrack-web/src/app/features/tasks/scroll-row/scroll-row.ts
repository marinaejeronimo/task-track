import {
  afterEveryRender,
  afterNextRender,
  Component,
  contentChild,
  DestroyRef,
  ElementRef,
  inject,
  input,
  signal,
} from '@angular/core';

/**
 * Adds arrows to a list that scrolls sideways. Mark the list with #items.
 * The arrows appear only when the list has more items than fit.
 */
@Component({
  selector: 'app-scroll-row',
  templateUrl: './scroll-row.html',
  styleUrl: './scroll-row.css',
})
export class ScrollRow {
  /** What the row contains, for the names of the arrows. */
  readonly label = input.required<string>();

  private readonly items = contentChild.required<ElementRef<HTMLElement>>('items');

  protected readonly hasArrows = signal(false);
  protected readonly isAtStart = signal(true);
  protected readonly isAtEnd = signal(true);

  constructor() {
    const destroyRef = inject(DestroyRef);

    // The items can change in any render, and that does not resize the list.
    afterEveryRender({ read: () => this.updateArrows() });

    afterNextRender(() => {
      const items = this.items().nativeElement;
      const update = () => this.updateArrows();
      const resizeObserver = new ResizeObserver(update);
      resizeObserver.observe(items);
      items.addEventListener('scroll', update, { passive: true });
      destroyRef.onDestroy(() => {
        resizeObserver.disconnect();
        items.removeEventListener('scroll', update);
      });
    });
  }

  protected showPrevious(): void {
    if (!this.isAtStart()) {
      this.scrollByPages(-1);
    }
  }

  protected showNext(): void {
    if (!this.isAtEnd()) {
      this.scrollByPages(1);
    }
  }

  private scrollByPages(pages: number): void {
    const items = this.items().nativeElement;
    items.scrollBy({ left: pages * items.clientWidth });
  }

  private updateArrows(): void {
    // Browsers round these numbers differently, so 1px is not a real distance.
    const { scrollLeft, clientWidth, scrollWidth } = this.items().nativeElement;
    this.hasArrows.set(scrollWidth - clientWidth > 1);
    this.isAtStart.set(scrollLeft <= 1);
    this.isAtEnd.set(scrollLeft + clientWidth >= scrollWidth - 1);
  }
}
