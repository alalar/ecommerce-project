import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import {
  AdminApiService,
  AdminProduct,
  ProductCategory,
  SalesUnit,
  VatRate,
} from './admin-api.service';

interface ProductForm {
  sku: string;
  upc: string;
  ean: string;
  externalId: string;
  urlSlug: string;
  price: number;
  vatRateId: number;
  productCategoryId: number;
  salesUnitId: number;
  coveragePerUnit: number | null;
  weightKg: number | null;
  lengthCm: number | null;
  widthCm: number | null;
  heightCm: number | null;
  stockQuantity: number;
  isActive: boolean;
  nameEs: string;
  descriptionEs: string;
  nameEn: string;
  descriptionEn: string;
  images: { imageUrl: string; altText: string; isMain: boolean; displayOrder: number }[];
}

function emptyForm(): ProductForm {
  return {
    sku: '',
    upc: '',
    ean: '',
    externalId: '',
    urlSlug: '',
    price: 0,
    vatRateId: 0,
    productCategoryId: 0,
    salesUnitId: 0,
    coveragePerUnit: null,
    weightKg: null,
    lengthCm: null,
    widthCm: null,
    heightCm: null,
    stockQuantity: 0,
    isActive: true,
    nameEs: '',
    descriptionEs: '',
    nameEn: '',
    descriptionEn: '',
    images: [],
  };
}

@Component({
  selector: 'app-admin-catalog-page',
  imports: [CurrencyPipe, FormsModule, TranslocoPipe],
  templateUrl: './admin-catalog-page.html',
})
export class AdminCatalogPage implements OnInit {
  private readonly api = inject(AdminApiService);

