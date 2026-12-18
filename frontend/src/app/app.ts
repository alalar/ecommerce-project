import { afterNextRender, Component, inject, signal } from '@angular/core';
import {
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
  NavigationCancel,
  NavigationEnd,
  NavigationError,
  NavigationStart,
  NavigationSkipped,
} from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { LocaleService, StoreLocale } from './core/locale.service';
import { CartService } from './cart/cart.service';
import { AuthApiService } from './core/auth-api.service';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, TranslocoPipe],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  private readonly router = inject(Router);
  readonly cart = inject(CartService);
  readonly authApi = inject(AuthApiService);
  readonly locale = inject(LocaleService);
  readonly mobileMenuOpen = signal(false);
  readonly navigationInProgress = signal(false);
  readonly isAdminRoute = signal(this.isAdminUrl(this.router.url));

  constructor() {
    afterNextRender(() => this.cart.initialize());
    this.router.events.pipe(takeUntilDestroyed()).subscribe((event) => {
      if (event instanceof NavigationStart) {
        this.navigationInProgress.set(true);
        this.isAdminRoute.set(this.isAdminUrl(event.url));
      } else if (
        event instanceof NavigationEnd ||
        event instanceof NavigationCancel ||
        event instanceof NavigationError ||
        event instanceof NavigationSkipped
      ) {
        this.navigationInProgress.set(false);
        this.isAdminRoute.set(this.isAdminUrl(event.url));
      }
    });
  }

  async changeLanguage(locale: StoreLocale): Promise<void> {
    await this.locale.setLocale(locale);
    if (this.router.url.startsWith('/catalogo')) {
      await this.router.navigateByUrl(this.router.url);
    }
  }

  closeMobileMenu(): void {
    this.mobileMenuOpen.set(false);
  }

  private isAdminUrl(url: string): boolean {
    const path = url.split(/[?#]/, 1)[0];
    return path === '/admin' || path.startsWith('/admin/');
  }
}
