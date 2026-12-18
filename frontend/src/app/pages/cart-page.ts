import { CurrencyPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { CartService } from '../cart/cart.service';
import { LocaleService } from '../core/locale.service';
import { StorefrontConfigService } from '../core/storefront-config.service';

@Component({
  selector: 'app-cart-page',
  imports: [CurrencyPipe, RouterLink, TranslocoPipe],
  templateUrl: './cart-page.html',
})
export class CartPage {
  readonly cart = inject(CartService);
  private readonly router = inject(Router);
  readonly formatLocale = inject(LocaleService).formatLocale;
  readonly currency = inject(StorefrontConfigService).currency.asReadonly();

  increase(productId: number, quantity: number): void {
    this.cart.setQuantity(productId, quantity + 1);
  }

  decrease(productId: number, quantity: number): void {
    if (quantity > 1) {
      this.cart.setQuantity(productId, quantity - 1);
    }
  }

  goToCheckout(): void {
    if (!this.cart.hasUnavailableItems()) {
      void this.router.navigateByUrl('/checkout');
    }
  }
}