  readonly products = signal<AdminProduct[]>([]);
  readonly categories = signal<ProductCategory[]>([]);
  readonly vatRates = signal<VatRate[]>([]);
  readonly salesUnits = signal<SalesUnit[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly search = signal('');
  readonly selectedId = signal<number | null>(null);
  readonly confirmDeactivateId = signal<number | null>(null);
  form = emptyForm();

  get filteredProducts(): AdminProduct[] {
    const query = this.search().trim().toLowerCase();
    return query
      ? this.products().filter((product) =>
          [product.sku, product.urlSlug, this.productName(product, 'es')]
            .some((value) => value.toLowerCase().includes(query)),
        )
      : this.products();
  }

  ngOnInit(): void {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.errorKey.set(null);
    try {
      const [products, categories, vatRates, salesUnits] = await Promise.all([
        this.api.getProducts(),
        this.api.getCategories(),
        this.api.getVatRates(),
        this.api.getSalesUnits(),
      ]);
      this.products.set(products);
      this.categories.set(categories);
      this.vatRates.set(vatRates);
      this.salesUnits.set(salesUnits);
    } catch {
      this.errorKey.set('admin.loadFailed');
    } finally {
      this.loading.set(false);
    }
  }

  setSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  categoryName(category: ProductCategory): string {
    return category.translations.find((item) => item.languageCode === 'es')?.name ?? category.urlSlug;
  }

  salesUnitName(unit: SalesUnit): string {
    return unit.translations.find((item) => item.languageCode === 'es')?.name ?? unit.code;
  }

  startNew(): void {
    this.selectedId.set(null);
    this.form = {
      ...emptyForm(),
      vatRateId: this.vatRates().find((item) => item.isActive)?.id ?? 0,
      productCategoryId: this.categories().find((item) => item.isActive)?.id ?? 0,
      salesUnitId: this.salesUnits().find((item) => item.isActive)?.id ?? 0,
    };
    this.errorKey.set(null);
  }

  edit(product: AdminProduct): void {
    const es = product.translations.find((item) => item.languageCode === 'es');
    const en = product.translations.find((item) => item.languageCode === 'en');
    this.selectedId.set(product.id);
    this.form = {
      sku: product.sku,
      upc: product.upc ?? '',
      ean: product.ean ?? '',
      externalId: product.externalId ?? '',
      urlSlug: product.urlSlug,
      price: product.price,
      vatRateId: product.vatRateId,
      productCategoryId: product.productCategoryId,
      salesUnitId: product.salesUnitId,
      coveragePerUnit: product.coveragePerUnit,
      weightKg: product.weightKg,
      lengthCm: product.lengthCm,
      widthCm: product.widthCm,
      heightCm: product.heightCm,
      stockQuantity: product.stockQuantity,
      isActive: product.isActive,
      nameEs: es?.name ?? '',
      descriptionEs: es?.description ?? '',
      nameEn: en?.name ?? '',
      descriptionEn: en?.description ?? '',
      images: product.images.map((image) => ({
        imageUrl: image.imageUrl,
        altText: image.altText ?? '',
        isMain: image.isMain,
        displayOrder: image.displayOrder,
      })),
    };
    this.errorKey.set(null);
  }

  async save(): Promise<void> {
    if (this.saving()) {
      return;
    }
    this.saving.set(true);
    this.errorKey.set(null);
    try {
      const saved = await this.api.saveProduct(this.selectedId(), {
        sku: this.form.sku.trim().toUpperCase(),
        upc: this.form.upc.trim() || null,
        ean: this.form.ean.trim() || null,
        externalId: this.form.externalId.trim() || null,
        urlSlug: this.form.urlSlug.trim().toLowerCase(),
        price: this.form.price,
        vatRateId: this.form.vatRateId,
        productCategoryId: this.form.productCategoryId,
        salesUnitId: this.form.salesUnitId,
        coveragePerUnit: this.form.coveragePerUnit,
        weightKg: this.form.weightKg,
        lengthCm: this.form.lengthCm,
        widthCm: this.form.widthCm,
        heightCm: this.form.heightCm,
        stockQuantity: this.form.stockQuantity,
        isActive: this.form.isActive,
        translations: [
          { languageCode: 'es', name: this.form.nameEs.trim(), description: this.form.descriptionEs.trim() },
          { languageCode: 'en', name: this.form.nameEn.trim(), description: this.form.descriptionEn.trim() },
        ],
        images: this.form.images.map((image) => ({
          imageUrl: image.imageUrl.trim(),
          altText: image.altText.trim() || null,
          isMain: image.isMain,
          displayOrder: image.displayOrder,
        })),
      });
      this.selectedId.set(saved.id);
      await this.load();
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'admin.catalog.duplicate'
          : error instanceof HttpErrorResponse && error.status === 400
            ? 'admin.catalog.invalid'
            : 'admin.saveFailed',
      );
    } finally {
      this.saving.set(false);
    }
  }

  async deactivate(product: AdminProduct): Promise<void> {
    this.saving.set(true);
    this.errorKey.set(null);
    try {
      await this.api.deactivateProduct(product.id);
      this.confirmDeactivateId.set(null);
      if (this.selectedId() === product.id) {
        this.selectedId.set(null);
        this.form = emptyForm();
      }
      await this.load();
    } catch {
      this.errorKey.set('admin.saveFailed');
    } finally {
      this.saving.set(false);
    }
  }

  productName(product: AdminProduct, languageCode: 'es' | 'en'): string {
    return product.translations.find((item) => item.languageCode === languageCode)?.name ?? product.sku;
  }

  addImage(): void {
    this.form.images.push({
      imageUrl: '',
      altText: '',
      isMain: this.form.images.length === 0,
      displayOrder: this.form.images.length,
    });
  }

  removeImage(index: number): void {
    this.form.images.splice(index, 1);
    if (this.form.images.length > 0 && !this.form.images.some((image) => image.isMain)) {
      this.form.images[0].isMain = true;
    }
    this.form.images.forEach((image, order) => image.displayOrder = order);
  }

  setMainImage(index: number): void {
    this.form.images.forEach((image, currentIndex) => image.isMain = currentIndex === index);
  }
}
