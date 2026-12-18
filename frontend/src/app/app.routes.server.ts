import { RenderMode, ServerRoute } from '@angular/ssr';

export const serverRoutes: ServerRoute[] = [
  {
    path: '',
    renderMode: RenderMode.Server,
  },
  {
    path: 'catalogo',
    renderMode: RenderMode.Server,
  },
  {
    path: 'catalogo/:slug',
    renderMode: RenderMode.Server,
  },
  {
    path: 'login',
    renderMode: RenderMode.Client,
  },
  {
    path: 'registro',
    renderMode: RenderMode.Client,
  },
  {
    path: 'carrito',
    renderMode: RenderMode.Client,
  },
  {
    path: 'checkout/payment/paypal/return',
    renderMode: RenderMode.Client,
  },
  {
    path: 'checkout/payment/paypal/cancel',
    renderMode: RenderMode.Client,
  },
  {
    path: 'checkout/payment/success',
    renderMode: RenderMode.Client,
  },
  {
    path: 'checkout/payment/failure',
    renderMode: RenderMode.Client,
  },
  {
    path: 'checkout',
    renderMode: RenderMode.Client,
  },
  {
    path: 'admin/login',
    renderMode: RenderMode.Client,
  },
  {
    path: 'admin',
    renderMode: RenderMode.Client,
  },
  {
    path: 'admin/**',
    renderMode: RenderMode.Client,
  },
  {
    path: '**',
    renderMode: RenderMode.Server,
  },
];
