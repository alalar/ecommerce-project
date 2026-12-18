import { CurrencyPipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, OnInit, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { CartService } from '../cart/cart.service';
import { CatalogApiService } from '../catalog/catalog-api.service';
import {
  AddressRequest,
  CheckoutApiService,
  CreateOrderRequest,
  OrderDetails,
  PaymentContext,
  paymentAttemptIdempotencyKey,
  PublicPaymentMethod,
} from '../checkout/checkout-api.service';
import { CheckoutSessionService } from '../checkout/checkout-session.service';
import { PaymentRedirectService } from '../checkout/payment-redirect.service';
import { AuthApiService, CustomerAddress } from '../core/auth-api.service';
import { LocaleService } from '../core/locale.service';
import {
  internationalPhoneValidator,
  postalAddressValidator,
} from '../core/storefront-validators';
import { StorefrontConfigService } from '../core/storefront-config.service';

type AddressForm = FormGroup<{
  street: FormControl<string>;
  city: FormControl<string>;
  postalCode: FormControl<string>;
  province: FormControl<string>;
  countryCode: FormControl<string>;
}>;

function createAddressForm(): AddressForm {
  return new FormGroup(
    {
      street: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(200)],
      }),
      city: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(100)],
      }),
      postalCode: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(20)],
      }),
      province: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.maxLength(100)],
      }),
      countryCode: new FormControl('ES', {
        nonNullable: true,
        validators: [Validators.required, Validators.pattern(/^[A-Za-z]{2}$/)],
      }),
    },
    { validators: [postalAddressValidator] },
  );
}

