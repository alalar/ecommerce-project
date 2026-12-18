import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminAuthService } from './admin-auth.service';

export const adminAuthGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AdminAuthService);
  const router = inject(Router);

  try {
    return await auth.restoreSession()
      ? true
      : router.createUrlTree(['/admin/login'], {
          queryParams: { returnUrl: state.url },
        });
  } catch {
    return router.createUrlTree(['/admin/login'], {
      queryParams: { returnUrl: state.url, sessionCheckFailed: 'true' },
    });
  }
};

export const adminLoginGuard: CanActivateFn = (route) => {
  const auth = inject(AdminAuthService);
  const router = inject(Router);
  return auth.currentAdmin() && !route.queryParamMap.has('sessionCheckFailed')
    ? router.createUrlTree(['/admin'])
    : true;
};

export const superAdminGuard: CanActivateFn = () => {
  const auth = inject(AdminAuthService);
  const router = inject(Router);
  return auth.currentAdmin()?.role === 'SuperAdmin'
    ? true
    : router.createUrlTree(['/admin']);
};
