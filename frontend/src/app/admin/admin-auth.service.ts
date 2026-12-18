import { DOCUMENT, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../core/api-base-url.token';
import { AuthApiService } from '../core/auth-api.service';
import { AdminApiService } from './admin-api.service';

export interface AdminIdentity {
  id: number;
  email: string;
  role: 'Admin' | 'SuperAdmin';
  fullName: string | null;
}

interface AdminLoginResponse {
  user: AdminIdentity;
}

const ADMIN_IDENTITY_KEY = 'madera-viva-admin-identity-v1';

function isAdminIdentity(value: unknown): value is AdminIdentity {
  if (typeof value !== 'object' || value === null) {
    return false;
  }

  const identity = value as Record<string, unknown>;
  return (
    Number.isInteger(identity['id']) &&
    typeof identity['email'] === 'string' &&
    (identity['role'] === 'Admin' || identity['role'] === 'SuperAdmin') &&
    (identity['fullName'] === null || typeof identity['fullName'] === 'string')
  );
}

@Injectable({ providedIn: 'root' })
export class AdminAuthService {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');
  private readonly authApi = inject(AuthApiService);
  private readonly adminApi = inject(AdminApiService);
  readonly storageUnavailable = signal(false);
  private readonly identitySignal = signal<AdminIdentity | null>(this.readIdentity());

  readonly currentAdmin = this.identitySignal.asReadonly();

  async login(email: string, password: string): Promise<AdminIdentity> {
    await this.authApi.ensureCsrfCookie();
    const response = await firstValueFrom(
      this.http.post<AdminLoginResponse>(`${this.baseUrl}/auth/admin/login`, {
        email: email.trim().toLowerCase(),
        password,
      }),
    );
    this.identitySignal.set(response.user);
    this.writeIdentity(response.user);
    try {
      await this.authApi.ensureCsrfCookie();
    } catch {
      this.authApi.csrfRefreshFailed.set(true);
    }
    return response.user;
  }

  async logout(): Promise<void> {
    await this.authApi.logout();
    this.identitySignal.set(null);
    this.removeIdentity();
  }

  async restoreSession(): Promise<boolean> {
    if (!this.identitySignal()) {
      return false;
    }

    try {
      await this.adminApi.searchUsers({ page: 1, pageSize: 1 });
      return true;
    } catch (error: unknown) {
      if (error instanceof HttpErrorResponse && [401, 403].includes(error.status)) {
        this.identitySignal.set(null);
        this.removeIdentity();
        return false;
      }

      throw error;
    }
  }

  private readIdentity(): AdminIdentity | null {
    if (!isPlatformBrowser(this.platformId)) {
      return null;
    }

    try {
      const value = this.document.defaultView?.sessionStorage.getItem(ADMIN_IDENTITY_KEY);
      if (!value) {
        return null;
      }

      const parsed: unknown = JSON.parse(value);
      return isAdminIdentity(parsed) ? parsed : null;
    } catch {
      this.storageUnavailable.set(true);
    }

    return null;
  }

  private writeIdentity(identity: AdminIdentity): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    try {
      this.document.defaultView?.sessionStorage.setItem(
        ADMIN_IDENTITY_KEY,
        JSON.stringify(identity),
      );
    } catch {
      this.storageUnavailable.set(true);
    }
  }

  private removeIdentity(): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    try {
      this.document.defaultView?.sessionStorage.removeItem(ADMIN_IDENTITY_KEY);
    } catch {
      this.storageUnavailable.set(true);
    }
  }
}
