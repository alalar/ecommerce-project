import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { ProductListItem } from '../catalog/catalog-api.service';
import { CartService } from './cart.service';

describe('CartService', () => {
  it('adds available products, updates quantities, and persists only cart data', () => {
    const values = new Map<string, string>();
    const storage = {
      getItem: (key: string) => values.get(key) ?? null,
      setItem: (key: string, value: string) => values.set(key, value),
    };
    TestBed.configureTestingModule({
      providers: [
        CartService,
        { provide: PLATFORM_ID, useValue: 'browser' },
        { provide: DOCUMENT, useValue: { defaultView: { localStorage: storage } } },
      ],
    });

    const cart = TestBed.inject(CartService);
    cart.initialize();
    cart.addProduct(product);
    cart.addProduct(product);
    cart.addProduct({ ...product, id: 12, isInStock: false });
    cart.setQuantity(product.id, 3);

    expect(cart.itemCount()).toBe(3);
    expect(cart.subtotal()).toBeCloseTo(149.85, 2);
    expect(cart.items()).toHaveLength(1);
    expect(values.size).toBe(1);
    expect(values.values().next().value).not.toContain('accessToken');
  });

  it('does not access browser storage while rendering on the server', () => {
    const document = {
      get defaultView(): never {
        throw new Error('Browser storage must not be accessed during SSR.');
      },
    };
    TestBed.configureTestingModule({
      providers: [
        CartService,
        { provide: PLATFORM_ID, useValue: 'server' },
        { provide: DOCUMENT, useValue: document },
      ],
    });

    const cart = TestBed.inject(CartService);
    expect(() => {
      cart.initialize();
      cart.addProduct(product);
    }).not.toThrow();
    expect(cart.items()).toHaveLength(1);
  });
});

const product: ProductListItem = {
  id: 11,
  sku: 'WOOD-11',
  urlSlug: 'oak-floor',
  name: 'Oak floor',
  description: 'Solid oak flooring',
  price: 49.95,
  taxPercentage: 21,
  salesUnitName: 'Box',
  salesUnitShortName: 'box',
  coveragePerUnit: 1.2,
  isInStock: true,
  mainImageUrl: null,
};
