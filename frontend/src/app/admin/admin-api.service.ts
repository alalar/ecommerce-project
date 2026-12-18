import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../core/api-base-url.token';

export interface AdminPage<T> {
  page: number;
  pageSize: number;
  totalCount: number;
  items: T[];
}

export interface AdminOrderSummary {
  id: number;
  orderNumber: string;
  orderDateUtc: string;
  orderStatus: string;
  currency: string;
  total: number;
  paymentMethodCode: string;
}

export interface AdminOrderDetails extends AdminOrderSummary {
  customerId: number | null;
  externalId: string | null;
  externalId2: string | null;
  deliveryDateUtc: string | null;
  languageCode: string;
  customer: { fullNameOrCompany: string; email: string; phone?: string | null };
  invoice: { fullNameOrCompany: string; email: string; phone?: string | null } | null;
  contactAddress: AdminAddress | null;
  invoiceAddress: AdminAddress;
  deliveryAddress: AdminAddress;
  paymentTransactionId: string | null;
  totalNet: number;
  totalTax: number;
  totalWeightKg: number;
  totalSizeM2: number;
  shippingZoneId: number | null;
  shippingTotalNet: number;
  shippingTotalTax: number;
  shippingTotal: number;
  paymentReviewRequired: boolean;
  lines: {
    productId: number;
    productSku: string;
    productName: string;
    quantity: number;
    unitPrice: number;
    taxPercentage: number;
    totalNet: number;
    totalTax: number;
    total: number;
    totalWeightKg: number;
    totalSizeM2: number;
  }[];
}

export interface AdminAddress {
  street: string;
  city: string;
  postalCode: string;
  province: string;
  countryCode: string;
}

export interface Translation {
  languageCode: 'es' | 'en';
  name?: string;
  shortName?: string;
  description?: string;
  estimatedDeliveryText?: string | null;
}

export interface CategoryUpsertRequest {
  urlSlug: string;
  isActive: boolean;
  displayOrder: number;
  translations: { languageCode: 'es' | 'en'; name: string; description: string }[];
}

export interface VatRateUpsertRequest {
  percentage: number;
  isDefault: boolean;
  isActive: boolean;
  translations: { languageCode: 'es' | 'en'; description: string }[];
}

export interface SalesUnitUpsertRequest {
  code: string;
  isActive: boolean;
  translations: { languageCode: 'es' | 'en'; name: string; shortName: string }[];
}

export interface ProductUpsertRequest {
  sku: string;
  upc: string | null;
  ean: string | null;
  externalId: string | null;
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
  translations: { languageCode: 'es' | 'en'; name: string; description: string }[];
  images: { imageUrl: string; altText: string | null; isMain: boolean; displayOrder: number }[];
}

export interface ShippingZoneUpsertRequest {
  code: string;
  countryCodes: string;
  postalCodePrefixes: string | null;
  freeShippingThreshold: number | null;
  isActive: boolean;
  translations: {
    languageCode: 'es' | 'en';
    name: string;
    estimatedDeliveryText: string | null;
  }[];
  rates: { minWeightKg: number; maxWeightKg: number; price: number; vatRateId: number; isActive: boolean }[];
}

export interface PaymentMethodUpsertRequest {
  code: string;
  isActive: boolean;
  displayOrder: number;
  translations: { languageCode: 'es' | 'en'; name: string; description: string | null }[];
}

export interface CreateAdminUserRequest {
  email: string;
  password: string;
  fullName: string;
  role: 'Admin' | 'SuperAdmin';
}

export interface UpdateAdminUserRequest {
  email: string;
  fullName: string;
  role: 'Admin' | 'SuperAdmin';
  isActive: boolean;
}

export interface ProductCategory {
  id: number;
  urlSlug: string;
  isActive: boolean;
  displayOrder: number;
  translations: (Translation & { id: number })[];
}

export interface VatRate {
  id: number;
  percentage: number;
  isDefault: boolean;
  isActive: boolean;
  translations: (Translation & { id: number })[];
}

