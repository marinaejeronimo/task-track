import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { authInterceptor } from '../core/auth/auth-interceptor';

/** Drives a page as a user would, through labels, buttons and visible text. */
export class PageHarness<T> {
  readonly http = TestBed.inject(HttpTestingController);
  readonly navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

  private constructor(private readonly fixture: ComponentFixture<T>) {}

  static async create<T>(
    page: Type<T>,
    inputs: Record<string, unknown> = {},
  ): Promise<PageHarness<T>> {
    localStorage.clear();
    supportDialogs();
    supportResizeObserver();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    return PageHarness.open(page, inputs);
  }

  /** Opens a page in the app that is already running, as the router does after leaving another one. */
  static async open<T>(
    page: Type<T>,
    inputs: Record<string, unknown> = {},
  ): Promise<PageHarness<T>> {
    const fixture = TestBed.createComponent(page);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    const harness = new PageHarness(fixture);
    await harness.settle();
    return harness;
  }

  get button(): HTMLButtonElement {
    return this.element.querySelector<HTMLButtonElement>('button[type=submit]')!;
  }

  /** The confirmation dialog, only while it is open. */
  get dialog(): HTMLDialogElement | null {
    return this.element.querySelector<HTMLDialogElement>('dialog[open]');
  }

  get alert(): string | undefined {
    return this.element.querySelector('[role=alert]')?.textContent.trim();
  }

  input(label: string): HTMLInputElement {
    const labels = Array.from(this.element.querySelectorAll('label'));
    return labels.find((element) => element.textContent.trim() === label)!
      .control as HTMLInputElement;
  }

  /** The validation message that assistive technology announces for the field. */
  fieldError(label: string): string | undefined {
    const id = this.input(label).getAttribute('aria-describedby')!.split(' ').at(-1);
    return this.element.querySelector(`#${id}`)?.textContent.trim();
  }

  async fill(values: Record<string, string>): Promise<void> {
    for (const [label, value] of Object.entries(values)) {
      const input = this.input(label);
      input.value = value;
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new Event('blur'));
    }
    await this.settle();
  }

  async submit(): Promise<void> {
    this.button.click();
    await this.settle();
  }

  /** Clicks a button by its accessible name. */
  async click(name: string, container: Element = this.element): Promise<void> {
    this.buttonNamed(name, container)!.click();
    await this.settle();
  }

  buttonNamed(name: string, container: Element = this.element): HTMLButtonElement | undefined {
    return Array.from(container.querySelectorAll('button')).find(
      (button) => (button.getAttribute('aria-label') ?? button.textContent.trim()) === name,
    );
  }

  /** Changes an input of the page, as the router does when only the route parameter changes. */
  async setInput(name: string, value: unknown): Promise<void> {
    this.fixture.componentRef.setInput(name, value);
    await this.settle();
  }

  /** Leaves the page, as the router does when another page opens. */
  leave(): void {
    this.fixture.destroy();
  }

  async settle(): Promise<void> {
    await this.fixture.whenStable();
  }

  get element(): HTMLElement {
    return this.fixture.nativeElement as HTMLElement;
  }
}

/** jsdom has the dialog element, but not the methods that open and close it. */
function supportDialogs(): void {
  HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
    this.open = true;
  };
  HTMLDialogElement.prototype.close = function (this: HTMLDialogElement) {
    this.open = false;
    this.dispatchEvent(new Event('close'));
  };
}

/** jsdom has no layout, so nothing is ever resized. */
function supportResizeObserver(): void {
  globalThis.ResizeObserver = class {
    observe(): void {}
    unobserve(): void {}
    disconnect(): void {}
  };
}
