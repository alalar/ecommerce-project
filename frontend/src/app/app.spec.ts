import { CurrencyPipe } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTransloco } from '@jsverse/transloco';
import { signal } from '@angular/core';
import './app.config';
import { App } from './app';
import { LocaleService } from './core/locale.service';
import { TranslocoStaticLoader } from './transloco-loader';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideTransloco({
          config: {
            availableLangs: ['en', 'es'],
            defaultLang: 'es',
            prodMode: true,
          },
          loader: TranslocoStaticLoader,
        }),
        {
          provide: LocaleService,
          useValue: {
            formatLocale: signal('es-ES'),
            translationLanguage: signal('es'),
            setLocale: async () => undefined,
          },
        },
      ],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render the translated storefront brand', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('header a')?.textContent?.trim()).toContain('Madera Viva');
  });

  it('should format prices for the supported storefront locales', () => {
    const currencyPipe = new CurrencyPipe('en-US');

    expect(currencyPipe.transform(49.95, 'EUR', 'symbol', '1.2-2', 'es-ES')).toContain('€');
    expect(currencyPipe.transform(49.95, 'EUR', 'symbol', '1.2-2', 'en-GB')).toContain('€');
  });
});
