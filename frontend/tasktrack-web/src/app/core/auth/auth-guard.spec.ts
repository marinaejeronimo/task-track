import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { authGuard } from './auth-guard';
import { AuthService } from './auth-service';

@Component({ template: 'Tasks page' })
class TasksPage {}

@Component({ template: 'Login page' })
class LoginPage {}

describe('authGuard', () => {
  const authService = { isAuthenticated: vi.fn<() => boolean>() };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'tasks', component: TasksPage, canActivate: [authGuard] },
          { path: 'login', component: LoginPage },
        ]),
        { provide: AuthService, useValue: authService },
      ],
    });
  });

  it('navigate_Authenticated_OpensPage', async () => {
    authService.isAuthenticated.mockReturnValue(true);

    const harness = await RouterTestingHarness.create('/tasks');

    expect(TestBed.inject(Router).url).toBe('/tasks');
    expect(harness.routeNativeElement?.textContent).toBe('Tasks page');
  });

  it('navigate_NotAuthenticated_RedirectsToLogin', async () => {
    authService.isAuthenticated.mockReturnValue(false);

    const harness = await RouterTestingHarness.create('/tasks');

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toBe('Login page');
  });
});