export interface SalesUnit {
  id: number;
  code: string;
  isActive: boolean;
  translations: (Translation & { id: number })[];
}

export interface ProductImage {
  id?: number;
  imageUrl: string;
  altText: string | null;
  isMain: boolean;
  displayOrder: number;
}

export interface AdminProduct {
  id: number;
  sku: string;
  upc: string | null;
  ean: string | null;
  externalId: string | null;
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
  createdAtUtc: string;
  translations: (Translation & { id: number })[];
  images: ProductImage[];
}

export interface ShippingRate {
  id?: number;
  minWeightKg: number;
  maxWeightKg: number;
  price: number;
  vatRateId: number;
  isActive: boolean;
}

export interface ShippingZone {
  id: number;
  code: string;
  countryCodes: string;
  postalCodePrefixes: string | null;
  freeShippingThreshold: number | null;
  isActive: boolean;
  translations: (Translation & { id: number })[];
  rates: ShippingRate[];
}

export interface PaymentMethod {
  id: number;
  code: string;
  isActive: boolean;
  displayOrder: number;
  translations: (Translation & { id: number })[];
}

export interface AdminUser {
  id: number;
  email: string;
  fullName: string;
  role: 'Admin' | 'SuperAdmin';
  isActive: boolean;
  createdAtUtc: string;
  lastLoginAtUtc: string | null;
}

export interface PaymentLog {
  id: number;
  orderHeaderId: number | null;
  orderNumber: string | null;
  paymentGateway: string;
  paymentAttemptNumber: number | null;
  paymentOperationId: string | null;
  providerOrderId: string | null;
  eventType: string;
  gatewayResponseCode: string | null;
  isSuccess: boolean;
  rawPayload: string;
  createdAtUtc: string;
}

