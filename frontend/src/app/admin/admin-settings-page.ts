import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoPipe } from '@jsverse/transloco';
import {
  AdminApiService,
  PaymentMethod,
  ProductCategory,
  SalesUnit,
  ShippingZone,
  VatRate,
} from './admin-api.service';

type SettingsTab = 'categories' | 'vat' | 'units' | 'shipping' | 'payments';

interface SettingsForm {
  code: string;
  slug: string;
  countryCodes: string;
  postalCodePrefixes: string;
  displayOrder: number;
  percentage: number;
  freeShippingThreshold: number | null;
  active: boolean;
  isDefault: boolean;
  nameEs: string;
  descriptionEs: string;
  shortNameEs: string;
  deliveryEs: string;
  nameEn: string;
  descriptionEn: string;
  shortNameEn: string;
  deliveryEn: string;
  rates: { minWeightKg: number; maxWeightKg: number; price: number; vatRateId: number; isActive: boolean }[];
}

function emptyForm(): SettingsForm {
  return {
    code: '',
    slug: '',
    countryCodes: 'ES',
    postalCodePrefixes: '',
    displayOrder: 0,
    percentage: 0,
    freeShippingThreshold: null,
    active: true,
    isDefault: false,
    nameEs: '',
    descriptionEs: '',
    shortNameEs: '',
    deliveryEs: '',
    nameEn: '',
    descriptionEn: '',
    shortNameEn: '',
    deliveryEn: '',
    rates: [],
  };
}

@Component({
  selector: 'app-admin-settings-page',
  imports: [FormsModule, TranslocoPipe],
  templateUrl: './admin-settings-page.html',
})
export class AdminSettingsPage implements OnInit {
  private readonly api = inject(AdminApiService);

