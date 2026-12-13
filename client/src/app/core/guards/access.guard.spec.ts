import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { AuthService } from '../services/auth.service';
import { adminGuard, libraryGuard } from './access.guard';

describe('libraryGuard / adminGuard', () => {
  let authService: {
    canBrowse: ReturnType<typeof vi.fn>;
    isAuthenticated: ReturnType<typeof vi.fn>;
    isAdmin: ReturnType<typeof vi.fn>;
  };
  let router: Router;

  beforeEach(() => {
    authService = { canBrowse: vi.fn(), isAuthenticated: vi.fn(), isAdmin: vi.fn() };
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: authService }]
    });
    router = TestBed.inject(Router);
  });

  function run(guard: typeof libraryGuard) {
    return TestBed.runInInjectionContext(() => guard({} as any, { url: '/' } as any));
  }

  it('libraryGuard lets anyone who may browse through (guests included)', () => {
    authService.canBrowse.mockReturnValue(true);
    authService.isAuthenticated.mockReturnValue(false);

    expect(run(libraryGuard)).toBe(true);
  });

  it('libraryGuard sends a signed-in user without access to /no-access', () => {
    authService.canBrowse.mockReturnValue(false);
    authService.isAuthenticated.mockReturnValue(true);

    expect(run(libraryGuard)).toEqual(router.createUrlTree(['/no-access']));
  });

  it('libraryGuard sends a visitor to /login when guests are not allowed', () => {
    authService.canBrowse.mockReturnValue(false);
    authService.isAuthenticated.mockReturnValue(false);

    expect(run(libraryGuard)).toEqual(router.createUrlTree(['/login']));
  });

  it('adminGuard lets an admin through', () => {
    authService.isAdmin.mockReturnValue(true);

    expect(run(adminGuard)).toBe(true);
  });

  it('adminGuard sends everyone else to the library', () => {
    authService.isAdmin.mockReturnValue(false);

    expect(run(adminGuard)).toEqual(router.createUrlTree(['/']));
  });
});
