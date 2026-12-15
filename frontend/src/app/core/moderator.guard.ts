import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

export const moderatorGuard: CanActivateFn = () => {
  const role = localStorage.getItem('role');
  return role === 'moderator' || role === 'admin' ? true : inject(Router).parseUrl('/');
};