  readonly tab = signal<SettingsTab>('categories');
  readonly tabs: { key: SettingsTab; label: string }[] = [
    { key: 'categories', label: 'admin.settings.categories' },
    { key: 'vat', label: 'admin.settings.vatRates' },
    { key: 'units', label: 'admin.settings.salesUnits' },
    { key: 'shipping', label: 'admin.settings.shippingZones' },
    { key: 'payments', label: 'admin.settings.paymentMethods' },
  ];
  readonly categories = signal<ProductCategory[]>([]);
  readonly vatRates = signal<VatRate[]>([]);
  readonly salesUnits = signal<SalesUnit[]>([]);
  readonly shippingZones = signal<ShippingZone[]>([]);
  readonly paymentMethods = signal<PaymentMethod[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly selectedId = signal<number | null>(null);
  readonly confirmDeactivateId = signal<number | null>(null);
  form = emptyForm();

  ngOnInit(): void {
    void this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.errorKey.set(null);
    try {
      const [categories, vatRates, salesUnits, shippingZones, paymentMethods] = await Promise.all([
        this.api.getCategories(),
        this.api.getVatRates(),
        this.api.getSalesUnits(),
        this.api.getShippingZones(),
        this.api.getPaymentMethods(),
      ]);
      this.categories.set(categories);
      this.vatRates.set(vatRates);
      this.salesUnits.set(salesUnits);
      this.shippingZones.set(shippingZones);
      this.paymentMethods.set(paymentMethods);
    } catch {
      this.errorKey.set('admin.loadFailed');
    } finally {
      this.loading.set(false);
    }
  }

  selectTab(tab: SettingsTab): void {
    this.tab.set(tab);
    this.selectedId.set(null);
    this.confirmDeactivateId.set(null);
    this.form = {
      ...emptyForm(),
      rates: [this.emptyRate()],
    };
    this.errorKey.set(null);
  }

  startNew(): void {
    this.selectedId.set(null);
    this.form = {
      ...emptyForm(),
      rates: [this.emptyRate()],
    };
    this.errorKey.set(null);
  }

  editCategory(item: ProductCategory): void {
    this.selectedId.set(item.id);
    this.form = {
      ...emptyForm(),
      slug: item.urlSlug,
      displayOrder: item.displayOrder,
      active: item.isActive,
      nameEs: this.translationValue(item, 'es', 'name'),
      descriptionEs: this.translationValue(item, 'es', 'description'),
      nameEn: this.translationValue(item, 'en', 'name'),
      descriptionEn: this.translationValue(item, 'en', 'description'),
    };
  }

  editVat(item: VatRate): void {
    this.selectedId.set(item.id);
    this.form = {
      ...emptyForm(),
      percentage: item.percentage,
      active: item.isActive,
      isDefault: item.isDefault,
      descriptionEs: this.translationValue(item, 'es', 'description'),
      descriptionEn: this.translationValue(item, 'en', 'description'),
    };
  }

  editUnit(item: SalesUnit): void {
    this.selectedId.set(item.id);
    this.form = {
      ...emptyForm(),
      code: item.code,
      active: item.isActive,
      nameEs: this.translationValue(item, 'es', 'name'),
      shortNameEs: this.translationValue(item, 'es', 'shortName'),
      nameEn: this.translationValue(item, 'en', 'name'),
      shortNameEn: this.translationValue(item, 'en', 'shortName'),
    };
  }

  editShipping(item: ShippingZone): void {
    this.selectedId.set(item.id);
    this.form = {
      ...emptyForm(),
      code: item.code,
      countryCodes: item.countryCodes,
      postalCodePrefixes: item.postalCodePrefixes ?? '',
      freeShippingThreshold: item.freeShippingThreshold,
      active: item.isActive,
      nameEs: this.translationValue(item, 'es', 'name'),
      deliveryEs: this.translationValue(item, 'es', 'estimatedDeliveryText'),
      nameEn: this.translationValue(item, 'en', 'name'),
      deliveryEn: this.translationValue(item, 'en', 'estimatedDeliveryText'),
      rates: item.rates.map((rate) => ({
        minWeightKg: rate.minWeightKg,
        maxWeightKg: rate.maxWeightKg,
        price: rate.price,
        vatRateId: rate.vatRateId,
        isActive: rate.isActive,
      })),
    };
  }

  editPayment(item: PaymentMethod): void {
    this.selectedId.set(item.id);
    this.form = {
      ...emptyForm(),
      code: item.code,
      displayOrder: item.displayOrder,
      active: item.isActive,
      nameEs: this.translationValue(item, 'es', 'name'),
      descriptionEs: this.translationValue(item, 'es', 'description'),
      nameEn: this.translationValue(item, 'en', 'name'),
      descriptionEn: this.translationValue(item, 'en', 'description'),
    };
  }

  async save(): Promise<void> {
    if (this.saving()) {
      return;
    }
    this.saving.set(true);
    this.errorKey.set(null);
    try {
      const translations = [
        { languageCode: 'es' as const, name: this.form.nameEs.trim(), description: this.form.descriptionEs.trim() },
        { languageCode: 'en' as const, name: this.form.nameEn.trim(), description: this.form.descriptionEn.trim() },
      ];
      const id = this.selectedId();
      switch (this.tab()) {
        case 'categories':
          await this.api.saveCategory(id, {
            urlSlug: this.form.slug.trim().toLowerCase(),
            isActive: this.form.active,
            displayOrder: this.form.displayOrder,
            translations: translations.map((item) => ({
              languageCode: item.languageCode,
              name: item.name,
              description: item.description,
            })),
          });
          break;
        case 'vat':
          await this.api.saveVatRate(id, {
            percentage: this.form.percentage,
            isActive: this.form.active,
            isDefault: this.form.isDefault,
            translations: [
              { languageCode: 'es', description: this.form.descriptionEs.trim() },
              { languageCode: 'en', description: this.form.descriptionEn.trim() },
            ],
          });
          break;
        case 'units':
          await this.api.saveSalesUnit(id, {
            code: this.form.code.trim().toUpperCase(),
            isActive: this.form.active,
            translations: [
              { languageCode: 'es', name: this.form.nameEs.trim(), shortName: this.form.shortNameEs.trim() },
              { languageCode: 'en', name: this.form.nameEn.trim(), shortName: this.form.shortNameEn.trim() },
            ],
          });
          break;
        case 'shipping':
          await this.api.saveShippingZone(id, {
            code: this.form.code.trim().toUpperCase(),
            countryCodes: this.form.countryCodes.replace(/\s+/g, '').toUpperCase(),
            postalCodePrefixes: this.form.postalCodePrefixes.replace(/\s+/g, '') || null,
            freeShippingThreshold: this.form.freeShippingThreshold,
            isActive: this.form.active,
            translations: [
              { languageCode: 'es', name: this.form.nameEs.trim(), estimatedDeliveryText: this.form.deliveryEs.trim() || null },
              { languageCode: 'en', name: this.form.nameEn.trim(), estimatedDeliveryText: this.form.deliveryEn.trim() || null },
            ],
            rates: this.form.rates.map((rate) => ({ ...rate })),
          });
          break;
        case 'payments':
          await this.api.savePaymentMethod(id, {
            code: this.form.code.trim().toUpperCase(),
            displayOrder: this.form.displayOrder,
            isActive: this.form.active,
            translations: [
              { languageCode: 'es', name: this.form.nameEs.trim(), description: this.form.descriptionEs.trim() || null },
              { languageCode: 'en', name: this.form.nameEn.trim(), description: this.form.descriptionEn.trim() || null },
            ],
          });
          break;
      }
      this.selectedId.set(null);
      this.form = emptyForm();
      await this.load();
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'admin.settings.conflict'
          : error instanceof HttpErrorResponse && error.status === 400
            ? 'admin.settings.invalid'
            : 'admin.saveFailed',
      );
    } finally {
      this.saving.set(false);
    }
  }

