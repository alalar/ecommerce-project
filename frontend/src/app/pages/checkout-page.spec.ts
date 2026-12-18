import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { CartService } from '../cart/cart.service';
import {
  CheckoutApiService,
  CreateOrderRequest,
  OrderDetails,
} from '../checkout/checkout-api.service';
import { CheckoutSessionService } from '../checkout/checkout-session.service';
import { PaymentRedirectService } from '../checkout/payment-redirect.service';
import { AuthApiService } from '../core/auth-api.service';
import { LocaleService } from '../core/locale.service';
import { StorefrontConfigService } from '../core/storefront-config.service';
import { CatalogApiService } from '../catalog/catalog-api.service';
import { CheckoutPage } from './checkout-page';

describe('CheckoutPage', () => {
  it('keeps the submitted idempotency key with the created order while the form changes', async () => {
    let resolveCreateOrder!: (order: OrderDetails) => void;
    const createOrder = vi.fn(
      (_request: CreateOrderRequest, _idempotencyKey: string) =>
        new Promise<OrderDetails>((resolve) => {
          resolveCreateOrder = resolve;
        }),
    );
    const savePaymentContext = vi.fn();

    TestBed.configureTestingModule({
      imports: [CheckoutPage],
      providers: [
        { provide: CatalogApiService, useValue: {} },
        {
          provide: CheckoutApiService,
          useValue: { createOrder },
        },
        {
          provide: CheckoutSessionService,
          useValue: { save: savePaymentContext },
        },
        { provide: PaymentRedirectService, useValue: {} },
        { provide: AuthApiService, useValue: {} },
        { provide: TranslocoService, useValue: {} },
        {
          provide: Router,
          useValue: { navigateByUrl: vi.fn() },
        },
        {
          provide: LocaleService,
          useValue: {
            formatLocale: signal('es-ES'),
            translationLanguage: () => 'es',
          },
        },
        {
          provide: StorefrontConfigService,
          useValue: { currency: signal('EUR') },
        },
        {
          provide: CartService,
          useValue: {
            items: signal([
              {
                productId: 1,
                urlSlug: 'oak-floor',
                name: 'Oak floor',
                price: 121,
                salesUnitShortName: 'unit',
                isInStock: true,
                quantity: 1,
              },
            ]),
            hasUnavailableItems: () => false,
            clear: vi.fn(),
          },
        },
      ],
    });

    const fixture = TestBed.createComponent(CheckoutPage);
    const component = fixture.componentInstance;
    component.loading.set(false);
    component.methods.set([
      {
        id: 1,
        code: 'REDSYS',
        name: 'Redsys',
        description: '',
        displayOrder: 1,
      },
    ]);
    component.form.setValue({
      fullNameOrCompany: 'Shopper',
      email: 'shopper@example.com',
      phone: '',
      invoiceAddress: {
        street: 'Main Street 1',
        city: 'Madrid',
        postalCode: '28001',
        province: 'Madrid',
        countryCode: 'ES',
      },
      deliveryAddress: {
        street: 'Main Street 1',
        city: 'Madrid',
        postalCode: '28001',
        province: 'Madrid',
        countryCode: 'ES',
      },
      paymentMethodId: 1,
    });
    component.idempotencyKey.set('checkout-key-original');

    const submission = component.submit();
    const submittedKey = createOrder.mock.calls[0]?.[1];
    expect(submittedKey).toBe('checkout-key-original');

    component.form.controls.email.setValue('updated@example.com');
    resolveCreateOrder({
      id: 1,
      orderNumber: '260000000001',
      orderStatus: 'PendingPayment',
      currency: 'EUR',
      totalNet: 100,
      totalTax: 21,
      total: 121,
      shippingTotal: 0,
      paymentMethodCode: 'REDSYS',
      lines: [],
    });
    await submission;

    expect(component.idempotencyKey()).not.toBe(submittedKey);
    expect(component.paymentContext()?.checkoutIdempotencyKey).toBe(submittedKey);
    expect(savePaymentContext).toHaveBeenCalledWith(
      expect.objectContaining({ checkoutIdempotencyKey: submittedKey }),
    );
  });
});
