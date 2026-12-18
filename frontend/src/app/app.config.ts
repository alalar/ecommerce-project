import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { provideRouter, withRouterConfig } from '@angular/router';

import { routes } from './app.routes';
import { provideClientHydration, withEventReplay } from '@angular/platform-browser';
import {
  provideHttpClient,
  withFetch,
  withInterceptors,
  withXsrfConfiguration,
} from '@angular/common/http';
import { TranslocoStaticLoader } from './transloco-loader';
import { provideTransloco } from '@jsverse/transloco';
import { apiContextInterceptor } from './core/api-context.interceptor';
import { LocaleService } from './core/locale.service';
import { StorefrontConfigService } from './core/storefront-config.service';
import localeEnGb from '@angular/common/locales/en-GB';
import localeEs from '@angular/common/locales/es';

registerLocaleData(localeEnGb, 'en-GB');
registerLocaleData(localeEs, 'es-ES');

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withRouterConfig({ onSameUrlNavigation: 'reload' })),
    provideClientHydration(withEventReplay()),
    provideHttpClient(
      withFetch(),
      withInterceptors([apiContextInterceptor]),
      withXsrfConfiguration({
        cookieName: 'XSRF-TOKEN',
        headerName: 'X-CSRF-TOKEN',
      }),
    ),
    provideTransloco({
      config: {
        availableLangs: ['en', 'es'],
        defaultLang: 'es',
        // Remove this option if your application doesn't support changing language in runtime.
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      loader: TranslocoStaticLoader,
    }),
    provideAppInitializer(() => inject(LocaleService).initialize()),
    provideAppInitializer(() => inject(StorefrontConfigService).initialize()),
  ],
};
