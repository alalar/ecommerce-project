import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../core/api-base-url.token';
import { AuthApiService, FiscalContactRequest } from '../core/auth-api.service';
import { TranslationLanguage } from '../core/locale.service';

export interface AddressRequest {
  street: string;
  city: string;
  postalCode: string;
  province: string;
  countryCode: string;
}

export interface OrderLineRequest {
  productId: number;
  quantity: number;
}

export interface CreateOrderRequest {
  customer: FiscalContactRequest;
  invoiceAddress: AddressRequest;
  deliveryAddress: AddressRequest;
  paymentMethodId: number;
  languageCode: TranslationLanguage;
  lines: OrderLineRequest[];
}

export interface PublicPaymentMethod {
  id: number;
  code: 'REDSYS' | 'PAYPAL' | string;
  name: string;
  description: string;
  displayOrder: number;
}

export interface OrderDetails {
  id: number;
  orderNumber: string;
  orderStatus: string;
  currency: string;
  totalNet: number;
  totalTax: number;
  total: number;
  shippingTotal: number;
  paymentMethodCode: string;
  lines: {
    productId: number;
    productName: string;
    quantity: number;
    unitPrice: number;
    total: number;
  }[];
}

export interface InitiatePaymentResponse {
  paymentGateway: string;
  redirectUrl: string | null;
  providerOrderId: string | null;
  formFields: string | null;
}

export interface PaymentContext {
  orderNumber: string;
  checkoutIdempotencyKey: string;
  paymentAttemptNumber: number;
  paymentGateway: string;
  providerOrderId: string | null;
}

export interface PayPalCaptureResponse {
  payPalOrderId: string;
  status: string;
  captureId: string | null;
}

export function paymentAttemptIdempotencyKey(orderNumber: string, attemptNumber: number): string {
  return attemptNumber === 1 ? orderNumber : `${orderNumber}-${attemptNumber}`;
}

@Injectable({ providedIn: 'root' })
export class CheckoutApiService {
  private readonly http = inject(HttpClient);
  private readonly authApi = inject(AuthApiService);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');

  getPaymentMethods(language: TranslationLanguage): Promise<PublicPaymentMethod[]> {
    const params = new HttpParams().set('languageCode', language);
    return firstValueFrom(
      this.http.get<PublicPaymentMethod[]>(`${this.baseUrl}/payment-methods`, { params }),
    );
  }

  async createOrder(
    request: CreateOrderRequest,
    idempotencyKey: string,
  ): Promise<OrderDetails> {
    await this.authApi.ensureCsrfCookie();
    return firstValueFrom(
      this.http.post<OrderDetails>(`${this.baseUrl}/orders`, request, {
        headers: this.checkoutHeaders(idempotencyKey),
      }),
    );
  }

  async initiatePayment(
    orderNumber: string,
    paymentGateway: string,
    paymentIdempotencyKey: string,
    checkoutIdempotencyKey: string,
  ): Promise<InitiatePaymentResponse> {
    await this.authApi.ensureCsrfCookie();
    return firstValueFrom(
      this.http.post<InitiatePaymentResponse>(
        `${this.baseUrl}/payments/initiate`,
        { orderNumber, paymentGateway },
        { headers: this.paymentHeaders(paymentIdempotencyKey, checkoutIdempotencyKey) },
      ),
    );
  }

  async capturePayPal(
    orderNumber: string,
    paypalOrderId: string,
    paymentIdempotencyKey: string,
    checkoutIdempotencyKey: string,
  ): Promise<PayPalCaptureResponse> {
    await this.authApi.ensureCsrfCookie();
    return firstValueFrom(
      this.http.post<PayPalCaptureResponse>(
        `${this.baseUrl}/payments/${encodeURIComponent(orderNumber)}/paypal/capture`,
        { payPalOrderId: paypalOrderId },
        { headers: this.paymentHeaders(paymentIdempotencyKey, checkoutIdempotencyKey) },
      ),
    );
  }

  getOrder(orderNumber: string, idempotencyKey: string): Promise<OrderDetails> {
    return firstValueFrom(
      this.http.get<OrderDetails>(`${this.baseUrl}/orders/${encodeURIComponent(orderNumber)}`, {
        headers: this.checkoutHeaders(idempotencyKey),
      }),
    );
  }

  async cancelOrder(orderNumber: string, idempotencyKey: string): Promise<void> {
    await this.authApi.ensureCsrfCookie();
    await firstValueFrom(
      this.http.post<void>(
        `${this.baseUrl}/orders/${encodeURIComponent(orderNumber)}/cancel`,
        {},
        { headers: this.checkoutHeaders(idempotencyKey) },
      ),
    );
  }

  private checkoutHeaders(key: string): HttpHeaders {
    return new HttpHeaders({ 'Idempotency-Key': key });
  }

  private paymentHeaders(paymentKey: string, checkoutKey: string): HttpHeaders {
    return new HttpHeaders({
      'Idempotency-Key': paymentKey,
      'Checkout-Idempotency-Key': checkoutKey,
    });
  }
}