@Component({
  selector: 'app-checkout-page',
  imports: [CurrencyPipe, NgTemplateOutlet, ReactiveFormsModule, RouterLink, TranslocoPipe],
  templateUrl: './checkout-page.html',
})
export class CheckoutPage implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly catalogApi = inject(CatalogApiService);
  private readonly checkoutApi = inject(CheckoutApiService);
  private readonly checkoutSession = inject(CheckoutSessionService);
  private readonly paymentRedirect = inject(PaymentRedirectService);
  private readonly authApi = inject(AuthApiService);
  private readonly router = inject(Router);
  private readonly locale = inject(LocaleService);
  private readonly storefrontConfig = inject(StorefrontConfigService);

  readonly cart = inject(CartService);
  readonly formatLocale = this.locale.formatLocale;
  readonly currency = this.storefrontConfig.currency.asReadonly();
  readonly loading = signal(true);
  readonly submitting = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly methods = signal<PublicPaymentMethod[]>([]);
  readonly order = signal<OrderDetails | null>(null);
  readonly idempotencyKey = signal('');
  readonly paymentContext = signal<PaymentContext | null>(null);
  private previousCartFingerprint: string | null = null;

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
    invoiceAddress: createAddressForm(),
    deliveryAddress: createAddressForm(),
    paymentMethodId: new FormControl<number | null>(null, {
      validators: [Validators.required, Validators.min(1)],
    }),
  });

  constructor() {
    effect(() => {
      const fingerprint = JSON.stringify(
        this.cart.items()
          .map((item) => [item.productId, item.quantity])
          .sort(([leftId], [rightId]) => Number(leftId) - Number(rightId)),
      );
      if (this.previousCartFingerprint === null) {
        this.previousCartFingerprint = fingerprint;
        return;
      }

      if (fingerprint !== this.previousCartFingerprint) {
        this.previousCartFingerprint = fingerprint;
        if (!this.order()) {
          this.setNewIdempotencyKey();
        }
      }
    });
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (!this.order()) {
        this.setNewIdempotencyKey();
      }
    });
  }

  ngOnInit(): void {
    this.setNewIdempotencyKey();
    void this.loadCheckout();
  }

  async submit(): Promise<void> {
    if (this.form.invalid || this.loading() || this.submitting() || this.order()) {
      this.form.markAllAsTouched();
      return;
    }
    if (this.cart.items().length === 0 || this.cart.hasUnavailableItems()) {
      this.errorKey.set('checkout.cartUnavailable');
      return;
    }

    const method = this.methods().find((item) => item.id === this.form.controls.paymentMethodId.value);
    if (!method || !['REDSYS', 'PAYPAL'].includes(method.code)) {
      this.errorKey.set('checkout.paymentUnavailable');
      return;
    }

    this.submitting.set(true);
    this.errorKey.set(null);
    const checkoutIdempotencyKey = this.idempotencyKey();
    const orderRequest = this.createOrderRequest(method.id);
    try {
      const response = await this.checkoutApi.createOrder(
        orderRequest,
        checkoutIdempotencyKey,
      );
      this.order.set(response);
      const paymentContext: PaymentContext = {
        orderNumber: response.orderNumber,
        checkoutIdempotencyKey,
        paymentAttemptNumber: 1,
        paymentGateway: response.paymentMethodCode,
        providerOrderId: null,
      };
      this.paymentContext.set(paymentContext);
      this.checkoutSession.save(paymentContext);
      this.idempotencyKey.set('');
    } catch (error: unknown) {
      this.errorKey.set(this.orderErrorKey(error));
    } finally {
      this.submitting.set(false);
    }
  }

  async continueToPayment(): Promise<void> {
    const order = this.order();
    const context = this.paymentContext();
    if (!order || !context || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorKey.set(null);
    try {
      const response = await this.checkoutApi.initiatePayment(
        order.orderNumber,
        order.paymentMethodCode,
        paymentAttemptIdempotencyKey(order.orderNumber, context.paymentAttemptNumber),
        context.checkoutIdempotencyKey,
      );
      const updatedContext: PaymentContext = {
        ...context,
        providerOrderId: response.providerOrderId,
      };
      this.paymentContext.set(updatedContext);
      this.checkoutSession.save(updatedContext);
      this.paymentRedirect.continuePayment(response);
    } catch {
      this.errorKey.set('checkout.paymentStartFailed');
    } finally {
      this.submitting.set(false);
    }
  }

  retryLoad(): void {
    this.errorKey.set(null);
    this.loading.set(true);
    void this.loadCheckout();
  }

  private async loadCheckout(): Promise<void> {
    let existingContext: PaymentContext | null;
    try {
      existingContext = this.checkoutSession.read();
    } catch {
      this.errorKey.set('checkout.loadFailed');
      this.loading.set(false);
      return;
    }

    if (existingContext) {
      this.paymentContext.set(existingContext);
      try {
        const existingOrder = await this.checkoutApi.getOrder(
          existingContext.orderNumber,
          existingContext.checkoutIdempotencyKey,
        );
        if (existingOrder.orderStatus === 'PendingPayment') {
          this.order.set(existingOrder);
        } else {
          const isPaid = existingOrder.orderStatus === 'Paid';
          if (isPaid) {
            this.cart.clear();
          }
          await this.router.navigateByUrl(
            isPaid ? '/checkout/payment/success' : '/checkout/payment/failure',
          );
        }
      } catch (error: unknown) {
        if (error instanceof HttpErrorResponse && error.status === 404) {
          this.checkoutSession.clear();
          this.errorKey.set('checkout.orderUnavailable');
        } else {
          this.errorKey.set('checkout.loadFailed');
        }
      } finally {
        this.loading.set(false);
      }
      return;
    }

    if (this.cart.items().length === 0) {
      this.loading.set(false);
      return;
    }

    try {
      const [methods] = await Promise.all([
        this.checkoutApi.getPaymentMethods(this.locale.translationLanguage()),
        this.refreshCartProducts(),
        this.prefillAuthenticatedCustomer(),
      ]);
      const supportedMethods = methods.filter((method) =>
        ['REDSYS', 'PAYPAL'].includes(method.code),
      );
      this.methods.set(supportedMethods);
      if (supportedMethods.length > 0) {
        this.form.controls.paymentMethodId.setValue(supportedMethods[0].id);
      } else {
        this.errorKey.set('checkout.paymentUnavailable');
      }
      if (this.cart.hasUnavailableItems()) {
        this.errorKey.set('checkout.cartUnavailable');
      }
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 404
          ? 'checkout.cartUnavailable'
          : 'checkout.loadFailed',
      );
    } finally {
      this.loading.set(false);
    }
  }

  private async refreshCartProducts(): Promise<void> {
    const language = this.locale.translationLanguage();
    const currentItems = this.cart.items();
    const products = await Promise.all(
      currentItems.map((item) =>
        firstValueFrom(this.catalogApi.getProduct(item.urlSlug, language)),
      ),
    );
    products.forEach((product) => this.cart.refreshProduct(product));
  }

  private async prefillAuthenticatedCustomer(): Promise<void> {
    const user = this.authApi.currentUser();
    if (user) {
      this.form.patchValue({
        fullNameOrCompany: user.fullName ?? '',
        email: user.email,
      });
    }

    try {
      const profile = await this.authApi.getCustomerProfile();
      this.form.patchValue({
        fullNameOrCompany: profile.fiscalInfo.fullNameOrCompany,
        email: profile.email,
        phone: profile.fiscalInfo.phone ?? '',
      });

      const invoiceAddress = profile.addresses.find((address) => address.isDefaultInvoice);
      const deliveryAddress = profile.addresses.find((address) => address.isDefaultDelivery);
      if (invoiceAddress) {
        this.form.controls.invoiceAddress.patchValue(this.addressFormValues(invoiceAddress));
      }
      if (deliveryAddress) {
        this.form.controls.deliveryAddress.patchValue(this.addressFormValues(deliveryAddress));
      }
    } catch (error: unknown) {
      if (!(error instanceof HttpErrorResponse && error.status === 401)) {
        this.errorKey.set('checkout.profilePrefillFailed');
      }
    }
  }

  private addressFormValues(address: CustomerAddress): AddressRequest {
    return {
      street: address.address.street,
      city: address.address.city,
      postalCode: address.address.postalCode,
      province: address.address.province,
      countryCode: address.address.countryCode,
    };
  }

  private createOrderRequest(paymentMethodId: number): CreateOrderRequest {
    const values = this.form.getRawValue();
    return {
      customer: {
        fullNameOrCompany: values.fullNameOrCompany.trim(),
        email: values.email.trim().toLowerCase(),
        phone: values.phone.replace(/[\s()-]/g, '') || undefined,
      },
      invoiceAddress: this.toAddress(values.invoiceAddress),
      deliveryAddress: this.toAddress(values.deliveryAddress),
      paymentMethodId,
      languageCode: this.locale.translationLanguage(),
      lines: this.cart.items().map((item) => ({
        productId: item.productId,
        quantity: item.quantity,
      })),
    };
  }

  private toAddress(value: ReturnType<AddressForm['getRawValue']>): AddressRequest {
    return {
      street: value.street.trim(),
      city: value.city.trim(),
      postalCode: value.postalCode.trim().toUpperCase(),
      province: value.province.trim(),
      countryCode: value.countryCode.trim().toUpperCase(),
    };
  }

  private setNewIdempotencyKey(): void {
    const crypto = globalThis.crypto;
    if (crypto?.randomUUID) {
      this.idempotencyKey.set(crypto.randomUUID());
      return;
    }
    if (crypto?.getRandomValues) {
      const bytes = crypto.getRandomValues(new Uint8Array(16));
      bytes[6] = (bytes[6] & 0x0f) | 0x40;
      bytes[8] = (bytes[8] & 0x3f) | 0x80;
      const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('');
      this.idempotencyKey.set(
        `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`,
      );
      return;
    }

    this.idempotencyKey.set('');
    this.errorKey.set('checkout.secureContextRequired');
  }

  private orderErrorKey(error: unknown): string {
    if (error instanceof HttpErrorResponse && error.status === 409) {
      return 'checkout.orderConflict';
    }
    if (error instanceof HttpErrorResponse && error.status === 422) {
      return 'checkout.shippingUnavailable';
    }
    if (error instanceof HttpErrorResponse && error.status === 503) {
      return 'checkout.serviceUnavailable';
    }
    if (error instanceof HttpErrorResponse && error.status === 400) {
      return 'checkout.invalidDetails';
    }
    return 'checkout.orderFailed';
  }

  copyInvoiceToDelivery(): void {
    const delivery = this.form.controls.deliveryAddress;
    delivery.patchValue(this.form.controls.invoiceAddress.getRawValue());
    delivery.markAsDirty();
    delivery.markAllAsTouched();
    delivery.updateValueAndValidity();
  }
}
