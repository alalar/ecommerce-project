import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { AdminApiService } from './admin-api.service';

@Component({
  selector: 'app-admin-dashboard-page',
  imports: [RouterLink, TranslocoPipe],
  templateUrl: './admin-dashboard-page.html',
})
export class AdminDashboardPage implements OnInit {
  private readonly api = inject(AdminApiService);

  readonly loading = signal(true);
  readonly error = signal(false);
  readonly metrics = signal({ orders: 0, products: 0, paymentLogs: 0 });

  ngOnInit(): void {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(false);
    try {
      const [orders, products, paymentLogs] = await Promise.all([
        this.api.searchOrders({ page: 1, pageSize: 1 }),
        this.api.getProducts(),
        this.api.searchPaymentLogs({ page: 1, pageSize: 1 }),
      ]);
      this.metrics.set({
        orders: orders.totalCount,
        products: products.length,
        paymentLogs: paymentLogs.totalCount,
      });
    } catch {
      this.error.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}
