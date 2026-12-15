import { Routes } from '@angular/router';
import { adminGuard, libraryGuard } from './core/guards/access.guard';
import { authGuard } from './core/guards/auth.guard';
import { guestGuard } from './core/guards/guest.guard';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./features/asset-list/asset-list').then((m) => m.AssetList),
    canActivate: [libraryGuard]
  },
  {
    path: 'lists',
    loadComponent: () => import('./features/song-lists/song-lists').then((m) => m.SongLists),
    canActivate: [libraryGuard]
  },
  {
    path: 'lists/:id',
    loadComponent: () =>
      import('./features/song-list-details/song-list-details').then((m) => m.SongListDetails),
    canActivate: [libraryGuard]
  },
  {
    path: 'admin/users',
    loadComponent: () => import('./features/admin-users/admin-users').then((m) => m.AdminUsers),
    canActivate: [authGuard, adminGuard]
  },
  {
    path: 'login',
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
    canActivate: [guestGuard]
  },
  {
    path: 'no-access',
    loadComponent: () => import('./features/no-access/no-access').then((m) => m.NoAccess),
    canActivate: [authGuard]
  },
  { path: '**', redirectTo: '' }
];
