import {
  inject,
  Injectable,
  InjectionToken,
  makeStateKey,
  PLATFORM_ID,
  signal,
  TransferState,
} from '@angular/core';
import { isPlatformBrowser, isPlatformServer } from '@angular/common';

const STORE_CURRENCY_STATE = makeStateKey<string>('storefront-currency');

export const STORE_CURRENCY = new InjectionToken<string>('STORE_CURRENCY', {
  providedIn: 'root',
  factory: () => 'EUR',
});

@Injectable({ providedIn: 'root' })
export class StorefrontConfigService {
  private readonly configuredCurrency = inject(STORE_CURRENCY);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly transferState = inject(TransferState);

  readonly currency = signal('EUR');

  initialize(): void {
    if (!/^[A-Z]{3}$/.test(this.configuredCurrency)) {
      throw new Error('STORE_CURRENCY must be a three-letter uppercase currency code.');
    }

    if (isPlatformServer(this.platformId)) {
      this.currency.set(this.configuredCurrency);
      this.transferState.set(STORE_CURRENCY_STATE, this.configuredCurrency);
      return;
    }

    if (isPlatformBrowser(this.platformId)) {
      const transferredCurrency = this.transferState.get(
        STORE_CURRENCY_STATE,
        this.configuredCurrency,
      );
      if (!/^[A-Z]{3}$/.test(transferredCurrency)) {
        throw new Error('The transferred storefront currency is invalid.');
      }
      this.currency.set(transferredCurrency);
      this.transferState.remove(STORE_CURRENCY_STATE);
    }
  }
}
