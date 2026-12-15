import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FriendDetailBalance } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-friend-detail',
  standalone: true,
  imports: [RouterLink, MoneyPipe],
  template: `
    <div class="space-y-6">
      <a routerLink="/friends" class="text-sm text-emerald-600 hover:underline">← Back to Friends</a>

      @if (error()) {
        <div class="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-40 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (detail()) {
        <div class="bg-white rounded-2xl border border-slate-200 p-6 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div>
            <h1 class="text-2xl font-bold text-slate-900">{{ detail()!.friend.displayName }}</h1>
            <p class="text-sm text-slate-500">{{ detail()!.friend.email }}</p>
          </div>
          <div class="flex flex-wrap gap-2">
            <a [routerLink]="['/expenses/new']" [queryParams]="{ friendId: detail()!.friend.id }"
              class="px-4 py-2 rounded-xl bg-emerald-600 text-white text-sm font-semibold hover:bg-emerald-700">
              + Add Direct Expense
            </a>
            <a [routerLink]="['/settlements']" [queryParams]="{ friendId: detail()!.friend.id }"
              class="px-4 py-2 rounded-xl border border-slate-200 text-slate-700 text-sm font-semibold hover:bg-slate-50">
              Settle Up
            </a>
          </div>
        </div>

        @if (detail()!.balancesByCurrency.length === 0) {
          <div class="bg-white rounded-2xl border border-slate-200 p-8 text-center text-sm text-slate-500">
            You and {{ detail()!.friend.displayName }} are completely settled up!
          </div>
        } @else {
          @for (bal of detail()!.balancesByCurrency; track bal.currency) {
            <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
              <div class="flex items-center justify-between border-b border-slate-100 pb-3">
                <div>
                  <span class="text-xs font-bold uppercase px-2 py-0.5 rounded bg-slate-100 text-slate-700">{{ bal.currency }}</span>
                  <span class="ml-2 text-sm text-slate-600">Net shared balance</span>
                </div>
                <div class="text-lg font-bold" [class.text-emerald-600]="bal.netBalanceMinor > 0" [class.text-rose-600]="bal.netBalanceMinor < 0" [class.text-slate-700]="bal.netBalanceMinor === 0">
                  @if (bal.netBalanceMinor > 0) {
                    {{ detail()!.friend.displayName }} owes you {{ bal.netBalanceMinor | money: bal.currency }}
                  } @else if (bal.netBalanceMinor < 0) {
                    You owe {{ detail()!.friend.displayName }} {{ (-bal.netBalanceMinor) | money: bal.currency }}
                  } @else {
                    Settled
                  }
                </div>
              </div>

              <div class="space-y-2">
                <div class="text-xs font-semibold uppercase tracking-wider text-slate-400">Transaction-level Breakdown</div>
                <div class="divide-y divide-slate-100">
                  @for (ex of bal.explanations; track ex.sourceId + ex.impactMinor) {
                    <div class="py-2.5 flex items-center justify-between text-sm">
                      <div>
                        <div class="font-medium text-slate-900">
                          @if (ex.sourceType === 'Expense') {
                            <a [routerLink]="['/expenses', ex.sourceId]" class="hover:text-emerald-600 hover:underline">{{ ex.description }}</a>
                          } @else {
                            <span>{{ ex.description }}</span>
                          }
                        </div>
                        <div class="text-xs text-slate-500">{{ ex.date }} · {{ ex.sourceType }} · {{ ex.groupName || 'Direct' }}</div>
                      </div>
                      <div class="font-semibold" [class.text-emerald-600]="ex.impactMinor > 0" [class.text-rose-600]="ex.impactMinor < 0">
                        {{ ex.impactMinor | money: ex.currency: true }}
                      </div>
                    </div>
                  }
                </div>
              </div>
            </div>
          }
        }
      }
    </div>
  `,
})
export class FriendDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ApiService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly detail = signal<FriendDetailBalance | null>(null);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('userId')!;
    this.api.getFriendBalance(id).subscribe({
      next: (res) => {
        this.detail.set(res);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });
  }
}
