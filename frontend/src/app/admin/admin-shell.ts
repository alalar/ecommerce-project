import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AuthApiService } from '../core/auth-api.service';
import { AdminAuthService } from './admin-auth.service';

@Component({
  selector: 'app-admin-shell',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, TranslocoPipe],
  templateUrl: './admin-shell.html',
})
export class AdminShell {
  private readonly router = inject(Router);
  readonly authApi = inject(AuthApiService);
  readonly auth = inject(AdminAuthService);
  readonly logoutError = signal(false);
  readonly loggingOut = signal(false);

  async logout(): Promise<void> {
    if (this.loggingOut()) {
      return;
    }
    this.loggingOut.set(true);
    this.logoutError.set(false);
    try {
      await this.auth.logout();
      await this.router.navigateByUrl('/admin/login');
    } catch {
      this.logoutError.set(true);
    } finally {
      this.loggingOut.set(false);
    }
  }
}
