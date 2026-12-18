import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminApiService, AdminUser } from './admin-api.service';
import { AdminAuthService } from './admin-auth.service';

const PAGE_SIZE = 25;

@Component({
  selector: 'app-admin-users-page',
  imports: [FormsModule, TranslocoPipe],
  templateUrl: './admin-users-page.html',
})
export class AdminUsersPage implements OnInit {
  private readonly api = inject(AdminApiService);
  readonly auth = inject(AdminAuthService);

  readonly users = signal<AdminUser[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly page = signal(1);
  readonly totalCount = signal(0);
  readonly search = signal('');
  readonly selectedUser = signal<AdminUser | null>(null);
  readonly confirmResetId = signal<number | null>(null);
  email = '';
  fullName = '';
  role: 'Admin' | 'SuperAdmin' = 'Admin';
  isActive = true;
  password = '';
  newPassword = '';

  get pageCount(): number {
    return Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZE));
  }

  ngOnInit(): void {
    void this.load();
  }

  async load(page = this.page()): Promise<void> {
    this.loading.set(true);
    this.errorKey.set(null);
    try {
      const result = await this.api.searchUsers({
        page,
        pageSize: PAGE_SIZE,
        search: this.search().trim() || undefined,
      });
      this.users.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    } catch {
      this.errorKey.set('admin.loadFailed');
    } finally {
      this.loading.set(false);
    }
  }

  selectUser(user: AdminUser): void {
    this.selectedUser.set(user);
    this.email = user.email;
    this.fullName = user.fullName;
    this.role = user.role;
    this.isActive = user.isActive;
    this.password = '';
    this.newPassword = '';
    this.errorKey.set(null);
  }

  newUser(): void {
    this.selectedUser.set(null);
    this.email = '';
    this.fullName = '';
    this.role = 'Admin';
    this.isActive = true;
    this.password = '';
    this.newPassword = '';
    this.errorKey.set(null);
  }

  async save(): Promise<void> {
    if (this.saving()) {
      return;
    }
    this.saving.set(true);
    this.errorKey.set(null);
    try {
      const selected = this.selectedUser();
      if (selected) {
        await this.api.updateUser(selected.id, {
          email: this.email.trim().toLowerCase(),
          fullName: this.fullName.trim(),
          role: this.role,
          isActive: this.isActive,
        });
        if (this.newPassword) {
          await this.api.resetUserPassword(selected.id, this.newPassword);
        }
      } else {
        await this.api.createUser({
          email: this.email.trim().toLowerCase(),
          fullName: this.fullName.trim(),
          role: this.role,
          password: this.password,
        });
      }
      await this.load();
      this.newUser();
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'admin.users.conflict'
          : error instanceof HttpErrorResponse && error.status === 400
            ? 'admin.users.invalid'
            : 'admin.saveFailed',
      );
    } finally {
      this.saving.set(false);
    }
  }

  setSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  setRole(event: Event): void {
    const role = (event.target as HTMLSelectElement).value;
    if (role === 'Admin' || role === 'SuperAdmin') {
      this.role = role;
    }
  }
}
