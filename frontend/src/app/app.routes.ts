import { Routes } from '@angular/router';
import { catalogPageResolver, productPageResolver } from './catalog/catalog.resolvers';
import { adminAuthGuard, adminLoginGuard, superAdminGuard } from './admin/admin-auth.guard';

export const routes: Routes = [
  {
    path: 'admin/login',
    canActivate: [adminLoginGuard],
    loadComponent: () => import('./admin/admin-login-page').then((page) => page.AdminLoginPage),
  },
  {
    path: 'admin',
    canActivate: [adminAuthGuard],
    loadComponent: () => import('./admin/admin-shell').then((layout) => layout.AdminShell),
    children: [
      {
        path: '',
        loadComponent: () => import('./admin/admin-dashboard-page').then((page) => page.AdminDashboardPage),
      },
      {
        path: 'orders',
        loadComponent: () => import('./admin/admin-orders-page').then((page) => page.AdminOrdersPage),
      },
      {
        path: 'catalog',
        loadComponent: () => import('./admin/admin-catalog-page').then((page) => page.AdminCatalogPage),
      },
      {
        path: 'settings',
        loadComponent: () => import('./admin/admin-settings-page').then((page) => page.AdminSettingsPage),
      },
      {
        path: 'users',
        canActivate: [superAdminGuard],
        loadComponent: () => import('./admin/admin-users-page').then((page) => page.AdminUsersPage),
      },
      {
        path: 'payment-logs',
        loadComponent: () =>
          import('./admin/admin-payment-logs-page').then((page) => page.AdminPaymentLogsPage),
      },
    ],
  },
  {
    path: '',
    loadComponent: () => import('./pages/home-page').then((page) => page.HomePage),
  },
  {
    path: 'catalogo',
    loadComponent: () => import('./pages/catalog-page').then((page) => page.CatalogPage),
    resolve: { catalog: catalogPageResolver },
    runGuardsAndResolvers: 'always',
  },
  {
    path: 'catalogo/:slug',
    loadComponent: () => import('./pages/product-page').then((page) => page.ProductPage),
    resolve: { product: productPageResolver },
    runGuardsAndResolvers: 'always',
  },
  {
    path: 'login',
    loadComponent: () => import('./pages/login-page').then((page) => page.LoginPage),
  },
  {
    path: 'registro',
    loadComponent: () => import('./pages/register-page').then((page) => page.RegisterPage),
  },
  {
    path: 'carrito',
    loadComponent: () => import('./pages/cart-page').then((page) => page.CartPage),
  },
  {
    path: 'checkout/payment/paypal/return',
    loadComponent: () =>
      import('./pages/payment-result-page').then((page) => page.PaymentResultPage),
    data: { paymentResult: 'paypalReturn' },
  },
  {
    path: 'checkout/payment/paypal/cancel',
    loadComponent: () =>
      import('./pages/payment-result-page').then((page) => page.PaymentResultPage),
    data: { paymentResult: 'paypalCancel' },
  },
  {
    path: 'checkout/payment/success',
    loadComponent: () =>
      import('./pages/payment-result-page').then((page) => page.PaymentResultPage),
    data: { paymentResult: 'success' },
  },
  {
    path: 'checkout/payment/failure',
    loadComponent: () =>
      import('./pages/payment-result-page').then((page) => page.PaymentResultPage),
    data: { paymentResult: 'failure' },
  },
  {
    path: 'checkout',
    loadComponent: () => import('./pages/checkout-page').then((page) => page.CheckoutPage),
  },
  {
    path: '**',
    redirectTo: '',
  },
];
