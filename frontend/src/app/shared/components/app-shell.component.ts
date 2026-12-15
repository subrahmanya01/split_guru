import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { GlobalSearchResult } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { MoneyPipe } from '../pipes/money.pipe';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FormsModule, MoneyPipe],
  template: `
    <div class="min-h-screen flex flex-col md:flex-row bg-slate-50">
      <!-- Mobile header -->
      <header class="md:hidden bg-white border-b border-slate-200 px-4 py-3 flex items-center justify-between sticky top-0 z-30">
        <a routerLink="/dashboard" class="flex items-center gap-2 font-bold text-lg text-emerald-700">
          <span class="w-8 h-8 rounded-lg bg-emerald-600 text-white flex items-center justify-center text-sm font-extrabold">SG</span>
          SplitGuru
        </a>
        <div class="flex items-center gap-2">
          <a routerLink="/expenses/new" class="px-3 py-1.5 rounded-lg bg-emerald-600 text-white text-xs font-semibold hover:bg-emerald-700">
            + Expense
          </a>
          <button
            type="button"
            (click)="mobileNavOpen.set(!mobileNavOpen())"
            class="p-2 rounded-lg border border-slate-200 text-slate-700"
            aria-label="Toggle navigation"
          >
            ☰
          </button>
        </div>
      </header>

      <!-- Sidebar -->
      <aside
        [class.hidden]="!mobileNavOpen()"
        class="md:flex md:w-64 md:flex-col md:fixed md:inset-y-0 bg-white border-r border-slate-200 z-20"
      >
        <div class="hidden md:flex items-center gap-2.5 px-6 py-5 border-b border-slate-100">
          <span class="w-9 h-9 rounded-xl bg-emerald-600 text-white flex items-center justify-center font-extrabold shadow-sm">SG</span>
          <div>
            <div class="font-bold text-slate-900 leading-tight">SplitGuru</div>
            <div class="text-xs text-slate-500">Shared Expense Ledger</div>
          </div>
        </div>

        <div class="p-4">
          <a
            routerLink="/expenses/new"
            (click)="mobileNavOpen.set(false)"
            class="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white font-semibold text-sm shadow-sm transition"
          >
            <span>+ Add Expense</span>
          </a>
        </div>

        <nav class="flex-1 px-3 space-y-1 overflow-y-auto">
          @for (item of navItems; track item.path) {
            <a
              [routerLink]="item.path"
              routerLinkActive="bg-emerald-50 text-emerald-700 font-semibold"
              (click)="mobileNavOpen.set(false)"
              class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-100 transition"
            >
              <span class="text-base">{{ item.icon }}</span>
              <span>{{ item.label }}</span>
            </a>
          }

          @if (auth.isAdmin()) {
            <a
              routerLink="/admin"
              routerLinkActive="bg-emerald-50 text-emerald-700 font-semibold"
              (click)="mobileNavOpen.set(false)"
              class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-100 transition"
            >
              <span class="text-base">🛡️</span>
              <span>Administration</span>
            </a>
          }
        </nav>

        <div class="p-4 border-t border-slate-100 space-y-2">
          <a
            routerLink="/profile"
            (click)="mobileNavOpen.set(false)"
            class="flex items-center gap-3 p-2 rounded-lg hover:bg-slate-50 transition"
          >
            <div class="w-9 h-9 rounded-full bg-emerald-100 text-emerald-700 font-bold flex items-center justify-center text-sm shrink-0">
              {{ (auth.currentUser()?.displayName || 'U').slice(0, 2).toUpperCase() }}
            </div>
            <div class="min-w-0">
              <div class="text-sm font-semibold text-slate-900 truncate">{{ auth.currentUser()?.displayName }}</div>
              <div class="text-xs text-slate-500 truncate">{{ auth.currentUser()?.preferredCurrency }} · Profile</div>
            </div>
          </a>
          <button
            type="button"
            (click)="auth.logout()"
            class="w-full text-left px-3 py-1.5 text-xs font-medium text-rose-600 hover:bg-rose-50 rounded-lg transition"
          >
            Sign out
          </button>
        </div>
      </aside>

      <!-- Main content -->
      <div class="flex-1 md:pl-64 flex flex-col min-w-0">
        <!-- Top search bar -->
        <div class="bg-white border-b border-slate-200 px-4 sm:px-8 py-3 sticky top-0 z-10 hidden md:flex items-center justify-between gap-4">
          <div class="relative flex-1 max-w-md">
            <input
              type="search"
              [(ngModel)]="searchTerm"
              (ngModelChange)="onSearchInput($event)"
              placeholder="Search expenses, groups, or friends..."
              class="w-full pl-9 pr-4 py-2 text-sm bg-slate-100 border border-transparent focus:border-emerald-500 focus:bg-white rounded-xl outline-none transition"
            />
            <span class="absolute left-3 top-2.5 text-slate-400 text-sm">🔍</span>

            @if (searchResults() && searchTerm.trim().length > 0) {
              <div class="absolute left-0 right-0 mt-2 bg-white border border-slate-200 rounded-xl shadow-lg p-3 z-40 max-h-96 overflow-y-auto space-y-3">
                <div class="flex items-center justify-between text-xs text-slate-500">
                  <span>Search results for "{{ searchTerm }}"</span>
                  <button type="button" (click)="clearSearch()" class="text-emerald-600 hover:underline">Close</button>
                </div>

                @if (searchResults()!.groups.length > 0) {
                  <div>
                    <div class="text-xs font-semibold uppercase text-slate-400 mb-1">Groups</div>
                    @for (g of searchResults()!.groups; track g.id) {
                      <button type="button" (click)="goTo('/groups/' + g.id)" class="w-full text-left px-2 py-1.5 rounded hover:bg-slate-50 text-sm flex justify-between">
                        <span>{{ g.name }}</span>
                        <span class="text-xs text-slate-400">{{ g.category }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.friends.length > 0) {
                  <div>
                    <div class="text-xs font-semibold uppercase text-slate-400 mb-1">Friends</div>
                    @for (f of searchResults()!.friends; track f.userId) {
                      <button type="button" (click)="goTo('/friends/' + f.userId)" class="w-full text-left px-2 py-1.5 rounded hover:bg-slate-50 text-sm flex justify-between">
                        <span>{{ f.displayName }}</span>
                        <span class="text-xs text-slate-400">{{ f.email }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.expenses.length > 0) {
                  <div>
                    <div class="text-xs font-semibold uppercase text-slate-400 mb-1">Expenses</div>
                    @for (e of searchResults()!.expenses; track e.id) {
                      <button type="button" (click)="goTo('/expenses/' + e.id)" class="w-full text-left px-2 py-1.5 rounded hover:bg-slate-50 text-sm flex justify-between">
                        <span>{{ e.description }}</span>
                        <span class="font-medium">{{ e.totalAmountMinor | money: e.currency }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.groups.length === 0 && searchResults()!.friends.length === 0 && searchResults()!.expenses.length === 0) {
                  <div class="text-sm text-slate-500 py-2 text-center">No matching items found.</div>
                }
              </div>
            }
          </div>

          <div class="flex items-center gap-3 text-sm">
            <a routerLink="/settlements" class="px-3 py-1.5 rounded-lg border border-slate-200 text-slate-700 hover:bg-slate-50 font-medium">
              Settle Up
            </a>
          </div>
        </div>

        <main class="flex-1 p-4 sm:p-6 lg:p-8 max-w-6xl w-full mx-auto">
          <router-outlet />
        </main>
      </div>
    </div>
  `,
})
export class AppShellComponent {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  protected readonly mobileNavOpen = signal(false);
  protected readonly searchResults = signal<GlobalSearchResult | null>(null);
  protected searchTerm = '';
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly navItems = [
    { path: '/dashboard', label: 'Dashboard', icon: '📊' },
    { path: '/balances', label: 'Balances', icon: '⚖️' },
    { path: '/friends', label: 'Friends', icon: '👥' },
    { path: '/groups', label: 'Groups', icon: '🏕️' },
    { path: '/expenses', label: 'Expenses', icon: '🧾' },
    { path: '/settlements', label: 'Settlements', icon: '🤝' },
    { path: '/reports', label: 'Reports', icon: '📈' },
  ];

  onSearchInput(term: string): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
    if (!term.trim()) {
      this.searchResults.set(null);
      return;
    }
    this.searchTimer = setTimeout(() => {
      this.api.searchAll(term.trim()).subscribe({
        next: (res) => this.searchResults.set(res),
        error: () => this.searchResults.set(null),
      });
    }, 250);
  }

  clearSearch(): void {
    this.searchTerm = '';
    this.searchResults.set(null);
  }

  goTo(path: string): void {
    this.clearSearch();
    void this.router.navigateByUrl(path);
  }
}
