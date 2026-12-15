import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/guards/auth.guard';
import { AppShellComponent } from './shared/components/app-shell.component';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register.component').then((m) => m.RegisterComponent),
  },
  {
    path: 'forgot-password',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/forgot-password.component').then((m) => m.ForgotPasswordComponent),
  },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      {
        path: 'dashboard',
        loadComponent: () => import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'balances',
        loadComponent: () => import('./features/balances/balances-page.component').then((m) => m.BalancesPageComponent),
      },
      {
        path: 'friends',
        loadComponent: () => import('./features/friends/friends-page.component').then((m) => m.FriendsPageComponent),
      },
      {
        path: 'friends/:userId',
        loadComponent: () => import('./features/friends/friend-detail.component').then((m) => m.FriendDetailComponent),
      },
      {
        path: 'groups',
        loadComponent: () => import('./features/groups/groups-page.component').then((m) => m.GroupsPageComponent),
      },
      {
        path: 'groups/:groupId',
        loadComponent: () => import('./features/groups/group-detail.component').then((m) => m.GroupDetailComponent),
      },
      {
        path: 'expenses',
        loadComponent: () => import('./features/expenses/expenses-page.component').then((m) => m.ExpensesPageComponent),
      },
      {
        path: 'expenses/new',
        loadComponent: () => import('./features/expenses/expense-form.component').then((m) => m.ExpenseFormComponent),
      },
      {
        path: 'expenses/:expenseId',
        loadComponent: () => import('./features/expenses/expense-detail.component').then((m) => m.ExpenseDetailComponent),
      },
      {
        path: 'expenses/:expenseId/edit',
        loadComponent: () => import('./features/expenses/expense-form.component').then((m) => m.ExpenseFormComponent),
      },
      {
        path: 'settlements',
        loadComponent: () => import('./features/settlements/settlements-page.component').then((m) => m.SettlementsPageComponent),
      },
      {
        path: 'reports',
        loadComponent: () => import('./features/reports/reports-page.component').then((m) => m.ReportsPageComponent),
      },
      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile-page.component').then((m) => m.ProfilePageComponent),
      },
      {
        path: 'admin',
        canActivate: [adminGuard],
        loadComponent: () => import('./features/admin/admin-page.component').then((m) => m.AdminPageComponent),
      },
    ],
  },
  { path: '**', redirectTo: 'dashboard' },
];
