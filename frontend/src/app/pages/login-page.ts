import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AuthApiService } from '../core/auth-api.service';

@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, RouterLink, TranslocoPipe],
  templateUrl: './login-page.html',
})
export class LoginPage {
  private readonly authApi = inject(AuthApiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly showPassword = signal(false);
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly returnUrl = this.safeReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'));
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
      await this.authApi.login({ email, password });
      await this.router.navigateByUrl(this.returnUrl);
    } catch (error: unknown) {
      this.errorKey.set(this.loginErrorKey(error));
    } finally {
      this.loading.set(false);
    }
  }

  private loginErrorKey(error: unknown): string {
    if (error instanceof HttpErrorResponse && error.status === 401) {
      return 'auth.login.invalidCredentials';
    }
    if (error instanceof HttpErrorResponse && error.status === 400) {
      return 'auth.login.invalidRequest';
    }
    return 'auth.login.unavailable';
  }

  private safeReturnUrl(value: string | null): string {
    return value?.startsWith('/') && !value.startsWith('//') ? value : '/checkout';
  }
}
