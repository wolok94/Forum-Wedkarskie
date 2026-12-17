import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore } from './auth.store';

export const moderatorGuard: CanActivateFn = () => {
  return inject(AuthStore).isModerator() ? true : inject(Router).parseUrl('/');
};
