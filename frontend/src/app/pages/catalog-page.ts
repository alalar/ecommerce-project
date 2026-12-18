import { CurrencyPipe } from '@angular/common';
import { Component, computed, DOCUMENT, inject, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { TranslocoPipe } from '@jsverse/transloco';
import { CatalogPageData } from '../catalog/catalog.resolvers';
import { LocaleService } from '../core/locale.service';
import { StorefrontConfigService } from '../core/storefront-config.service';
import { CartService } from '../cart/cart.service';
import { ProductListItem } from '../catalog/catalog-api.service';

const EMPTY_CATALOG: CatalogPageData = {
  categories: [],
  products: { items: [], page: 1, pageSize: 12, totalCount: 0 },
  selectedCategory: null,
  failed: false,
};

function isCatalogPageData(value: unknown): value is CatalogPageData {
  if (typeof value !== 'object' || value === null) {
    return false;
  }
  return 'categories' in value && 'products' in value && 'failed' in value;
}

@Component({
  selector: 'app-catalog-page',
  imports: [CurrencyPipe, RouterLink, TranslocoPipe],
  templateUrl: './catalog-page.html',
})
export class CatalogPage {
  private readonly route = inject(ActivatedRoute);
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  readonly data = toSignal(
    this.route.data.pipe(
      map((routeData) => {
        const resolved: unknown = routeData['catalog'];
        return isCatalogPageData(resolved) ? resolved : EMPTY_CATALOG;
      }),
    ),
    { initialValue: EMPTY_CATALOG },
  );

  readonly formatLocale = inject(LocaleService).formatLocale;
  readonly currency = inject(StorefrontConfigService).currency.asReadonly();
  private readonly cart = inject(CartService);

  retry(): void {
    if (isPlatformBrowser(this.platformId)) {
      this.document.defaultView?.location.reload();
    }
  }

  addToCart(product: ProductListItem): void {
    this.cart.addProduct(product);
  }

  readonly cartQuantities = computed(() => {
    const quantities = new Map<number, number>();
    for (const item of this.cart.items()) {
      quantities.set(item.productId, item.quantity);
    }
    return quantities;
  });
  decrementQuantity(productId: number, currentQuantity: number): void {
    if (currentQuantity <= 1) {
      this.cart.removeProduct(productId);
      return;
    }
    this.cart.setQuantity(productId, currentQuantity - 1);
  }
}
