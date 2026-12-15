import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FriendDetailBalance } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { avatarColorClass, extractErrorMessage, getInitials } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-friend-detail',
  standalone: true,
  imports: [RouterLink, MoneyPipe],
  template: `
    <div class="space-y-6">
      <a routerLink="/friends" class="inline-flex items-center gap-1.5 text-sm font-semibold text-emerald-600 hover:underline">
        ← Back to Friends
      </a>

      @if (error()) {
        <div class="p-4 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-40 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (detail()) {
        <div class="sg-card p-6 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div class="flex items-center gap-4">
            <span [class]="'w-14 h-14 rounded-2xl text-lg font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(detail()!.friend.displayName)">
              {{ initials(detail()!.friend.displayName) }}
            </span>
            <div>
              <h1 class="text-2xl font-extrabold text-slate-900">{{ detail()!.friend.displayName }}</h1>
              <p class="text-sm text-slate-500">{{ detail()!.friend.email }}</p>
            </div>
          </div>
          <div class="flex flex-wrap gap-2.5">
            <a [routerLink]="['/expenses/new']" [queryParams]="{ friendId: detail()!.friend.id }" class="sg-btn-primary">
              + Add Direct Expense
            </a>
            <a [routerLink]="['/settlements']" [queryParams]="{ friendId: detail()!.friend.id }" class="sg-btn-secondary">
              Settle Up
            </a>
          </div>
        </div>

        @if (detail()!.balancesByCurrency.length === 0) {
          <div class="sg-card p-10 text-center text-sm text-slate-500">
            You and {{ detail()!.friend.displayName }} are completely settled up!
          </div>
        } @else {
          @for (bal of detail()!.balancesByCurrency; track bal.currency) {
            <div class="sg-card p-6 space-y-4">
              <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-2 border-b border-slate-100 pb-4">
                <div class="flex items-center gap-2">
                  <span class="text-xs font-bold uppercase px-2.5 py-0.5 rounded-full bg-slate-100 text-slate-700">{{ bal.currency }}</span>
                  <span class="text-sm font-medium text-slate-500">Net shared balance</span>
                </div>
                <div class="text-lg font-extrabold tabular-nums" [class.text-emerald-600]="bal.netBalanceMinor > 0" [class.text-rose-600]="bal.netBalanceMinor < 0" [class.text-slate-700]="bal.netBalanceMinor === 0">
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
                <div class="text-[11px] font-bold uppercase tracking-wider text-slate-400">Transaction-level Breakdown</div>
                <div class="divide-y divide-slate-100">
                  @for (ex of bal.explanations; track ex.sourceId + ex.impactMinor) {
                    <div class="py-3 flex items-center justify-between text-sm gap-3">
                      <div class="min-w-0">
                        <div class="font-semibold text-slate-900 truncate">
                          @if (ex.sourceType === 'Expense') {
                            <a [routerLink]="['/expenses', ex.sourceId]" class="hover:text-emerald-600 hover:underline">{{ ex.description }}</a>
                          } @else {
                            <span>{{ ex.description }}</span>
                          }
                        </div>
                        <div class="text-xs text-slate-500 mt-0.5">{{ ex.date }} · {{ ex.sourceType }} · {{ ex.groupName || 'Direct' }}</div>
                      </div>
                      <div class="font-bold tabular-nums shrink-0" [class.text-emerald-600]="ex.impactMinor > 0" [class.text-rose-600]="ex.impactMinor < 0">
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

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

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
