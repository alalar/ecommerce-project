import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../core/api-base-url.token';
import { AuthApiService } from '../core/auth-api.service';
import { AdminAuthService } from './admin-auth.service';

describe('AdminAuthService', () => {
  let http: HttpTestingController;
  const ensureCsrfCookie = vi.fn(() => Promise.resolve());

  beforeEach(() => {
    ensureCsrfCookie.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api/v1' },
        { provide: AuthApiService, useValue: { ensureCsrfCookie } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('uses the CSRF-protected admin login endpoint and exposes the returned identity', async () => {
    const auth = TestBed.inject(AdminAuthService);
    const login = auth.login(' ADMIN@example.com ', 'correct horse battery staple');
    await Promise.resolve();

    const request = http.expectOne('/api/v1/auth/admin/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      email: 'admin@example.com',
      password: 'correct horse battery staple',
    });
    request.flush({
      accessToken: 'must-not-be-persisted',
      tokenType: 'Bearer',
      expiresAtUtc: '2026-12-16T22:00:00Z',
      user: {
        id: 3,
        email: 'admin@example.com',
        role: 'SuperAdmin',
        fullName: 'Store Admin',
      },
    });

    await expect(login).resolves.toMatchObject({ role: 'SuperAdmin', id: 3 });
    expect(auth.currentAdmin()).toMatchObject({ email: 'admin@example.com' });
    expect(ensureCsrfCookie).toHaveBeenCalledTimes(2);
  });
});
