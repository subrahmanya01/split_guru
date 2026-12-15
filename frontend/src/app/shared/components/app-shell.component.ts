import { Component, ElementRef, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { GlobalSearchResult } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { ToastService } from '../../core/services/toast.service';
import { avatarColorClass, getInitials } from '../../core/utils/formatters';
import { MoneyPipe } from '../pipes/money.pipe';
import { BrandLogoComponent } from './brand-logo.component';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, FormsModule, MoneyPipe, BrandLogoComponent],
  template: `
    <div class="min-h-screen flex flex-col md:flex-row bg-[#F6F8FA] dark:bg-[#070D0C]">
      <!-- Mobile top bar -->
      <header class="md:hidden bg-[#0B1614] text-white border-b border-white/10 px-4 py-2.5 flex items-center justify-between sticky top-0 z-30">
        <a routerLink="/dashboard" class="py-0.5">
          <app-brand-logo [size]="32" theme="dark" />
        </a>
        <div class="flex items-center gap-2">
          <button
            type="button"
            (click)="theme.toggle()"
            class="p-2 rounded-xl border border-white/15 text-slate-200 hover:bg-white/10"
            [attr.aria-label]="theme.theme() === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'"
          >
            @if (theme.theme() === 'dark') {
              <svg class="w-4 h-4 text-amber-300" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M12 3v2.25m6.364.386l-1.591 1.591M21 12h-2.25m-.386 6.364l-1.591-1.591M12 18.75V21m-4.773-4.227l-1.591 1.591M5.25 12H3m4.227-4.773L5.636 5.636M15.75 12a3.75 3.75 0 11-7.5 0 3.75 3.75 0 017.5 0z" />
              </svg>
            } @else {
              <svg class="w-4 h-4 text-slate-200" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M21.752 15.002A9.718 9.718 0 0118 15.75c-5.385 0-9.75-4.365-9.75-9.75 0-1.33.266-2.597.748-3.752A9.753 9.753 0 003 11.25C3 16.635 7.365 21 12.75 21a9.753 9.753 0 009.002-5.998z" />
              </svg>
            }
          </button>
          <a routerLink="/expenses/new" class="px-3 py-2 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-slate-950 text-xs font-bold shadow-sm">
            + Expense
          </a>
          <button
            type="button"
            (click)="mobileNavOpen.set(!mobileNavOpen())"
            class="p-2 rounded-xl border border-white/15 text-slate-200 hover:bg-white/10"
            aria-label="Toggle navigation"
          >
            <svg class="w-5 h-5" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
              @if (mobileNavOpen()) {
                <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12" />
              } @else {
                <path stroke-linecap="round" stroke-linejoin="round" d="M4 6h16M4 12h16M4 18h16" />
              }
            </svg>
          </button>
        </div>
      </header>

      <!-- Mobile backdrop -->
      @if (mobileNavOpen()) {
        <div (click)="mobileNavOpen.set(false)" class="md:hidden fixed inset-0 bg-slate-950/60 backdrop-blur-xs z-20"></div>
      }

      <!-- Executive Dark Sidebar (also Mobile Slide-over Drawer) -->
      <aside
        [class.hidden]="!mobileNavOpen()"
        class="fixed inset-y-0 left-0 w-72 md:w-64 md:flex flex-col bg-[#0B1614] text-slate-300 border-r border-white/10 z-30 shadow-2xl md:shadow-none"
      >
        <div class="flex items-center justify-between px-5 py-5 border-b border-white/10">
          <a routerLink="/dashboard" (click)="mobileNavOpen.set(false)">
            <app-brand-logo [size]="38" theme="dark" subtitle="Shared Ledger" />
          </a>
          <button type="button" (click)="mobileNavOpen.set(false)" class="md:hidden p-1.5 rounded-lg text-slate-400 hover:text-white">
            ✕
          </button>
        </div>

        <div class="p-4 space-y-3">
          <a
            routerLink="/expenses/new"
            (click)="mobileNavOpen.set(false)"
            class="w-full inline-flex items-center justify-center gap-2 min-h-[44px] py-2.5 px-4 rounded-xl bg-emerald-500 hover:bg-emerald-400 active:bg-emerald-600 text-slate-950 font-bold text-sm shadow-lg shadow-emerald-950/40 transition"
          >
            <svg class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2.6">
              <path stroke-linecap="round" stroke-linejoin="round" d="M12 4.5v15m7.5-7.5h-15" />
            </svg>
            <span>Add Expense</span>
          </a>

          <!-- Mobile Drawer Search -->
          <div class="md:hidden relative">
            <input
              type="search"
              [(ngModel)]="searchTerm"
              (ngModelChange)="onSearchInput($event)"
              placeholder="Quick search..."
              class="w-full pl-9 pr-3 py-2 text-sm bg-white/10 border border-white/10 text-white placeholder:text-slate-400 rounded-xl outline-none focus:border-emerald-400"
            />
            <svg class="w-4 h-4 text-slate-400 absolute left-3 top-2.5 pointer-events-none" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
              <path stroke-linecap="round" stroke-linejoin="round" d="M21 21l-5.197-5.197m0 0A7.5 7.5 0 105.196 5.196a7.5 7.5 0 0010.607 10.607z" />
            </svg>
          </div>
        </div>

        <nav class="flex-1 px-3 space-y-1 overflow-y-auto">
          <div class="px-3 pb-1.5 text-[10px] font-bold uppercase tracking-widest text-slate-500">Navigation</div>
          @for (item of navItems; track item.path) {
            <a
              [routerLink]="item.path"
              #rla="routerLinkActive"
              routerLinkActive="bg-emerald-500/15 text-emerald-300 font-semibold shadow-[inset_2px_0_0_#10B981]"
              (click)="mobileNavOpen.set(false)"
              class="flex items-center gap-3 min-h-[42px] px-3 py-2 rounded-xl text-sm transition"
              [class.text-slate-300]="!rla.isActive"
              [class.hover:text-white]="!rla.isActive"
              [class.hover:bg-white/[0.06]]="!rla.isActive"
            >
              <svg class="w-[18px] h-[18px] shrink-0" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.iconPath" />
              </svg>
              <span>{{ item.label }}</span>
            </a>
          }

          @if (auth.isAdmin()) {
            <div class="px-3 pt-4 pb-1.5 text-[10px] font-bold uppercase tracking-widest text-slate-500">System</div>
            <a
              routerLink="/admin"
              routerLinkActive="bg-emerald-500/15 text-emerald-300 font-semibold shadow-[inset_2px_0_0_#10B981]"
              (click)="mobileNavOpen.set(false)"
              class="flex items-center gap-3 min-h-[42px] px-3 py-2 rounded-xl text-sm text-slate-300 hover:text-white hover:bg-white/[0.06] transition"
            >
              <svg class="w-[18px] h-[18px] shrink-0" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8">
                <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75L11.25 15 15 9.75m-3-7.036A11.959 11.959 0 013.598 6 11.99 11.99 0 003 9.749c0 5.592 3.824 10.29 9 11.623 5.176-1.332 9-6.03 9-11.622 0-1.31-.21-2.571-.598-3.751h-.152c-3.196 0-6.1-1.248-8.25-3.285z" />
              </svg>
              <span>Administration</span>
            </a>
          }
        </nav>

        <div class="p-3 m-3 rounded-2xl bg-white/[0.04] border border-white/10 space-y-2">
          <a
            routerLink="/profile"
            (click)="mobileNavOpen.set(false)"
            class="flex items-center gap-3 p-1.5 rounded-xl hover:bg-white/[0.06] transition"
          >
            <div [class]="'w-9 h-9 rounded-full font-bold flex items-center justify-center text-xs ring-1 shrink-0 ' + avatarColor(auth.currentUser()?.displayName || 'U')">
              {{ initials(auth.currentUser()?.displayName || 'U') }}
            </div>
            <div class="min-w-0 flex-1">
              <div class="text-sm font-semibold text-white truncate">{{ auth.currentUser()?.displayName }}</div>
              <div class="text-[11px] text-slate-400 truncate">{{ auth.currentUser()?.preferredCurrency }} · Settings</div>
            </div>
          </a>
          <div class="grid grid-cols-2 gap-1.5">
            <button
              type="button"
              (click)="theme.toggle()"
              class="flex items-center justify-center gap-1.5 px-2.5 py-2 text-xs font-semibold text-slate-300 hover:text-white hover:bg-white/10 rounded-lg transition"
            >
              <span>{{ theme.theme() === 'dark' ? '☀️ Light' : '🌙 Dark' }}</span>
            </button>
            <button
              type="button"
              (click)="auth.logout()"
              class="flex items-center justify-center gap-1 px-2.5 py-2 text-xs font-semibold text-rose-300 hover:text-rose-200 hover:bg-rose-500/15 rounded-lg transition"
            >
              <span>Sign out</span>
            </button>
          </div>
        </div>
      </aside>

      <!-- Main content -->
      <div class="flex-1 md:pl-64 flex flex-col min-w-0 pb-24 md:pb-0">
        <!-- Desktop top utility bar -->
        <div class="bg-white/90 dark:bg-[#0B1614]/90 backdrop-blur border-b border-slate-200/80 dark:border-white/10 px-4 sm:px-8 py-3 sticky top-0 z-10 hidden md:flex items-center justify-between gap-4">
          <div class="relative flex-1 max-w-lg">
            <svg class="w-4 h-4 text-slate-400 absolute left-3.5 top-3 pointer-events-none" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
              <path stroke-linecap="round" stroke-linejoin="round" d="M21 21l-5.197-5.197m0 0A7.5 7.5 0 105.196 5.196a7.5 7.5 0 0010.607 10.607z" />
            </svg>
            <input
              type="search"
              [(ngModel)]="searchTerm"
              (ngModelChange)="onSearchInput($event)"
              placeholder="Search expenses, groups, or friends..."
              class="w-full pl-10 pr-4 py-2 text-sm bg-slate-100/90 dark:bg-white/5 border border-transparent focus:border-emerald-600 focus:bg-white dark:focus:bg-[#0F1C19] focus:ring-4 focus:ring-emerald-600/10 rounded-xl outline-none transition"
            />

            @if (searchResults() && searchTerm.trim().length > 0) {
              <div class="absolute left-0 right-0 mt-2 bg-white dark:bg-[#0F1C19] border border-slate-200 dark:border-white/10 rounded-2xl shadow-xl p-3 z-40 max-h-96 overflow-y-auto space-y-3">
                <div class="flex items-center justify-between text-xs text-slate-500 px-1">
                  <span>Results for "{{ searchTerm }}"</span>
                  <button type="button" (click)="clearSearch()" class="text-emerald-600 dark:text-emerald-400 font-semibold hover:underline">Close</button>
                </div>

                @if (searchResults()!.groups.length > 0) {
                  <div>
                    <div class="text-[10px] font-bold uppercase tracking-wider text-slate-400 px-2 mb-1">Groups</div>
                    @for (g of searchResults()!.groups; track g.id) {
                      <button type="button" (click)="goTo('/groups/' + g.id)" class="w-full text-left px-2.5 py-2 rounded-xl hover:bg-slate-50 text-sm flex items-center justify-between">
                        <span class="font-medium text-slate-900">{{ g.name }}</span>
                        <span class="text-xs px-2 py-0.5 rounded-full bg-slate-100 text-slate-600">{{ g.category }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.friends.length > 0) {
                  <div>
                    <div class="text-[10px] font-bold uppercase tracking-wider text-slate-400 px-2 mb-1">Friends</div>
                    @for (f of searchResults()!.friends; track f.userId) {
                      <button type="button" (click)="goTo('/friends/' + f.userId)" class="w-full text-left px-2.5 py-2 rounded-xl hover:bg-slate-50 text-sm flex items-center justify-between">
                        <span class="font-medium text-slate-900">{{ f.displayName }}</span>
                        <span class="text-xs text-slate-400">{{ f.email }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.expenses.length > 0) {
                  <div>
                    <div class="text-[10px] font-bold uppercase tracking-wider text-slate-400 px-2 mb-1">Expenses</div>
                    @for (e of searchResults()!.expenses; track e.id) {
                      <button type="button" (click)="goTo('/expenses/' + e.id)" class="w-full text-left px-2.5 py-2 rounded-xl hover:bg-slate-50 text-sm flex items-center justify-between">
                        <span class="font-medium text-slate-900 truncate">{{ e.description }}</span>
                        <span class="font-semibold tabular-nums text-slate-700">{{ e.totalAmountMinor | money: e.currency }}</span>
                      </button>
                    }
                  </div>
                }

                @if (searchResults()!.groups.length === 0 && searchResults()!.friends.length === 0 && searchResults()!.expenses.length === 0) {
                  <div class="text-sm text-slate-500 py-4 text-center">No matching items found.</div>
                }
              </div>
            }
          </div>

          <div class="flex items-center gap-2">
            <button
              type="button"
              (click)="theme.toggle()"
              class="sg-btn-secondary min-h-[38px] py-1.5 px-3 text-xs"
              [attr.aria-label]="theme.theme() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
            >
              @if (theme.theme() === 'dark') {
                <svg class="w-4 h-4 text-amber-400" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                  <path stroke-linecap="round" stroke-linejoin="round" d="M12 3v2.25m6.364.386l-1.591 1.591M21 12h-2.25m-.386 6.364l-1.591-1.591M12 18.75V21m-4.773-4.227l-1.591 1.591M5.25 12H3m4.227-4.773L5.636 5.636M15.75 12a3.75 3.75 0 11-7.5 0 3.75 3.75 0 017.5 0z" />
                </svg>
                <span>Light</span>
              } @else {
                <svg class="w-4 h-4 text-slate-600" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                  <path stroke-linecap="round" stroke-linejoin="round" d="M21.752 15.002A9.718 9.718 0 0118 15.75c-5.385 0-9.75-4.365-9.75-9.75 0-1.33.266-2.597.748-3.752A9.753 9.753 0 003 11.25C3 16.635 7.365 21 12.75 21a9.753 9.753 0 009.002-5.998z" />
                </svg>
                <span>Dark</span>
              }
            </button>
            <a routerLink="/settlements" class="sg-btn-secondary min-h-[38px] py-1.5 px-3.5 text-xs">
              Settle Up
            </a>
            <a routerLink="/reports" class="sg-btn-secondary min-h-[38px] py-1.5 px-3.5 text-xs">
              Reports
            </a>
          </div>
        </div>

        <main class="flex-1 p-4 sm:p-6 lg:p-8 max-w-6xl w-full mx-auto">
          <router-outlet />
        </main>
      </div>

      <!-- Mobile bottom navigation with clear active state -->
      <nav class="md:hidden fixed bottom-0 inset-x-0 bg-white/95 dark:bg-[#0B1614]/95 backdrop-blur border-t border-slate-200 dark:border-white/10 flex justify-around px-1 pt-1 pb-[max(0.45rem,env(safe-area-inset-bottom))] z-20">
        @for (item of mobileBottomItems; track item.path) {
          <a
            [routerLink]="item.path"
            #mRla="routerLinkActive"
            routerLinkActive="is-active"
            class="relative flex flex-col items-center justify-center gap-0.5 flex-1 py-1.5 px-1 rounded-xl text-[11px] transition"
            [class.text-emerald-600]="mRla.isActive"
            [class.dark:text-emerald-400]="mRla.isActive"
            [class.font-bold]="mRla.isActive"
            [class.text-slate-500]="!mRla.isActive"
            [class.dark:text-slate-400]="!mRla.isActive"
            [class.font-medium]="!mRla.isActive"
          >
            @if (mRla.isActive) {
              <span class="absolute top-0 w-7 h-0.5 rounded-full bg-emerald-500"></span>
            }
            <span
              class="px-3 py-1 rounded-full transition"
              [class.bg-emerald-500/15]="mRla.isActive"
            >
              <svg class="w-5 h-5" fill="none" viewBox="0 0 24 24" stroke="currentColor" [attr.stroke-width]="mRla.isActive ? 2.2 : 1.8">
                <path stroke-linecap="round" stroke-linejoin="round" [attr.d]="item.iconPath" />
              </svg>
            </span>
            <span>{{ item.label }}</span>
          </a>
        }
      </nav>

      <!-- Global Toast Notifications -->
      @if (toast.toasts().length > 0) {
        <div class="fixed bottom-24 md:bottom-6 right-4 sm:right-6 z-50 space-y-2 max-w-sm w-[calc(100%-2rem)] sm:w-full pointer-events-none">
          @for (t of toast.toasts(); track t.id) {
            <div
              class="pointer-events-auto flex items-center justify-between gap-3 px-4 py-3 rounded-xl shadow-lg border text-sm font-medium backdrop-blur"
              [class.bg-emerald-600]="t.type === 'success'" [class.border-emerald-500]="t.type === 'success'" [class.text-white]="t.type === 'success'"
              [class.bg-rose-600]="t.type === 'error'" [class.border-rose-500]="t.type === 'error'" [class.text-white]="t.type === 'error'"
              [class.bg-slate-900]="t.type === 'info'" [class.border-slate-800]="t.type === 'info'" [class.text-white]="t.type === 'info'"
            >
              <span>{{ t.text }}</span>
              <button type="button" (click)="toast.dismiss(t.id)" class="opacity-80 hover:opacity-100 text-xs">✕</button>
            </div>
          }
        </div>
      }
    </div>
  `,
})
export class AppShellComponent {
  protected readonly auth = inject(AuthService);
  protected readonly toast = inject(ToastService);
  protected readonly theme = inject(ThemeService);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly el = inject(ElementRef);

