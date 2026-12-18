import {
  computed,
  DOCUMENT,
  inject,
  Injectable,
  PLATFORM_ID,
  REQUEST,
  signal,
} from '@angular/core';
import { isPlatformBrowser, isPlatformServer } from '@angular/common';
import { TranslocoService } from '@jsverse/transloco';
import { Title } from '@angular/platform-browser';
import { firstValueFrom } from 'rxjs';

export type StoreLocale = 'es-ES' | 'en-GB' | 'en-US';
export type TranslationLanguage = 'es' | 'en';

const DEFAULT_LOCALE: StoreLocale = 'es-ES';

@Injectable({ providedIn: 'root' })
export class LocaleService {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly request = inject(REQUEST, { optional: true });
  private readonly transloco = inject(TranslocoService);
  private readonly title = inject(Title);

  private readonly currentLocale = signal<StoreLocale>(DEFAULT_LOCALE);
  readonly formatLocale = this.currentLocale.asReadonly();
  readonly translationLanguage = computed<TranslationLanguage>(() =>
    this.currentLocale().startsWith('es') ? 'es' : 'en',
  );

  async initialize(): Promise<void> {
    const locale = this.resolveLocale();
    this.currentLocale.set(locale);
    this.document.documentElement.lang = locale;
    await this.activateTranslationLanguage();
  }

  async setLocale(locale: StoreLocale): Promise<void> {
    this.currentLocale.set(locale);
    this.document.documentElement.lang = locale;

    if (isPlatformBrowser(this.platformId)) {
      const secure = this.document.location?.protocol === 'https:' ? '; Secure' : '';
      this.document.cookie = `lang=${locale}; Path=/; Max-Age=31536000; SameSite=Lax${secure}`;
    }

    await this.activateTranslationLanguage();
  }

  private async activateTranslationLanguage(): Promise<void> {
    const language = this.translationLanguage();
    await firstValueFrom(this.transloco.load(language));
    this.transloco.setActiveLang(language);
    this.title.setTitle(this.transloco.translate('shell.title'));
  }

  private resolveLocale(): StoreLocale {
    const cookieHeader = isPlatformServer(this.platformId)
      ? (this.request?.headers.get('cookie') ?? '')
      : isPlatformBrowser(this.platformId)
        ? this.document.cookie
        : '';
    const cookieLocale = this.localeFromCookie(cookieHeader);
    if (cookieLocale) {
      return cookieLocale;
    }

    const acceptedLanguages = isPlatformServer(this.platformId)
      ? (this.request?.headers.get('accept-language') ?? '')
      : isPlatformBrowser(this.platformId)
        ? (this.document.defaultView?.navigator.languages.join(',') ?? '')
        : '';
    return this.localeFromAcceptLanguage(acceptedLanguages) ?? DEFAULT_LOCALE;
  }

  private localeFromCookie(cookieHeader: string): StoreLocale | null {
    const value = cookieHeader
      .split(';')
      .map((cookie) => cookie.trim())
      .find((cookie) => cookie.startsWith('lang='))
      ?.slice('lang='.length);

    return value ? this.normalizeLocale(value) : null;
  }

  private localeFromAcceptLanguage(header: string): StoreLocale | null {
    const candidates = header
      .split(',')
      .map((entry, index) => {
        const [language, ...parameters] = entry.trim().split(';');
        const qualityParameter = parameters.find((parameter) => parameter.trim().startsWith('q='));
        const quality = qualityParameter ? Number(qualityParameter.trim().slice(2)) : 1;
        return { language, quality, index };
      })
      .filter((candidate) => candidate.language && candidate.quality > 0 && candidate.quality <= 1)
      .sort((left, right) => right.quality - left.quality || left.index - right.index);

    for (const candidate of candidates) {
      const locale = this.normalizeLocale(candidate.language);
      if (locale) {
        return locale;
      }
    }

    return null;
  }

  private normalizeLocale(value: string): StoreLocale | null {
    const locale = value.trim().replaceAll('_', '-').toLowerCase();
    if (locale === 'es' || locale.startsWith('es-')) {
      return 'es-ES';
    }
    if (locale === 'en-us' || locale.startsWith('en-us-')) {
      return 'en-US';
    }
    if (locale === 'en' || locale.startsWith('en-')) {
      return 'en-GB';
    }
    return null;
  }
}
