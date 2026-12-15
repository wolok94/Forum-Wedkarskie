import { Moderator } from './pages/moderator/moderator';
import { moderatorGuard } from './core/moderator.guard';
import { Routes } from '@angular/router';
import { Home } from './pages/home/home';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';

export const routes: Routes = [
  {
    path: 'moderator',
    component: Moderator,
    canActivate: [moderatorGuard],
    title: 'Panel moderatora'
  },
  {
    path: '',
    component: Home,
    title: 'Forum wędkarskie'
  },
  {
    path: 'login',
    component: Login,
    title: 'Logowanie'
  },
  {
    path: 'register',
    component: Register,
    title: 'Rejestracja'
  }
];