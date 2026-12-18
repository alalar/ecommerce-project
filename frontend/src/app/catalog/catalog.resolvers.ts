import { HttpErrorResponse } from '@angular/common/http';
import { ResolveFn } from '@angular/router';
import { forkJoin, map, of, catchError } from 'rxjs';
import {
  CatalogApiService,
  PagedResult,
  ProductCategory,
  ProductDetails,
  ProductListItem,
} from './catalog-api.service';
import { LocaleService } from '../core/locale.service';
import { inject } from '@angular/core';

export interface CatalogPageData {
  categories: ProductCategory[];
  products: PagedResult<ProductListItem>;
  selectedCategory: string | null;
  failed: boolean;
}

export interface ProductPageData {
  product: ProductDetails | null;
  failed: boolean;
}

const EMPTY_PRODUCTS: PagedResult<ProductListItem> = {
  items: [],
  page: 1,
  pageSize: 12,
  totalCount: 0,
};

export const catalogPageResolver: ResolveFn<CatalogPageData> = (route) => {
  const catalogApi = inject(CatalogApiService);
  const language = inject(LocaleService).translationLanguage();
  const selectedCategory = route.queryParamMap.get('category');

  return forkJoin({
    categories: catalogApi.getCategories(language),
    products: catalogApi.getProducts(language, selectedCategory),
  }).pipe(
    map((result) => ({ ...result, selectedCategory, failed: false })),
    catchError(() =>
      of({
        categories: [],
        products: EMPTY_PRODUCTS,
        selectedCategory,
        failed: true,
      }),
    ),
  );
};

export const productPageResolver: ResolveFn<ProductPageData> = (route) => {
  const catalogApi = inject(CatalogApiService);
  const language = inject(LocaleService).translationLanguage();
  const slug = route.paramMap.get('slug');
  if (!slug) {
    return of({ product: null, failed: false });
  }

  return catalogApi.getProduct(slug, language).pipe(
    map((product) => ({ product, failed: false })),
    catchError((error: unknown) =>
      of({
        product: null,
        failed: !(error instanceof HttpErrorResponse && error.status === 404),
      }),
    ),
  );
};
