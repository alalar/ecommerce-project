import { HttpInterceptorFn } from '@angular/common/http';
import { inject, PLATFORM_ID, REQUEST } from '@angular/core';
import { isPlatformServer } from '@angular/common';
import { LocaleService } from './locale.service';

export const apiContextInterceptor: HttpInterceptorFn = (request, next) => {
  const platformId = inject(PLATFORM_ID);
  const apiPath = new URL(request.url, 'http://localhost').pathname;
  if (!apiPath.startsWith('/api/')) {
    return next(request);
  }

  const locale = inject(LocaleService);
  let headers = request.headers.set('Accept-Language', locale.formatLocale());

  if (isPlatformServer(platformId)) {
    const incomingRequest = inject(REQUEST, { optional: true });
    const cookie = incomingRequest?.headers.get('cookie');
    if (cookie) {
      headers = headers.set('Cookie', cookie);
    }
  }

  return next(request.clone({ headers }));
};
