import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from './api-base-url.token';
import { AuthApiService } from './auth-api.service';

describe('AuthApiService', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api/v1' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('fetches the CSRF cookie first and keeps only the user from the login response', async () => {
    const service = TestBed.inject(AuthApiService);
    const login = service.login({ email: '  Shopper@Example.COM ', password: 'valid-pass-1' });

    const csrf = http.expectOne('/api/v1/auth/csrf');
    expect(csrf.request.method).toBe('GET');
    csrf.flush({ requestToken: 'request-token' });
    await new Promise((resolve) => setTimeout(resolve, 0));

    const request = http.expectOne('/api/v1/auth/customers/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body.email).toBe('shopper@example.com');
    const user = { id: 8, email: 'shopper@example.com', role: 'Customer', fullName: 'Shopper' };
    request.flush({ accessToken: 'must-not-be-retained', tokenType: 'Bearer', user });
    await new Promise((resolve) => setTimeout(resolve, 0));

    const refreshedCsrf = http.expectOne('/api/v1/auth/csrf');
    expect(refreshedCsrf.request.method).toBe('GET');
    refreshedCsrf.flush({ requestToken: 'refreshed-request-token' });

    await expect(login).resolves.toEqual(user);
    expect(service.currentUser()).toEqual(user);
    expect(service.currentUser()).not.toHaveProperty('accessToken');
    expect(service.csrfRefreshFailed()).toBe(false);
  });
});
