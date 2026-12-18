import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminApiService, PaymentLog } from './admin-api.service';

const PAGE_SIZE = 25;

@Component({
  selector: 'app-admin-payment-logs-page',
  imports: [DatePipe, TranslocoPipe],
  templateUrl: './admin-payment-logs-page.html',
})
export class AdminPaymentLogsPage implements OnInit {
  private readonly api = inject(AdminApiService);

  readonly logs = signal<PaymentLog[]>([]);
  readonly loading = signal(true);
  readonly error = signal(false);
  readonly page = signal(1);
  readonly totalCount = signal(0);
  readonly orderNumber = signal('');
  readonly gateway = signal('');
  readonly expandedId = signal<number | null>(null);

  get pageCount(): number {
    return Math.max(1, Math.ceil(this.totalCount() / PAGE_SIZE));
  }

  ngOnInit(): void {
    void this.load();
  }

  async load(page = this.page()): Promise<void> {
    this.loading.set(true);
    this.error.set(false);
    try {
      const result = await this.api.searchPaymentLogs({
        page,
        pageSize: PAGE_SIZE,
        orderNumber: this.orderNumber().trim() || undefined,
        paymentGateway: this.gateway() || undefined,
      });
      this.logs.set(result.items);
      this.totalCount.set(result.totalCount);
      this.page.set(result.page);
    } catch {
      this.error.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  setOrderNumber(event: Event): void {
    this.orderNumber.set((event.target as HTMLInputElement).value);
  }

  setGateway(event: Event): void {
    this.gateway.set((event.target as HTMLSelectElement).value);
  }
}
