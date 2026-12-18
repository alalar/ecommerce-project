import { DOCUMENT, inject, Injectable, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { PaymentContext } from './checkout-api.service';

const CHECKOUT_CONTEXT_KEY = 'madera-viva-pending-payment-v1';

function normalizePaymentContext(value: unknown): PaymentContext | null {
  if (typeof value !== 'object' || value === null) {
    return null;
  }
  const context = value as Record<string, unknown>;
  const checkoutIdempotencyKey =
    typeof context['checkoutIdempotencyKey'] === 'string'
      ? context['checkoutIdempotencyKey']
      : context['idempotencyKey'];
  const paymentAttemptNumber = context['paymentAttemptNumber'] ?? 1;
  if (
    typeof context['orderNumber'] === 'string' &&
    typeof checkoutIdempotencyKey === 'string' &&
    Number.isInteger(paymentAttemptNumber) &&
    Number(paymentAttemptNumber) >= 1 &&
    typeof context['paymentGateway'] === 'string' &&
    (typeof context['providerOrderId'] === 'string' || context['providerOrderId'] === null)
  ) {
    return {
      orderNumber: context['orderNumber'],
      checkoutIdempotencyKey,
      paymentAttemptNumber: Number(paymentAttemptNumber),
      paymentGateway: context['paymentGateway'],
      providerOrderId: context['providerOrderId'],
    };
  }

  return null;
}

@Injectable({ providedIn: 'root' })
export class CheckoutSessionService {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  save(context: PaymentContext): void {
    if (!isPlatformBrowser(this.platformId)) {
      throw new Error('Payment return context can only be saved in a browser.');
    }
    const storage = this.document.defaultView?.sessionStorage;
    if (!storage) {
      throw new Error('Session storage is unavailable.');
    }
    storage.setItem(CHECKOUT_CONTEXT_KEY, JSON.stringify(context));
  }

  read(): PaymentContext | null {
    if (!isPlatformBrowser(this.platformId)) {
      return null;
    }
    const storage = this.document.defaultView?.sessionStorage;
    const stored = storage?.getItem(CHECKOUT_CONTEXT_KEY);
    if (!stored) {
      return null;
    }

    const parsed: unknown = JSON.parse(stored);
    const context = normalizePaymentContext(parsed);
    if (!context) {
      throw new Error('The saved payment return context is invalid.');
    }
    return context;
  }

  clear(): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }
    this.document.defaultView?.sessionStorage.removeItem(CHECKOUT_CONTEXT_KEY);
  }
}
