import { Routes } from '@angular/router';

import { Home } from './pages/home/home';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';

import { Moderator } from './pages/moderator/moderator';
import { moderatorGuard } from './core/moderator.guard';

import { PostDetails } from './pages/post-details/post-details';
import { CreatePost } from './pages/create-post/create-post';

import { Profile } from './pages/profile/profile';
import { Reports } from './pages/reports/reports';

// NOWA PODSTRONA REGULAMINU
import { Regulamin } from './pages/regulamin/regulamin';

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
  },

  {
    path: 'moderator',
    component: Moderator,
    canActivate: [moderatorGuard],
    title: 'Panel moderatora'
  },

  {
    path: 'post/create',
    component: CreatePost,
    title: 'Nowy temat'
  },

  {
    path: 'post/:id',
    component: PostDetails,
    title: 'Szczegóły posta'
  },

  {
    path: 'profile',
    component: Profile,
    title: 'Mój profil'
  },

  {
    path: 'reports',
    component: Reports,
    canActivate: [moderatorGuard],
    title: 'Zgłoszenia'
  },

  // NOWA TRASA
  {
    path: 'regulamin',
    component: Regulamin,
    title: 'Regulamin forum'
  }

];