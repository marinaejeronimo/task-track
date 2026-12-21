import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { AuthService } from './core/auth/auth-service';

describe('App', () => {
  const authService = {
    currentUser: signal({ id: '1', email: 'jane@example.com', name: 'Jane Doe' }),
    isAuthenticated: vi.fn<() => boolean>(),
    restoreSession: vi.fn(),
    logout: vi.fn(),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: authService }],
    });
  });

  async function create(isAuthenticated: boolean): Promise<ComponentFixture<App>> {
    authService.isAuthenticated.mockReturnValue(isAuthenticated);
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture;
  }

  it('create_LoggedIn_RestoresSessionAndShowsUserAndLogOut', async () => {
    const element = (await create(true)).nativeElement as HTMLElement;

    expect(authService.restoreSession).toHaveBeenCalledOnce();
    expect(element.querySelector('header')?.textContent).toContain('Jane Doe');
    element.querySelector<HTMLButtonElement>('header button')!.click();
    expect(authService.logout).toHaveBeenCalledOnce();
  });

  it('create_NotLoggedIn_HidesLogOut', async () => {
    const element = (await create(false)).nativeElement as HTMLElement;

    expect(element.querySelector('header button')).toBeNull();
    expect(element.querySelector('router-outlet')).not.toBeNull();
  });
});
