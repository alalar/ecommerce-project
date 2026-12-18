import { computed, DOCUMENT, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { ProductDetails, ProductListItem } from '../catalog/catalog-api.service';

export interface CartItem {
  productId: number;
  urlSlug: string;
  name: string;
  price: number;
  salesUnitShortName: string;
  isInStock: boolean;
  quantity: number;
}

const CART_STORAGE_KEY = 'madera-viva-cart-v1';

function isCartItem(value: unknown): value is CartItem {
  if (typeof value !== 'object' || value === null) {
    return false;
  }

  const item = value as Record<string, unknown>;
  return (
    Number.isInteger(item['productId']) &&
    typeof item['urlSlug'] === 'string' &&
    typeof item['name'] === 'string' &&
    typeof item['price'] === 'number' &&
    Number.isFinite(item['price']) &&
    typeof item['salesUnitShortName'] === 'string' &&
    typeof item['isInStock'] === 'boolean' &&
    Number.isInteger(item['quantity']) &&
    Number(item['quantity']) > 0
  );
}

@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly itemsSignal = signal<CartItem[]>([]);
  private initialized = false;

  readonly items = this.itemsSignal.asReadonly();
  readonly itemCount = computed(() =>
    this.itemsSignal().reduce((count, item) => count + item.quantity, 0),
  );
  readonly subtotal = computed(() =>
    this.itemsSignal().reduce((total, item) => total + item.price * item.quantity, 0),
  );
  readonly hasUnavailableItems = computed(() =>
    this.itemsSignal().some((item) => !item.isInStock),
  );
  readonly storageWarning = signal(false);

  initialize(): void {
    if (this.initialized || !isPlatformBrowser(this.platformId)) {
      return;
    }

    this.initialized = true;
    try {
      const storage = this.document.defaultView?.localStorage;
      const stored = storage?.getItem(CART_STORAGE_KEY);
      if (!stored) {
        return;
      }

      const parsed: unknown = JSON.parse(stored);
      if (!Array.isArray(parsed) || !parsed.every(isCartItem)) {
        this.storageWarning.set(true);
        return;
      }
      this.itemsSignal.set(parsed);
    } catch {
      this.storageWarning.set(true);
    }
  }

  addProduct(product: ProductListItem | ProductDetails): void {
    if (!product.isInStock) {
      return;
    }

    const items = this.itemsSignal();
    const existing = items.find((item) => item.productId === product.id);
    const updated = existing
      ? items.map((item) =>
          item.productId === product.id
            ? {
                ...this.toCartItem(product),
                quantity: item.quantity + 1,
              }
            : item,
        )
      : [...items, this.toCartItem(product)];

    this.save(updated);
  }

  setQuantity(productId: number, quantity: number): void {
    if (!Number.isInteger(quantity) || quantity < 1) {
      return;
    }
    this.save(
      this.itemsSignal().map((item) =>
        item.productId === productId ? { ...item, quantity } : item,
      ),
    );
  }

  refreshProduct(product: ProductDetails): void {
    this.save(
      this.itemsSignal().map((item) =>
        item.productId === product.id
          ? {
              ...item,
              name: product.name,
              price: product.price,
              salesUnitShortName: product.salesUnitShortName,
              isInStock: product.isInStock,
            }
          : item,
      ),
    );
  }

  removeProduct(productId: number): void {
    this.save(this.itemsSignal().filter((item) => item.productId !== productId));
  }

  clear(): void {
    this.save([]);
  }

  private toCartItem(product: ProductListItem | ProductDetails): CartItem {
    return {
      productId: product.id,
      urlSlug: product.urlSlug,
      name: product.name,
      price: product.price,
      salesUnitShortName: product.salesUnitShortName,
      isInStock: product.isInStock,
      quantity: 1,
    };
  }

  private save(items: CartItem[]): void {
    this.itemsSignal.set(items);
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    try {
      this.document.defaultView?.localStorage.setItem(CART_STORAGE_KEY, JSON.stringify(items));
    } catch {
      this.storageWarning.set(true);
    }
  }
}
