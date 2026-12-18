import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-base-url.token';
import { TranslationLanguage } from '../core/locale.service';

export interface ProductCategory {
  id: number;
  urlSlug: string;
  name: string;
  description: string;
  displayOrder: number;
}

export interface ProductListItem {
  id: number;
  sku: string;
  urlSlug: string;
  name: string;
  description: string;
  price: number;
  taxPercentage: number;
  salesUnitName: string;
  salesUnitShortName: string;
  coveragePerUnit: number | null;
  isInStock: boolean;
  mainImageUrl: string | null;
}

export interface ProductImage {
  imageUrl: string;
  altText: string | null;
  isMain: boolean;
  displayOrder: number;
}

export interface ProductDetails extends Omit<ProductListItem, 'mainImageUrl'> {
  upc: string | null;
  ean: string | null;
  weightKg: number | null;
  lengthCm: number | null;
  widthCm: number | null;
  heightCm: number | null;
  categorySlug: string;
  categoryName: string;
  images: ProductImage[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

@Injectable({ providedIn: 'root' })
export class CatalogApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');

  getCategories(languageCode: TranslationLanguage): Observable<ProductCategory[]> {
    const params = new HttpParams().set('languageCode', languageCode);
    return this.http.get<ProductCategory[]>(`${this.baseUrl}/catalog/categories`, { params });
  }

  getProducts(
    languageCode: TranslationLanguage,
    categorySlug: string | null,
    page = 1,
    pageSize = 12,
  ): Observable<PagedResult<ProductListItem>> {
    let params = new HttpParams()
      .set('languageCode', languageCode)
      .set('page', page)
      .set('pageSize', pageSize);
    if (categorySlug) {
      params = params.set('categorySlug', categorySlug);
    }
    return this.http.get<PagedResult<ProductListItem>>(`${this.baseUrl}/catalog/products`, {
      params,
    });
  }

  getProduct(slug: string, languageCode: TranslationLanguage): Observable<ProductDetails> {
    const params = new HttpParams().set('languageCode', languageCode);
    return this.http.get<ProductDetails>(
      `${this.baseUrl}/catalog/products/${encodeURIComponent(slug)}`,
      { params },
    );
  }
}
