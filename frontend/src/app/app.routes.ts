import { Routes } from '@angular/router';
import { Home } from './pages/home/home';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';

export const routes: Routes = [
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