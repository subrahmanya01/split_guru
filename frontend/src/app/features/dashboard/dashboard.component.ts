import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Dashboard, Group } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <!-- Header & Filters -->
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Dashboard</h1>
          <p class="text-sm text-slate-500">Your balances, recent activity, and active groups.</p>
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <input type="date" [(ngModel)]="fromDate" (change)="load()" class="px-3 py-1.5 text-sm bg-white border border-slate-200 rounded-lg" aria-label="From date" />
          <input type="date" [(ngModel)]="toDate" (change)="load()" class="px-3 py-1.5 text-sm bg-white border border-slate-200 rounded-lg" aria-label="To date" />
          <select [(ngModel)]="groupId" (change)="load()" class="px-3 py-1.5 text-sm bg-white border border-slate-200 rounded-lg" aria-label="Filter by group">
            <option value="">All groups</option>
            @for (g of groups(); track g.id) {
              <option [value]="g.id">{{ g.name }}</option>
            }
          </select>
          @if (fromDate || toDate || groupId) {
            <button type="button" (click)="clearFilters()" class="text-xs text-emerald-600 hover:underline px-2">Reset</button>
          }
        </div>
      </div>

      @if (error()) {
        <div class="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
          @for (i of [1,2,3]; track i) {
            <div class="h-28 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
          }
        </div>
      } @else if (data()) {
        <!-- Currency Totals Cards -->
        @if (data()!.totalsByCurrency.length === 0) {
          <div class="bg-white rounded-2xl border border-slate-200 p-8 text-center space-y-3">
            <div class="text-3xl">✨</div>
            <h2 class="text-lg font-semibold text-slate-900">You are all settled up!</h2>
            <p class="text-sm text-slate-500">Add a friend or create a group to start splitting expenses.</p>
            <div class="flex justify-center gap-3 pt-2">
              <a routerLink="/expenses/new" class="px-4 py-2 rounded-xl bg-emerald-600 text-white text-sm font-semibold hover:bg-emerald-700">+ Add Expense</a>
              <a routerLink="/groups" class="px-4 py-2 rounded-xl border border-slate-200 text-slate-700 text-sm font-medium hover:bg-slate-50">Manage Groups</a>
            </div>
          </div>
        } @else {
          @for (t of data()!.totalsByCurrency; track t.currency) {
            <div class="space-y-2">
              <div class="text-xs font-semibold uppercase tracking-wider text-slate-400">{{ t.currency }} Summary</div>
              <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <div class="bg-white rounded-2xl border border-slate-200 p-5">
                  <div class="text-xs font-medium text-slate-500">You are owed</div>
                  <div class="text-2xl font-bold text-emerald-600 mt-1">{{ t.totalOwedToUserMinor | money: t.currency }}</div>
                </div>
                <div class="bg-white rounded-2xl border border-slate-200 p-5">
                  <div class="text-xs font-medium text-slate-500">You owe</div>
                  <div class="text-2xl font-bold text-rose-600 mt-1">{{ t.totalUserOwesMinor | money: t.currency }}</div>
                </div>
                <div class="bg-white rounded-2xl border border-slate-200 p-5">
                  <div class="text-xs font-medium text-slate-500">Net balance</div>
                  <div
                    class="text-2xl font-bold mt-1"
                    [class.text-emerald-600]="t.netBalanceMinor > 0"
                    [class.text-rose-600]="t.netBalanceMinor < 0"
                    [class.text-slate-700]="t.netBalanceMinor === 0"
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
          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-semibold text-slate-900">Balances by Friend</h2>
              <a routerLink="/friends" class="text-xs font-semibold text-emerald-600 hover:underline">View all</a>
            </div>
            @if (data()!.friendBalances.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No outstanding friend balances.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (fb of data()!.friendBalances; track fb.userId + fb.currency) {
                  <a [routerLink]="['/friends', fb.userId]" class="py-3 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-lg transition">
                    <div>
                      <div class="text-sm font-medium text-slate-900">{{ fb.displayName }}</div>
                      <div class="text-xs text-slate-500">{{ fb.email }}</div>
                    </div>
                    <div class="text-sm font-semibold" [class.text-emerald-600]="fb.netBalanceMinor > 0" [class.text-rose-600]="fb.netBalanceMinor < 0">
                      {{ fb.netBalanceMinor > 0 ? 'owes you ' : 'you owe ' }}
                      {{ (fb.netBalanceMinor < 0 ? -fb.netBalanceMinor : fb.netBalanceMinor) | money: fb.currency }}
                    </div>
                  </a>
                }
              </div>
            }
          </div>

          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-semibold text-slate-900">Balances by Group</h2>
              <a routerLink="/groups" class="text-xs font-semibold text-emerald-600 hover:underline">All groups</a>
            </div>
            @if (data()!.groupBalances.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">All group balances are settled.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (gb of data()!.groupBalances; track gb.groupId + gb.currency) {
                  <a [routerLink]="['/groups', gb.groupId]" class="py-3 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-lg transition">
                    <div class="text-sm font-medium text-slate-900">{{ gb.groupName }}</div>
                    <div class="text-sm font-semibold" [class.text-emerald-600]="gb.netBalanceMinor > 0" [class.text-rose-600]="gb.netBalanceMinor < 0">
                      {{ gb.netBalanceMinor | money: gb.currency: true }}
                    </div>
                  </a>
                }
              </div>
            }
          </div>
        </div>

        <!-- Recent Expenses & Settlements -->
        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-semibold text-slate-900">Recent Expenses</h2>
              <a routerLink="/expenses" class="text-xs font-semibold text-emerald-600 hover:underline">See history</a>
            </div>
            @if (data()!.recentExpenses.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No expenses match this filter.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (exp of data()!.recentExpenses; track exp.id) {
                  <a [routerLink]="['/expenses', exp.id]" class="py-3 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-lg transition">
                    <div class="min-w-0">
                      <div class="text-sm font-medium text-slate-900 truncate">{{ exp.description }}</div>
                      <div class="text-xs text-slate-500">{{ exp.expenseDate }} · {{ exp.groupName || 'Direct' }} · {{ exp.category }}</div>
                    </div>
                    <div class="text-right shrink-0 pl-3">
                      <div class="text-sm font-semibold text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
                      <div class="text-xs" [class.text-emerald-600]="exp.currentUserNetImpactMinor > 0" [class.text-rose-600]="exp.currentUserNetImpactMinor < 0" [class.text-slate-400]="exp.currentUserNetImpactMinor === 0">
                        {{ exp.currentUserNetImpactMinor | money: exp.currency: true }}
                      </div>
                    </div>
                  </a>
                }
              </div>
            }
          </div>

          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="font-semibold text-slate-900">Recent Settlements</h2>
              <a routerLink="/settlements" class="text-xs font-semibold text-emerald-600 hover:underline">All settlements</a>
            </div>
            @if (data()!.recentSettlements.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No recent settlements recorded.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (s of data()!.recentSettlements; track s.id) {
                  <div class="py-3 flex items-center justify-between">
                    <div class="min-w-0">
                      <div class="text-sm font-medium text-slate-900 truncate">{{ s.payerName }} → {{ s.recipientName }}</div>
                      <div class="text-xs text-slate-500">{{ s.settlementDate }} · {{ s.paymentMethod }} · {{ s.status }}</div>
                    </div>
                    <div class="text-sm font-semibold text-slate-800 shrink-0 pl-3">{{ s.amountMinor | money: s.currency }}</div>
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

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly groups = signal<Group[]>([]);

  protected fromDate = '';
  protected toDate = '';
  protected groupId = '';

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

  clearFilters(): void {
    this.fromDate = '';
    this.toDate = '';
    this.groupId = '';
    this.load();
  }
}
