import { mergeApplicationConfig, ApplicationConfig } from '@angular/core';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';
import { API_BASE_URL } from './core/api-base-url.token';
import { STORE_CURRENCY } from './core/storefront-config.service';

const apiInternalUrl = (process.env['API_INTERNAL_URL'] ?? 'http://localhost:5169').replace(
  /\/+$/,
  '',
);
const storeCurrency = process.env['STORE_CURRENCY'] ?? 'EUR';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(withRoutes(serverRoutes)),
    { provide: API_BASE_URL, useValue: `${apiInternalUrl}/api/v1` },
    { provide: STORE_CURRENCY, useValue: storeCurrency },
  ],
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
