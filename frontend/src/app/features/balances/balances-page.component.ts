import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UserBalancesOverview } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-balances-page',
  standalone: true,
  imports: [RouterLink, MoneyPipe],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Balance Overview</h1>
          <p class="text-sm text-slate-500">Per-currency net positions across all friends and groups.</p>
        </div>
        <button
          type="button"
          (click)="reconcile()"
          [disabled]="reconciling()"
          class="px-4 py-2 rounded-xl border border-slate-200 bg-white hover:bg-slate-50 text-sm font-medium text-slate-700"
        >
          {{ reconciling() ? 'Reconciling...' : 'Reconcile Projections' }}
        </button>
      </div>

      @if (notice()) {
        <div class="p-3 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{{ notice() }}</div>
      }
      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-40 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (overview()) {
        <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
          @for (c of overview()!.totalsByCurrency; track c.currency) {
            <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-2">
              <div class="flex items-center justify-between">
                <span class="text-xs font-bold uppercase px-2 py-0.5 rounded bg-slate-100 text-slate-700">{{ c.currency }}</span>
                <span class="text-xs text-slate-400">Net position</span>
              </div>
              <div
                class="text-2xl font-bold"
                [class.text-emerald-600]="c.netBalanceMinor > 0"
                [class.text-rose-600]="c.netBalanceMinor < 0"
                [class.text-slate-700]="c.netBalanceMinor === 0"
              >
                {{ c.netBalanceMinor | money: c.currency: true }}
              </div>
              <div class="text-xs text-slate-500 flex justify-between pt-1 border-t border-slate-100">
                <span>Owed: {{ c.totalOwedToUserMinor | money: c.currency }}</span>
                <span>Owe: {{ c.totalUserOwesMinor | money: c.currency }}</span>
              </div>
            </div>
          }
        </div>

        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <h2 class="font-semibold text-slate-900">Friend Balances</h2>
            @if (overview()!.friendBalances.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No outstanding friend balances.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (fb of overview()!.friendBalances; track fb.userId + fb.currency) {
                  <div class="py-3 flex items-center justify-between gap-3">
                    <div>
                      <a [routerLink]="['/friends', fb.userId]" class="text-sm font-semibold text-slate-900 hover:text-emerald-600">
                        {{ fb.displayName }}
                      </a>
                      <div class="text-xs text-slate-500">{{ fb.email }}</div>
                    </div>
                    <div class="flex items-center gap-3">
                      <span class="text-sm font-bold" [class.text-emerald-600]="fb.netBalanceMinor > 0" [class.text-rose-600]="fb.netBalanceMinor < 0">
                        {{ fb.netBalanceMinor | money: fb.currency: true }}
                      </span>
                      <a
                        [routerLink]="['/settlements']"
                        [queryParams]="{ friendId: fb.userId, currency: fb.currency }"
                        class="px-2.5 py-1 rounded-lg text-xs font-medium border border-slate-200 hover:bg-slate-50"
                      >
                        Settle
                      </a>
                    </div>
                  </div>
                }
              </div>
            }
          </div>

          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <h2 class="font-semibold text-slate-900">Group Balances</h2>
            @if (overview()!.groupBalances.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No outstanding group balances.</p>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (gb of overview()!.groupBalances; track gb.groupId + gb.currency) {
                  <a [routerLink]="['/groups', gb.groupId]" class="py-3 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-lg">
                    <span class="text-sm font-semibold text-slate-900">{{ gb.groupName }}</span>
                    <span class="text-sm font-bold" [class.text-emerald-600]="gb.netBalanceMinor > 0" [class.text-rose-600]="gb.netBalanceMinor < 0">
                      {{ gb.netBalanceMinor | money: gb.currency: true }}
                    </span>
                  </a>
                }
              </div>
            }
          </div>
        </div>
      }
    </div>
  `,
})
export class BalancesPageComponent implements OnInit {
  private readonly api = inject(ApiService);

  protected readonly loading = signal(true);
  protected readonly reconciling = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly overview = signal<UserBalancesOverview | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api.getMyBalances().subscribe({
      next: (res) => {
        this.overview.set(res);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });
  }

  reconcile(): void {
    this.reconciling.set(true);
    this.notice.set(null);
    this.api.reconcileMyBalances().subscribe({
      next: () => {
        this.reconciling.set(false);
        this.notice.set('Balance projections reconciled against authoritative transactions.');
        this.load();
      },
      error: (err) => {
        this.reconciling.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
