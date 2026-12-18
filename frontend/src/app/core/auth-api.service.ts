import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from './api-base-url.token';

export interface AuthenticatedUser {
  id: number;
  email: string;
  role: string;
  fullName: string | null;
}

interface AuthResponse {
  user: AuthenticatedUser;
}

export interface FiscalContactRequest {
  fullNameOrCompany: string;
  email: string;
  phone?: string;
}

export interface CustomerRegistrationRequest {
  email: string;
  password: string;
  fiscalInfo: FiscalContactRequest;
  preferredLanguage: 'es' | 'en';
}

export interface CustomerLoginRequest {
  email: string;
  password: string;
}

export interface CustomerProfile {
  id: number;
  email: string;
  fiscalInfo: FiscalContactRequest;
  preferredLanguage: 'es' | 'en';
  addresses: CustomerAddress[];
}

export interface CustomerAddress {
  id: number;
  alias: string;
  address: {
    street: string;
    city: string;
    postalCode: string;
    province: string;
    countryCode: string;
  };
  isDefaultDelivery: boolean;
  isDefaultInvoice: boolean;
}

interface CsrfTokenResponse {
  requestToken: string;
}

@Injectable({ providedIn: 'root' })
export class AuthApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');
  private readonly currentUserSignal = signal<AuthenticatedUser | null>(null);

  readonly currentUser = this.currentUserSignal.asReadonly();
  readonly csrfRefreshFailed = signal(false);

  async ensureCsrfCookie(): Promise<void> {
    await firstValueFrom(
      this.http.get<CsrfTokenResponse>(`${this.baseUrl}/auth/csrf`, {
        cache: 'no-store',
      }),
    );
    this.csrfRefreshFailed.set(false);
  }

  async login(request: CustomerLoginRequest): Promise<AuthenticatedUser> {
    await this.ensureCsrfCookie();
    const response = await firstValueFrom(
      this.http.post<AuthResponse>(`${this.baseUrl}/auth/customers/login`, {
        ...request,
        email: request.email.trim().toLowerCase(),
      }),
    );
    this.currentUserSignal.set(response.user);
    await this.refreshCsrfAfterSessionChange();
    return response.user;
  }

  async register(request: CustomerRegistrationRequest): Promise<AuthenticatedUser> {
    await this.ensureCsrfCookie();
    const normalizedEmail = request.email.trim().toLowerCase();
    const response = await firstValueFrom(
      this.http.post<AuthResponse>(`${this.baseUrl}/auth/customers/register`, {
        ...request,
        email: normalizedEmail,
        fiscalInfo: {
          ...request.fiscalInfo,
          email: normalizedEmail,
          phone: request.fiscalInfo.phone?.replace(/[\s()-]/g, '') || undefined,
        },
      }),
    );
    this.currentUserSignal.set(response.user);
    await this.refreshCsrfAfterSessionChange();
    return response.user;
  }

  async logout(): Promise<void> {
    await this.ensureCsrfCookie();
    await firstValueFrom(this.http.post<void>(`${this.baseUrl}/auth/logout`, {}));
    this.currentUserSignal.set(null);
    await this.refreshCsrfAfterSessionChange();
  }

  getCustomerProfile(): Promise<CustomerProfile> {
    return firstValueFrom(this.http.get<CustomerProfile>(`${this.baseUrl}/customers/me`));
  }

  private async refreshCsrfAfterSessionChange(): Promise<void> {
    try {
      await this.ensureCsrfCookie();
    } catch {
      this.csrfRefreshFailed.set(true);
    }
  }
}
