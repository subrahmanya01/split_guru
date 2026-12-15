import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ExpenseDetail } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { ToastService } from '../../core/services/toast.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-expense-detail',
  standalone: true,
  imports: [RouterLink, FormsModule, MoneyPipe],
  template: `
    <div class="max-w-3xl space-y-6">
      <a routerLink="/expenses" class="inline-flex items-center gap-1.5 text-sm font-semibold text-emerald-600 hover:underline">
        ← Back to Expenses
      </a>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-48 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (detail()) {
        @let exp = detail()!.expense;
        <div class="sg-card p-6 sm:p-8 space-y-6">
          <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-4 border-b border-slate-100 pb-5">
            <div>
              <div class="flex flex-wrap items-center gap-2">
                <h1 class="text-2xl font-extrabold text-slate-900">{{ exp.description }}</h1>
                @if (exp.status === 'Reversed') {
                  <span class="text-xs px-2.5 py-0.5 rounded-full bg-rose-100 text-rose-700 font-semibold">Reversed</span>
                }
              </div>
              <p class="text-sm text-slate-500 mt-1">
                {{ exp.expenseDate }} · {{ exp.groupName || 'Direct Expense' }} · {{ exp.category }} · {{ exp.splitMethod }} split
              </p>
              <p class="text-xs text-slate-400 mt-0.5">Added by {{ exp.createdByName }}</p>
              @if (exp.notes) {
                <p class="text-sm text-slate-600 mt-3 bg-slate-50 border border-slate-100 p-3 rounded-xl">{{ exp.notes }}</p>
              }
            </div>

            <div class="text-left sm:text-right shrink-0">
              <div class="text-2xl sm:text-3xl font-extrabold tabular-nums text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
              <div class="text-sm font-bold tabular-nums mt-0.5" [class.text-emerald-600]="exp.currentUserNetImpactMinor > 0" [class.text-rose-600]="exp.currentUserNetImpactMinor < 0">
                Your impact: {{ exp.currentUserNetImpactMinor | money: exp.currency: true }}
              </div>
            </div>
          </div>

          <div class="grid grid-cols-1 sm:grid-cols-2 gap-6">
            <div>
              <h2 class="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-2.5">Paid by</h2>
              <div class="space-y-2">
                @for (p of exp.payers; track p.userId) {
                  <div class="flex justify-between text-sm py-2 px-3.5 rounded-xl bg-slate-50 border border-slate-100">
                    <span class="font-semibold text-slate-800">{{ p.displayName }}</span>
                    <span class="font-bold tabular-nums text-slate-900">{{ p.amountMinor | money: exp.currency }}</span>
                  </div>
                }
              </div>
            </div>

            <div>
              <h2 class="text-[11px] font-bold uppercase tracking-wider text-slate-400 mb-2.5">Participant Shares</h2>
              <div class="space-y-2">
                @for (s of exp.splits; track s.userId) {
                  <div class="flex justify-between text-sm py-2 px-3.5 rounded-xl bg-slate-50 border border-slate-100">
                    <span class="font-semibold text-slate-800">
                      {{ s.displayName }}
                      @if (s.percentage !== null && s.percentage !== undefined) {
                        <span class="text-xs text-slate-400">({{ s.percentage }}%)</span>
                      }
                      @if (s.ratio !== null && s.ratio !== undefined) {
                        <span class="text-xs text-slate-400">({{ s.ratio }}x)</span>
                      }
                    </span>
                    <span class="font-bold tabular-nums text-slate-900">{{ s.shareMinor | money: exp.currency }}</span>
                  </div>
                }
              </div>
            </div>
          </div>

          <!-- Actions -->
          <div class="pt-4 border-t border-slate-100 flex flex-wrap items-center gap-3">
            @if (exp.status === 'Active') {
              <a [routerLink]="['/expenses', exp.id, 'edit']" class="sg-btn-secondary py-2">
                Edit Expense
              </a>
            }
            <a [routerLink]="['/expenses/new']" [queryParams]="{ duplicate: exp.id }" class="sg-btn-secondary py-2">
              Duplicate
            </a>
            @if (exp.status === 'Active') {
              <button type="button" (click)="showReverse.set(!showReverse())"
                class="px-4 py-2 rounded-xl border border-rose-200 text-sm font-semibold text-rose-600 hover:bg-rose-50 transition">
                Reverse Expense
              </button>
            }
          </div>

          @if (showReverse() && exp.status === 'Active') {
            <div class="p-4 rounded-2xl bg-rose-50 border border-rose-200 space-y-3">
              <div class="text-sm font-bold text-rose-800">Confirm auditable expense reversal</div>
              <input type="text" [(ngModel)]="reverseReason" placeholder="Reason for reversing (e.g. duplicate entry)" class="sg-input" />
              <div class="flex gap-2">
                <button type="button" (click)="reverseExpense()" [disabled]="reversing()"
                  class="px-4 py-2 rounded-xl bg-rose-600 text-white text-xs font-semibold hover:bg-rose-700">
                  {{ reversing() ? 'Reversing...' : 'Confirm Reversal' }}
                </button>
                <button type="button" (click)="showReverse.set(false)" class="sg-btn-secondary py-2 px-3 text-xs">Cancel</button>
              </div>
            </div>
          }
        </div>

        <!-- Audit trail -->
        <div class="sg-card p-6 space-y-4">
          <h2 class="font-bold text-slate-900">Audit Trail</h2>
          <div class="space-y-3">
            @for (ev of detail()!.auditHistory; track ev.id) {
              <div class="flex gap-3 text-sm">
                <span class="w-2 h-2 rounded-full bg-emerald-500 mt-2 shrink-0"></span>
                <div>
                  <div class="font-semibold text-slate-900">{{ ev.summary }}</div>
                  <div class="text-xs text-slate-500 mt-0.5">{{ ev.action }} · by {{ ev.actorName }} · {{ ev.createdAt }}</div>
                </div>
              </div>
            }
          </div>
        </div>
      }
    </div>
  `,
})
export class ExpenseDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly loading = signal(true);
  protected readonly reversing = signal(false);
  protected readonly showReverse = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly detail = signal<ExpenseDetail | null>(null);
  protected reverseReason = '';
  private expenseId = '';

  ngOnInit(): void {
    this.expenseId = this.route.snapshot.paramMap.get('expenseId')!;
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api.getExpenseDetail(this.expenseId).subscribe({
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

  reverseExpense(): void {
    this.reversing.set(true);
    this.error.set(null);
    this.api.reverseExpense(this.expenseId, this.reverseReason || 'Reversed by user').subscribe({
      next: () => {
        this.reversing.set(false);
        this.showReverse.set(false);
        this.toast.info('Expense reversed and balances recalculated.');
        this.load();
      },
      error: (err) => {
        this.reversing.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
