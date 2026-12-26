import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'claims' },
  {
    path: 'claims',
    title: 'Queue · Claims Assist',
    loadComponent: () => import('./features/claims/claim-list/claim-list').then((m) => m.ClaimList),
  },
  {
    path: 'claims/new',
    title: 'New claim · Claims Assist',
    loadComponent: () => import('./features/claims/claim-new/claim-new').then((m) => m.ClaimNew),
  },
  {
    path: 'claims/:id',
    title: 'Claim · Claims Assist',
    loadComponent: () => import('./features/claims/claim-detail/claim-detail').then((m) => m.ClaimDetailPage),
  },
  { path: '**', redirectTo: 'claims' },
];
