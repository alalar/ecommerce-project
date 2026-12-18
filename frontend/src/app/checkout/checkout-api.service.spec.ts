import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../core/api-base-url.token';
import { AuthApiService } from '../core/auth-api.service';
import {
  CheckoutApiService,
  CreateOrderRequest,
  OrderDetails,
  paymentAttemptIdempotencyKey,
} from './checkout-api.service';

describe('CheckoutApiService', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api/v1' },
        {
          provide: AuthApiService,
          useValue: { ensureCsrfCookie: () => Promise.resolve() },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends the checkout idempotency key with order creation', async () => {
    const service = TestBed.inject(CheckoutApiService);
    const request = service.createOrder(orderRequest, 'checkout-key-1');
    await Promise.resolve();

    const post = http.expectOne('/api/v1/orders');
    expect(post.request.method).toBe('POST');
    expect(post.request.headers.get('Idempotency-Key')).toBe('checkout-key-1');
    post.flush(orderResponse);

    await expect(request).resolves.toEqual(orderResponse);
  });

  it('uses the order number and guest checkout key as separate payment headers', async () => {
    const service = TestBed.inject(CheckoutApiService);
    const request = service.initiatePayment(
      '260000000001',
      'REDSYS',
      paymentAttemptIdempotencyKey('260000000001', 1),
      'checkout-key-1',
    );
    await Promise.resolve();

    const post = http.expectOne('/api/v1/payments/initiate');
    expect(post.request.headers.get('Idempotency-Key')).toBe('260000000001');
    expect(post.request.headers.get('Checkout-Idempotency-Key')).toBe('checkout-key-1');
    post.flush({
      paymentGateway: 'REDSYS',
      redirectUrl: 'https://payments.example.com',
      providerOrderId: null,
      formFields: '{}',
    });

    await expect(request).resolves.toMatchObject({ paymentGateway: 'REDSYS' });
    expect(paymentAttemptIdempotencyKey('260000000001', 2)).toBe('260000000001-2');
  });
});

const orderRequest: CreateOrderRequest = {
  customer: {
    fullNameOrCompany: 'Shopper',
    email: 'shopper@example.com',
  },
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
  languageCode: 'es',
  lines: [{ productId: 1, quantity: 1 }],
};

const orderResponse: OrderDetails = {
  id: 1,
  orderNumber: '260000000001',
  orderStatus: 'PendingPayment',
  currency: 'EUR',
  totalNet: 100,
  totalTax: 21,
  total: 121,
  shippingTotal: 0,
  paymentMethodCode: 'REDSYS',
  lines: [
    {
      productId: 1,
      productName: 'Oak floor',
      quantity: 1,
      unitPrice: 121,
      total: 121,
    },
  ],
};
