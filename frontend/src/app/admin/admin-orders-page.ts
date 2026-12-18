import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminApiService, AdminOrderDetails, AdminOrderSummary } from './admin-api.service';

const PAGE_SIZE = 25;

@Component({
  selector: 'app-admin-orders-page',
  imports: [CurrencyPipe, DatePipe, TranslocoPipe],
  templateUrl: './admin-orders-page.html',
})
export class AdminOrdersPage implements OnInit {
  private readonly api = inject(AdminApiService);

  readonly orders = signal<AdminOrderSummary[]>([]);
  readonly selectedOrder = signal<AdminOrderDetails | null>(null);
  readonly loading = signal(true);
  readonly detailLoading = signal(false);
  readonly savingStatus = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly detailError = signal(false);
  readonly page = signal(1);
  readonly totalCount = signal(0);
  readonly orderNumber = signal('');
  readonly customerEmail = signal('');
  readonly orderStatus = signal('');
  readonly nextStatus = signal('');

  get pageCount(): number {
    return Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZE));
  }

  ngOnInit(): void {
    void this.load();
  }

  async load(page = this.page()): Promise<void> {
    this.loading.set(true);
    this.errorKey.set(null);
    try {
      const result = await this.api.searchOrders({
        page,
        pageSize: PAGE_SIZE,
        orderNumber: this.orderNumber().trim() || undefined,
        customerEmail: this.customerEmail().trim() || undefined,
        orderStatus: this.orderStatus() || undefined,
      });
      this.page.set(result.page);
      this.orders.set(result.items);
      this.totalCount.set(result.totalCount);
    } catch {
      this.errorKey.set('admin.loadFailed');
    } finally {
      this.loading.set(false);
    }
  }

  async openOrder(order: AdminOrderSummary): Promise<void> {
    this.detailLoading.set(true);
    this.detailError.set(false);
    this.selectedOrder.set(null);
    try {
      const details = await this.api.getOrder(order.orderNumber);
      this.selectedOrder.set(details);
      this.nextStatus.set(this.statusAfter(details.orderStatus));
    } catch {
      this.detailError.set(true);
    } finally {
      this.detailLoading.set(false);
    }
  }

  async updateStatus(): Promise<void> {
    const order = this.selectedOrder();
    const status = this.nextStatus();
    if (!order || !status || this.savingStatus()) {
      return;
    }
    this.savingStatus.set(true);
    this.errorKey.set(null);
    try {
      this.selectedOrder.set(await this.api.updateOrderStatus(order.orderNumber, status));
      this.nextStatus.set(this.statusAfter(status));
      await this.load();
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'admin.orders.transitionConflict'
          : 'admin.saveFailed',
      );
    } finally {
      this.savingStatus.set(false);
    }
  }

  setOrderNumber(event: Event): void {
    this.orderNumber.set((event.target as HTMLInputElement).value);
  }

  setCustomerEmail(event: Event): void {
    this.customerEmail.set((event.target as HTMLInputElement).value);
  }

  setOrderStatus(event: Event): void {
    this.orderStatus.set((event.target as HTMLSelectElement).value);
  }

  setNextStatus(event: Event): void {
    this.nextStatus.set((event.target as HTMLSelectElement).value);
  }

  statusAfter(status: string): string {
    return status === 'Paid' ? 'Processing' : status === 'Processing' ? 'Shipped' : status === 'Shipped' ? 'Delivered' : status === 'PendingPayment' ? 'Cancelled' : '';
  }
}