  protected readonly mobileNavOpen = signal(false);
  protected readonly searchResults = signal<GlobalSearchResult | null>(null);
  protected searchTerm = '';
  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly navItems = [
    {
      path: '/dashboard',
      label: 'Dashboard',
      iconPath: 'M3.75 6A2.25 2.25 0 016 3.75h2.25A2.25 2.25 0 0110.5 6v2.25a2.25 2.25 0 01-2.25 2.25H6a2.25 2.25 0 01-2.25-2.25V6zM3.75 15.75A2.25 2.25 0 016 13.5h2.25a2.25 2.25 0 012.25 2.25V18a2.25 2.25 0 01-2.25 2.25H6A2.25 2.25 0 013.75 18v-2.25zM13.5 6a2.25 2.25 0 012.25-2.25H18A2.25 2.25 0 0120.25 6v2.25A2.25 2.25 0 0118 10.5h-2.25a2.25 2.25 0 01-2.25-2.25V6zM13.5 15.75a2.25 2.25 0 012.25-2.25H18a2.25 2.25 0 012.25 2.25V18A2.25 2.25 0 0118 20.25h-2.25A2.25 2.25 0 0113.5 18v-2.25z',
    },
    {
      path: '/balances',
      label: 'Balances',
      iconPath: 'M12 3v17.25m0 0c-1.472 0-2.882.265-4.185.75M12 20.25c1.472 0 2.882.265 4.185.75M18.75 4.97A48.416 48.416 0 0012 4.5c-2.291 0-4.545.16-6.75.47m13.5 0c1.01.143 2.01.317 3 .52m-3-.52l2.62 10.726c.122.499-.106 1.028-.589 1.202a5.988 5.988 0 01-2.031.352 5.988 5.988 0 01-2.031-.352c-.483-.174-.711-.703-.59-1.202L18.75 4.971zm-16.5.52c.99-.203 1.99-.377 3-.52m0 0l2.62 10.726c.122.499-.106 1.028-.589 1.202a5.989 5.989 0 01-2.031.352 5.989 5.989 0 01-2.031-.352c-.483-.174-.711-.703-.59-1.202L5.25 4.971z',
    },
    {
      path: '/friends',
      label: 'Friends',
      iconPath: 'M15 19.128a9.38 9.38 0 002.625.372 9.337 9.337 0 004.121-.952 4.125 4.125 0 00-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 018.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0111.964-3.07M12 6.375a3.375 3.375 0 11-6.75 0 3.375 3.375 0 016.75 0zm8.25 2.25a2.625 2.625 0 11-5.25 0 2.625 2.625 0 015.25 0z',
    },
    {
      path: '/groups',
      label: 'Groups',
      iconPath: 'M18 18.72a9.094 9.094 0 003.741-.479 3 3 0 00-4.682-2.72m.94 3.198l.001.031c0 .225-.012.447-.037.666A11.944 11.944 0 0112 21c-2.17 0-4.207-.576-5.963-1.584A6.062 6.062 0 016 18.719m12 0a5.971 5.971 0 00-.941-3.197m0 0A5.995 5.995 0 0012 12.75a5.995 5.995 0 00-5.058 2.772m0 0a3 3 0 00-4.681 2.72 8.986 8.986 0 003.74.477m.94-3.197a5.971 5.971 0 00-.94 3.197M15 6.75a3 3 0 11-6 0 3 3 0 016 0zm6 3a2.25 2.25 0 11-4.5 0 2.25 2.25 0 014.5 0zm-13.5 0a2.25 2.25 0 11-4.5 0 2.25 2.25 0 014.5 0z',
    },
    {
      path: '/expenses',
      label: 'Expenses',
      iconPath: 'M9 14.25l6-6m4.5-3.493V21.75l-3.75-1.5-3.75 1.5-3.75-1.5-3.75 1.5V4.757c0-1.108.806-2.057 1.907-2.185a48.507 48.507 0 0111.186 0c1.1.128 1.907 1.077 1.907 2.185zM9.75 9h.008v.008H9.75V9zm.375 0a.375.375 0 11-.75 0 .375.375 0 01.75 0zm4.125 4.5h.008v.008h-.008V13.5zm.375 0a.375.375 0 11-.75 0 .375.375 0 01.75 0z',
    },
    {
      path: '/settlements',
      label: 'Settlements',
      iconPath: 'M7.5 21L3 16.5m0 0L7.5 12M3 16.5h13.5m0-13.5L21 7.5m0 0L16.5 12M21 7.5H7.5',
    },
    {
      path: '/reports',
      label: 'Reports',
      iconPath: 'M3 13.125C3 12.504 3.504 12 4.125 12h2.25c.621 0 1.125.504 1.125 1.125v6.75C7.5 20.496 6.996 21 6.375 21h-2.25A1.125 1.125 0 013 19.875v-6.75zM9.75 8.625c0-.621.504-1.125 1.125-1.125h2.25c.621 0 1.125.504 1.125 1.125v11.25c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 01-1.125-1.125V8.625zM16.5 4.125c0-.621.504-1.125 1.125-1.125h2.25C20.496 3 21 3.504 21 4.125v15.75c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 01-1.125-1.125V4.125z',
    },
  ];

  protected readonly mobileBottomItems = [
    this.navItems[0],
    this.navItems[2],
    this.navItems[3],
    this.navItems[4],
    this.navItems[5],
  ];

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.searchResults.set(null);
    this.mobileNavOpen.set(false);
  }

  @HostListener('document:click', ['$event'])
  onDocClick(ev: MouseEvent): void {
    if (!this.el.nativeElement.contains(ev.target)) {
      this.searchResults.set(null);
    }
  }

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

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
    this.mobileNavOpen.set(false);
    void this.router.navigateByUrl(path);
  }
}
