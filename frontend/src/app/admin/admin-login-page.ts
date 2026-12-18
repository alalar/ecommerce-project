import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminAuthService } from './admin-auth.service';

@Component({
  selector: 'app-admin-login-page',
  imports: [ReactiveFormsModule, RouterLink, TranslocoPipe],
  templateUrl: './admin-login-page.html',
})
export class AdminLoginPage {
  private readonly auth = inject(AdminAuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly sessionCheckFailed = this.route.snapshot.queryParamMap.has('sessionCheckFailed');
  readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(150)],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(128)],
    }),
  });

  async submit(): Promise<void> {
    if (this.form.invalid || this.loading()) {
      this.form.markAllAsTouched();
      return;
    }

    this.loading.set(true);
    this.errorKey.set(null);
    try {
      const { email, password } = this.form.getRawValue();
      await this.auth.login(email, password);
      const requestedPath = this.route.snapshot.queryParamMap.get('returnUrl');
      const returnUrl =
        requestedPath?.startsWith('/admin') && !requestedPath.startsWith('//')
          ? requestedPath
          : '/admin';
      await this.router.navigateByUrl(returnUrl);
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 401
          ? 'admin.login.invalidCredentials'
          : error instanceof HttpErrorResponse && error.status === 400
            ? 'admin.login.invalidRequest'
            : 'admin.login.unavailable',
      );
    } finally {
      this.loading.set(false);
    }
  }
}
