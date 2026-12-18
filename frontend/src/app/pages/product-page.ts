import { CurrencyPipe, isPlatformBrowser } from '@angular/common';
import { Component, DOCUMENT, computed, inject, PLATFORM_ID, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { TranslocoPipe } from '@jsverse/transloco';
import { ProductPageData } from '../catalog/catalog.resolvers';
import { LocaleService } from '../core/locale.service';
import { StorefrontConfigService } from '../core/storefront-config.service';
import { CartService } from '../cart/cart.service';

const EMPTY_PRODUCT: ProductPageData = { product: null, failed: false };

function isProductPageData(value: unknown): value is ProductPageData {
  return typeof value === 'object' && value !== null && 'product' in value && 'failed' in value;
}

@Component({
  selector: 'app-product-page',
  imports: [CurrencyPipe, RouterLink, TranslocoPipe],
  templateUrl: './product-page.html',
})
export class ProductPage {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly cart = inject(CartService);
  readonly addedProductId = signal<number | null>(null);

  readonly formatLocale = inject(LocaleService).formatLocale;
  readonly currency = inject(StorefrontConfigService).currency.asReadonly();
  readonly data = toSignal(
    inject(ActivatedRoute).data.pipe(
      map((routeData) => {
        const resolved: unknown = routeData['product'];
        return isProductPageData(resolved) ? resolved : EMPTY_PRODUCT;
      }),
    ),
    { initialValue: EMPTY_PRODUCT },
  );

  retry(): void {
    if (isPlatformBrowser(this.platformId)) {
      this.document.defaultView?.location.reload();
    }
  }

  addToCart(): void {
    const product = this.data().product;
    if (!product) {
      return;
    }
    this.cart.addProduct(product);
    this.addedProductId.set(product.id);
  }
  readonly cartQuantity = computed(() => {
    const product = this.data().product;
    if (!product) {
      return 0;
    }
    return this.cart.items().find((item) => item.productId === product.id)?.quantity ?? 0;
  });

  decrementQuantity(): void {
    const product = this.data().product;
    if (!product) {
      return;
    }

    const current = this.cartQuantity();
    if (current <= 1) {
      this.cart.removeProduct(product.id);
      return;
    }
    this.cart.setQuantity(product.id, current - 1);
  }
}
