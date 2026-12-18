import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { CartService } from '../cart/cart.service';
import {
  CheckoutApiService,
  OrderDetails,
  PaymentContext,
  paymentAttemptIdempotencyKey,
} from '../checkout/checkout-api.service';
import { CheckoutSessionService } from '../checkout/checkout-session.service';
import { PaymentRedirectService } from '../checkout/payment-redirect.service';
import { LocaleService } from '../core/locale.service';
import { StorefrontConfigService } from '../core/storefront-config.service';

type PaymentResultStatus = 'loading' | 'paid' | 'pending' | 'cancelled' | 'failed' | 'error';

@Component({
  selector: 'app-payment-result-page',
  imports: [CurrencyPipe, RouterLink, TranslocoPipe],
  templateUrl: './payment-result-page.html',
})
export class PaymentResultPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly cart = inject(CartService);
  private readonly checkoutApi = inject(CheckoutApiService);
  private readonly checkoutSession = inject(CheckoutSessionService);
  private readonly paymentRedirect = inject(PaymentRedirectService);
  readonly formatLocale = inject(LocaleService).formatLocale;
  readonly currency = inject(StorefrontConfigService).currency.asReadonly();

  readonly status = signal<PaymentResultStatus>('loading');
  readonly order = signal<OrderDetails | null>(null);
  readonly busy = signal(false);
  readonly actionError = signal<string | null>(null);
  private readonly context = signal<PaymentContext | null>(null);
  readonly canManageOrder = computed(
    () => this.context() !== null && this.order()?.orderStatus === 'PendingPayment',
  );

  ngOnInit(): void {
    void this.loadResult();
  }

  async retryPayment(): Promise<void> {
    const context = this.context();
    if (!context || this.order()?.orderStatus !== 'PendingPayment' || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.actionError.set(null);
    try {
      const attemptNumber =
        this.status() === 'failed'
          ? context.paymentAttemptNumber + 1
          : context.paymentAttemptNumber;
      const response = await this.checkoutApi.initiatePayment(
        context.orderNumber,
        context.paymentGateway,
        paymentAttemptIdempotencyKey(context.orderNumber, attemptNumber),
        context.checkoutIdempotencyKey,
      );
      const updatedContext = {
        ...context,
        paymentAttemptNumber: attemptNumber,
        providerOrderId: response.providerOrderId,
      };
      this.checkoutSession.save(updatedContext);
      this.context.set(updatedContext);
      this.paymentRedirect.continuePayment(response);
    } catch {
      this.actionError.set('paymentResult.retryFailed');
    } finally {
      this.busy.set(false);
    }
  }

  async cancelOrder(): Promise<void> {
    const context = this.context();
    if (!context || this.order()?.orderStatus !== 'PendingPayment' || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.actionError.set(null);
    try {
      await this.checkoutApi.cancelOrder(
        context.orderNumber,
        context.checkoutIdempotencyKey,
      );
      this.checkoutSession.clear();
      this.context.set(null);
      this.status.set('cancelled');
      this.order.set(null);
    } catch {
      this.actionError.set('paymentResult.cancelFailed');
    } finally {
      this.busy.set(false);
    }
  }

  private async loadResult(): Promise<void> {
    let context: PaymentContext | null;
    try {
      context = this.checkoutSession.read();
    } catch {
      this.status.set('error');
      return;
    }
    if (!context) {
      this.status.set('error');
      return;
    }
    this.context.set(context);

    const resultType = this.route.snapshot.data['paymentResult'];
    let captureFailed = false;
    let captureCompleted = false;
    if (resultType === 'paypalReturn') {
      const paypalOrderId =
        this.route.snapshot.queryParamMap.get('token') ?? context.providerOrderId;
      if (paypalOrderId) {
        try {
          const capture = await this.checkoutApi.capturePayPal(
            context.orderNumber,
            paypalOrderId,
            paymentAttemptIdempotencyKey(context.orderNumber, context.paymentAttemptNumber),
            context.checkoutIdempotencyKey,
          );
          const captureStatus = capture.status.toUpperCase();
          captureCompleted = captureStatus === 'COMPLETED';
          captureFailed = ['DECLINED', 'DENIED', 'FAILED'].includes(captureStatus);
        } catch {
          this.actionError.set('paymentResult.capturePending');
        }
      } else {
        this.actionError.set('paymentResult.capturePending');
      }
    }

    try {
      const order = await this.checkoutApi.getOrder(
        context.orderNumber,
        context.checkoutIdempotencyKey,
      );
      this.order.set(order);
      if (
        captureCompleted ||
        ['Paid', 'Processing', 'Shipped', 'Delivered'].includes(order.orderStatus)
      ) {
        this.status.set('paid');
        this.cart.clear();
        this.checkoutSession.clear();
        this.context.set(null);
      } else if (order.orderStatus === 'Cancelled') {
        this.status.set('cancelled');
        this.checkoutSession.clear();
        this.context.set(null);
      } else if (captureFailed) {
        this.status.set('failed');
      } else if (
        resultType === 'paypalCancel' ||
        resultType === 'failure'
      ) {
        this.status.set(resultType === 'paypalCancel' ? 'cancelled' : 'failed');
      } else {
        this.status.set('pending');
      }
    } catch {
      this.status.set('error');
    }
  }
}
