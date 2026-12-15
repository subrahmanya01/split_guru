import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Dashboard, Group } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { avatarColorClass, extractErrorMessage, getInitials, offsetIsoDate, startOfMonthIsoDate, todayIsoDate } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <!-- Top Header & Mobile-friendly Filters -->
      <div class="flex flex-col gap-4">
        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <div>
            <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">
              Welcome back, {{ firstName() }}
            </h1>
            <p class="text-sm text-slate-500 mt-0.5">Here is your live balance summary and recent activity.</p>
          </div>
          <div class="flex flex-wrap gap-1.5">
            <button type="button" (click)="applyQuickRange('all')"
              class="px-3 py-1.5 rounded-full text-xs font-semibold border transition"
              [class.bg-emerald-600]="!fromDate && !toDate" [class.text-white]="!fromDate && !toDate" [class.border-emerald-600]="!fromDate && !toDate"
              [class.border-slate-200]="fromDate || toDate" [class.text-slate-600]="fromDate || toDate">
              All time
            </button>
            <button type="button" (click)="applyQuickRange('month')"
              class="px-3 py-1.5 rounded-full text-xs font-semibold border border-slate-200 text-slate-600 hover:border-emerald-400 transition">
              This month
            </button>
            <button type="button" (click)="applyQuickRange('30d')"
              class="px-3 py-1.5 rounded-full text-xs font-semibold border border-slate-200 text-slate-600 hover:border-emerald-400 transition">
              Last 30d
            </button>
          </div>
        </div>

        <div class="sg-card p-3.5 grid grid-cols-2 sm:grid-cols-4 gap-3 items-end">
          <div>
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">From date</label>
            <input type="date" [(ngModel)]="fromDate" (change)="load()" class="sg-input py-2" aria-label="From date" />
          </div>
          <div>
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">To date</label>
            <input type="date" [(ngModel)]="toDate" (change)="load()" class="sg-input py-2" aria-label="To date" />
          </div>
          <div class="col-span-2 sm:col-span-1">
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">Group</label>
            <select [(ngModel)]="groupId" (change)="load()" class="sg-input py-2" aria-label="Filter by group">
              <option value="">All groups</option>
              @for (g of groups(); track g.id) {
                <option [value]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>
          <div class="col-span-2 sm:col-span-1 flex justify-end">
            @if (fromDate || toDate || groupId) {
              <button type="button" (click)="clearFilters()" class="sg-btn-secondary w-full sm:w-auto py-2 text-xs">
                Reset filters
              </button>
            }
          </div>
        </div>
      </div>

      @if (error()) {
        <div class="p-4 rounded-2xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
          @for (i of [1,2,3]; track i) {
            <div class="h-32 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
          }
        </div>
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="h-64 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
          <div class="h-64 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
        </div>
      } @else if (data()) {
        <!-- Currency KPIs -->
        @if (data()!.totalsByCurrency.length === 0) {
          <div class="sg-card p-8 sm:p-10 text-center space-y-4 bg-gradient-to-br from-white to-emerald-50/40">
            <div class="w-12 h-12 rounded-2xl bg-emerald-100 text-emerald-700 flex items-center justify-center mx-auto">
              <svg class="w-6 h-6" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M9 12.75L11.25 15 15 9.75M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
              </svg>
            </div>
            <div class="space-y-1">
              <h2 class="text-lg font-bold text-slate-900">All settled up!</h2>
              <p class="text-sm text-slate-500 max-w-md mx-auto">You have no outstanding balances right now. Add a shared expense or create a group to get started.</p>
            </div>
            <div class="flex flex-wrap justify-center gap-3 pt-1">
              <a routerLink="/expenses/new" class="sg-btn-primary">+ Add Expense</a>
              <a routerLink="/groups" class="sg-btn-secondary">Manage Groups</a>
              <a routerLink="/friends" class="sg-btn-secondary">Find Friends</a>
            </div>
          </div>
        } @else {
          @for (t of data()!.totalsByCurrency; track t.currency) {
            <div class="space-y-2.5">
              <div class="flex items-center gap-2">
                <span class="text-[11px] font-bold uppercase tracking-wider px-2.5 py-0.5 rounded-full bg-slate-200/70 text-slate-700">{{ t.currency }}</span>
                <span class="text-xs text-slate-400">Currency Summary</span>
              </div>
              <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <div class="sg-card p-5 relative overflow-hidden">
                  <div class="flex items-center justify-between">
                    <span class="text-xs font-semibold text-slate-500">You are owed</span>
                    <span class="w-8 h-8 rounded-xl bg-emerald-50 text-emerald-600 flex items-center justify-center">
                      <svg class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2.2">
                        <path stroke-linecap="round" stroke-linejoin="round" d="M19.5 13.5L12 21m0 0l-7.5-7.5M12 21V3" />
                      </svg>
                    </span>
                  </div>
                  <div class="text-2xl sm:text-3xl font-extrabold text-emerald-600 mt-2 tabular-nums">
                    {{ t.totalOwedToUserMinor | money: t.currency }}
                  </div>
                </div>

                <div class="sg-card p-5 relative overflow-hidden">
                  <div class="flex items-center justify-between">
                    <span class="text-xs font-semibold text-slate-500">You owe</span>
                    <span class="w-8 h-8 rounded-xl bg-rose-50 text-rose-600 flex items-center justify-center">
                      <svg class="w-4 h-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2.2">
                        <path stroke-linecap="round" stroke-linejoin="round" d="M4.5 10.5L12 3m0 0l7.5 7.5M12 3v18" />
                      </svg>
                    </span>
                  </div>
                  <div class="text-2xl sm:text-3xl font-extrabold text-rose-600 mt-2 tabular-nums">
                    {{ t.totalUserOwesMinor | money: t.currency }}
                  </div>
                </div>

                <div class="sg-card p-5 bg-[#0B1614] text-white border-[#0B1614]">
                  <div class="flex items-center justify-between">
                    <span class="text-xs font-semibold text-slate-300">Net balance</span>
                    <span class="text-[11px] font-bold px-2 py-0.5 rounded-full bg-white/10 text-slate-200">{{ t.currency }}</span>
                  </div>
                  <div
                    class="text-2xl sm:text-3xl font-extrabold mt-2 tabular-nums"
                    [class.text-emerald-400]="t.netBalanceMinor > 0"
                    [class.text-rose-400]="t.netBalanceMinor < 0"
                    [class.text-white]="t.netBalanceMinor === 0"
                  >
                    {{ t.netBalanceMinor | money: t.currency: true }}
                  </div>
                </div>
              </div>
            </div>
          }
        }

        <!-- Balances by Friend & Group -->
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="sg-card p-5 sm:p-6 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-bold text-slate-900">Balances by Friend</h2>
              <a routerLink="/friends" class="text-xs font-semibold text-emerald-600 hover:underline">Manage friends →</a>
            </div>
            @if (data()!.friendBalances.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">No outstanding friend balances.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (fb of data()!.friendBalances; track fb.userId + fb.currency) {
                  <a [routerLink]="['/friends', fb.userId]" class="py-3 flex items-center justify-between gap-3 hover:bg-slate-50 -mx-2 px-2 rounded-xl transition">
                    <div class="flex items-center gap-3 min-w-0">
                      <span [class]="'w-9 h-9 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(fb.displayName)">
                        {{ initials(fb.displayName) }}
                      </span>
                      <div class="min-w-0">
                        <div class="text-sm font-semibold text-slate-900 truncate">{{ fb.displayName }}</div>
                        <div class="text-xs text-slate-400 truncate">{{ fb.email }}</div>
                      </div>
                    </div>
                    <div class="text-right shrink-0">
                      <div class="text-xs font-medium text-slate-400">{{ fb.netBalanceMinor > 0 ? 'owes you' : 'you owe' }}</div>
                      <div class="text-sm font-bold tabular-nums" [class.text-emerald-600]="fb.netBalanceMinor > 0" [class.text-rose-600]="fb.netBalanceMinor < 0">
                        {{ (fb.netBalanceMinor < 0 ? -fb.netBalanceMinor : fb.netBalanceMinor) | money: fb.currency }}
                      </div>
                    </div>
                  </a>
                }
              </div>
            }
          </div>

          <div class="sg-card p-5 sm:p-6 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-bold text-slate-900">Balances by Group</h2>
              <a routerLink="/groups" class="text-xs font-semibold text-emerald-600 hover:underline">All groups →</a>
            </div>
            @if (data()!.groupBalances.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">All group balances are settled.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (gb of data()!.groupBalances; track gb.groupId + gb.currency) {
                  <a [routerLink]="['/groups', gb.groupId]" class="py-3 flex items-center justify-between gap-3 hover:bg-slate-50 -mx-2 px-2 rounded-xl transition">
                    <div class="flex items-center gap-3 min-w-0">
                      <span [class]="'w-9 h-9 rounded-xl text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(gb.groupName)">
                        {{ initials(gb.groupName) }}
                      </span>
                      <div class="text-sm font-semibold text-slate-900 truncate">{{ gb.groupName }}</div>
                    </div>
                    <span class="text-sm font-bold tabular-nums shrink-0" [class.text-emerald-600]="gb.netBalanceMinor > 0" [class.text-rose-600]="gb.netBalanceMinor < 0">
                      {{ gb.netBalanceMinor | money: gb.currency: true }}
                    </span>
                  </a>
                }
              </div>
            }
          </div>
        </div>

        <!-- Recent Expenses & Settlements -->
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="sg-card p-5 sm:p-6 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-bold text-slate-900">Recent Expenses</h2>
              <a routerLink="/expenses" class="text-xs font-semibold text-emerald-600 hover:underline">Full history →</a>
            </div>
            @if (data()!.recentExpenses.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">No expenses match this filter.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (exp of data()!.recentExpenses; track exp.id) {
                  <a [routerLink]="['/expenses', exp.id]" class="py-3 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-xl transition">
                    <div class="min-w-0">
                      <div class="text-sm font-semibold text-slate-900 truncate">{{ exp.description }}</div>
                      <div class="text-xs text-slate-500 mt-0.5 flex items-center gap-1.5">
                        <span>{{ exp.expenseDate }}</span>
                        <span>·</span>
                        <span>{{ exp.groupName || 'Direct' }}</span>
                        <span class="px-1.5 py-0.5 rounded bg-slate-100 text-slate-600 text-[10px] font-medium">{{ exp.category }}</span>
                      </div>
                    </div>
                    <div class="text-right shrink-0 pl-3">
                      <div class="text-sm font-bold tabular-nums text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
                      <div class="text-xs font-semibold tabular-nums" [class.text-emerald-600]="exp.currentUserNetImpactMinor > 0" [class.text-rose-600]="exp.currentUserNetImpactMinor < 0" [class.text-slate-400]="exp.currentUserNetImpactMinor === 0">
                        {{ exp.currentUserNetImpactMinor | money: exp.currency: true }}
                      </div>
                    </div>
                  </a>
                }
              </div>
            }
          </div>

          <div class="sg-card p-5 sm:p-6 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-bold text-slate-900">Recent Settlements</h2>
              <a routerLink="/settlements" class="text-xs font-semibold text-emerald-600 hover:underline">All settlements →</a>
            </div>
            @if (data()!.recentSettlements.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">No recent settlements recorded.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (s of data()!.recentSettlements; track s.id) {
                  <div class="py-3 flex items-center justify-between gap-3">
                    <div class="min-w-0">
                      <div class="text-sm font-semibold text-slate-900 truncate">{{ s.payerName }} → {{ s.recipientName }}</div>
                      <div class="text-xs text-slate-500 mt-0.5">{{ s.settlementDate }} · {{ s.paymentMethod }} · {{ s.status }}</div>
                    </div>
                    <div class="text-sm font-bold tabular-nums text-slate-800 shrink-0">{{ s.amountMinor | money: s.currency }}</div>
                  </div>
                }
              </div>
            }
          </div>
        </div>
      }
    </div>
  `,
})
export class DashboardComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly groups = signal<Group[]>([]);

  protected fromDate = '';
  protected toDate = '';
  protected groupId = '';

  firstName(): string {
    const full = this.auth.currentUser()?.displayName || 'there';
    return full.split(/\s+/)[0];
  }

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

  ngOnInit(): void {
    this.api.listGroups(false).subscribe({ next: (g) => this.groups.set(g) });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api
      .getDashboard({
        fromDate: this.fromDate || undefined,
        toDate: this.toDate || undefined,
        groupId: this.groupId || undefined,
      })
      .subscribe({
        next: (res) => {
          this.data.set(res);
          this.loading.set(false);
        },
        error: (err) => {
          this.error.set(extractErrorMessage(err));
          this.loading.set(false);
        },
      });
  }

  applyQuickRange(range: 'all' | 'month' | '30d'): void {
    if (range === 'all') {
      this.fromDate = '';
      this.toDate = '';
    } else if (range === 'month') {
      this.fromDate = startOfMonthIsoDate();
      this.toDate = todayIsoDate();
    } else {
      this.fromDate = offsetIsoDate(-30);
      this.toDate = todayIsoDate();
    }
    this.load();
  }

  clearFilters(): void {
    this.fromDate = '';
    this.toDate = '';
    this.groupId = '';
    this.load();
  }
}