  async deactivate(id: number): Promise<void> {
    this.saving.set(true);
    this.errorKey.set(null);
    try {
      switch (this.tab()) {
        case 'categories': await this.api.deactivateCategory(id); break;
        case 'vat': await this.api.deactivateVatRate(id); break;
        case 'units': await this.api.deactivateSalesUnit(id); break;
        case 'shipping': await this.api.deactivateShippingZone(id); break;
        case 'payments': await this.api.deactivatePaymentMethod(id); break;
      }
      this.confirmDeactivateId.set(null);
      if (this.selectedId() === id) {
        this.selectedId.set(null);
        this.form = emptyForm();
      }
      await this.load();
    } catch (error: unknown) {
      this.errorKey.set(
        error instanceof HttpErrorResponse && error.status === 409
          ? 'admin.settings.conflict'
          : 'admin.saveFailed',
      );
    } finally {
      this.saving.set(false);
    }
  }

  addRate(): void {
    this.form.rates.push(this.emptyRate());
  }

  removeRate(index: number): void {
    this.form.rates.splice(index, 1);
  }

  itemName(item: ProductCategory | SalesUnit | ShippingZone | PaymentMethod): string {
    return this.translationValue(item, 'es', 'name') || ('code' in item ? item.code : item.urlSlug);
  }

  private translationValue(
    item: ProductCategory | VatRate | SalesUnit | ShippingZone | PaymentMethod,
    language: 'es' | 'en',
    property: 'name' | 'shortName' | 'description' | 'estimatedDeliveryText',
  ): string {
    const translation = item.translations.find((entry) => entry.languageCode === language);
    return String(translation?.[property] ?? '');
  }

  private emptyRate(): SettingsForm['rates'][number] {
    return {
      minWeightKg: 0,
      maxWeightKg: 25,
      price: 0,
      vatRateId: this.vatRates().find((rate) => rate.isActive)?.id ?? 0,
      isActive: true,
    };
  }
}
