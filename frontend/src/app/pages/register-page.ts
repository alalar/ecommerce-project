import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AuthApiService } from '../core/auth-api.service';
import { LocaleService } from '../core/locale.service';
import { internationalPhoneValidator } from '../core/storefront-validators';

@Component({
  selector: 'app-register-page',
  imports: [ReactiveFormsModule, RouterLink, TranslocoPipe],
  templateUrl: './register-page.html',
})
export class RegisterPage {
  private readonly authApi = inject(AuthApiService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly locale = inject(LocaleService);

  readonly showPassword = signal(false);
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly returnUrl = this.safeReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'));
  readonly form = new FormGroup({
    fullNameOrCompany: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(150)],
    }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(150)],
    }),
    phone: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(30), internationalPhoneValidator],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(8), Validators.maxLength(128)],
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
      const values = this.form.getRawValue();
      await this.authApi.register({
        email: values.email,
        password: values.password,
        fiscalInfo: {
          fullNameOrCompany: values.fullNameOrCompany.trim(),
          email: values.email,
          phone: values.phone || undefined,
        },
        preferredLanguage: this.locale.translationLanguage(),
      });
      await this.router.navigateByUrl(this.returnUrl);
    } catch (error: unknown) {
      this.errorKey.set(this.registrationErrorKey(error));
    } finally {
      this.loading.set(false);
    }
  }

  private registrationErrorKey(error: unknown): string {
    if (error instanceof HttpErrorResponse && error.status === 409) {
      return 'auth.register.emailExists';
    }
    if (error instanceof HttpErrorResponse && error.status === 400) {
      return 'auth.register.invalidRequest';
    }
    return 'auth.register.unavailable';
  }

  private safeReturnUrl(value: string | null): string {
    return value?.startsWith('/') && !value.startsWith('//') ? value : '/checkout';
  }
}