@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');

  searchOrders(filters: {
    page: number;
    pageSize: number;
    orderStatus?: string;
    orderNumber?: string;
    customerEmail?: string;
  }): Promise<AdminPage<AdminOrderSummary>> {
    let params = new HttpParams()
      .set('page', filters.page)
      .set('pageSize', filters.pageSize);
    if (filters.orderStatus) params = params.set('orderStatus', filters.orderStatus);
    if (filters.orderNumber) params = params.set('orderNumber', filters.orderNumber);
    if (filters.customerEmail) params = params.set('customerEmail', filters.customerEmail);
    return firstValueFrom(this.http.get<AdminPage<AdminOrderSummary>>(`${this.baseUrl}/admin/orders`, { params }));
  }

  getOrder(orderNumber: string): Promise<AdminOrderDetails> {
    return firstValueFrom(this.http.get<AdminOrderDetails>(`${this.baseUrl}/admin/orders/${encodeURIComponent(orderNumber)}`));
  }

  updateOrderStatus(orderNumber: string, orderStatus: string): Promise<AdminOrderDetails> {
    return firstValueFrom(this.http.put<AdminOrderDetails>(
      `${this.baseUrl}/admin/orders/${encodeURIComponent(orderNumber)}/status`,
      { orderStatus },
    ));
  }

  getCategories(): Promise<ProductCategory[]> {
    return firstValueFrom(this.http.get<ProductCategory[]>(`${this.baseUrl}/admin/catalog/categories`));
  }

  saveCategory(id: number | null, request: CategoryUpsertRequest): Promise<ProductCategory> {
    const url = `${this.baseUrl}/admin/catalog/categories${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<ProductCategory>(url, request)
      : this.http.put<ProductCategory>(url, request));
  }

  deactivateCategory(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/catalog/categories/${id}`));
  }

  getVatRates(): Promise<VatRate[]> {
    return firstValueFrom(this.http.get<VatRate[]>(`${this.baseUrl}/admin/catalog/vat-rates`));
  }

  saveVatRate(id: number | null, request: VatRateUpsertRequest): Promise<VatRate> {
    const url = `${this.baseUrl}/admin/catalog/vat-rates${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<VatRate>(url, request)
      : this.http.put<VatRate>(url, request));
  }

  deactivateVatRate(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/catalog/vat-rates/${id}`));
  }

  getSalesUnits(): Promise<SalesUnit[]> {
    return firstValueFrom(this.http.get<SalesUnit[]>(`${this.baseUrl}/admin/catalog/sales-units`));
  }

  saveSalesUnit(id: number | null, request: SalesUnitUpsertRequest): Promise<SalesUnit> {
    const url = `${this.baseUrl}/admin/catalog/sales-units${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<SalesUnit>(url, request)
      : this.http.put<SalesUnit>(url, request));
  }

  deactivateSalesUnit(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/catalog/sales-units/${id}`));
  }

  getProducts(): Promise<AdminProduct[]> {
    return firstValueFrom(this.http.get<AdminProduct[]>(`${this.baseUrl}/admin/catalog/products`));
  }

  saveProduct(id: number | null, request: ProductUpsertRequest): Promise<AdminProduct> {
    const url = `${this.baseUrl}/admin/catalog/products${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<AdminProduct>(url, request)
      : this.http.put<AdminProduct>(url, request));
  }

  deactivateProduct(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/catalog/products/${id}`));
  }

  getShippingZones(): Promise<ShippingZone[]> {
    return firstValueFrom(this.http.get<ShippingZone[]>(`${this.baseUrl}/admin/shipping-zones`));
  }

  saveShippingZone(id: number | null, request: ShippingZoneUpsertRequest): Promise<ShippingZone> {
    const url = `${this.baseUrl}/admin/shipping-zones${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<ShippingZone>(url, request)
      : this.http.put<ShippingZone>(url, request));
  }

  deactivateShippingZone(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/shipping-zones/${id}`));
  }

  getPaymentMethods(): Promise<PaymentMethod[]> {
    return firstValueFrom(this.http.get<PaymentMethod[]>(`${this.baseUrl}/admin/payment-methods`));
  }

  savePaymentMethod(id: number | null, request: PaymentMethodUpsertRequest): Promise<PaymentMethod> {
    const url = `${this.baseUrl}/admin/payment-methods${id === null ? '' : `/${id}`}`;
    return firstValueFrom(id === null
      ? this.http.post<PaymentMethod>(url, request)
      : this.http.put<PaymentMethod>(url, request));
  }

  deactivatePaymentMethod(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(`${this.baseUrl}/admin/payment-methods/${id}`));
  }

  searchUsers(filters: { page: number; pageSize: number; search?: string }): Promise<AdminPage<AdminUser>> {
    let params = new HttpParams()
      .set('page', filters.page)
      .set('pageSize', filters.pageSize);
    if (filters.search) params = params.set('search', filters.search);
    return firstValueFrom(this.http.get<AdminPage<AdminUser>>(`${this.baseUrl}/admin/users`, { params }));
  }

  createUser(request: CreateAdminUserRequest): Promise<AdminUser> {
    return firstValueFrom(this.http.post<AdminUser>(`${this.baseUrl}/admin/users`, request));
  }

  updateUser(id: number, request: UpdateAdminUserRequest): Promise<AdminUser> {
    return firstValueFrom(this.http.put<AdminUser>(`${this.baseUrl}/admin/users/${id}`, request));
  }

  resetUserPassword(id: number, newPassword: string): Promise<void> {
    return firstValueFrom(this.http.put<void>(`${this.baseUrl}/admin/users/${id}/password`, { newPassword }));
  }

  searchPaymentLogs(filters: {
    page: number;
    pageSize: number;
    orderNumber?: string;
    paymentGateway?: string;
  }): Promise<AdminPage<PaymentLog>> {
    let params = new HttpParams()
      .set('page', filters.page)
      .set('pageSize', filters.pageSize);
    if (filters.orderNumber) params = params.set('orderNumber', filters.orderNumber);
    if (filters.paymentGateway) params = params.set('paymentGateway', filters.paymentGateway);
    return firstValueFrom(this.http.get<AdminPage<PaymentLog>>(`${this.baseUrl}/admin/payment-logs`, { params }));
  }
}
