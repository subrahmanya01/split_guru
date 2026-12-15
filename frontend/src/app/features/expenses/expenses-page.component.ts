import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Expense, ExpenseCategory, Group } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { EXPENSE_CATEGORIES, extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-expenses-page',
  standalone: true,
  imports: [RouterLink, FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Expense History</h1>
          <p class="text-sm text-slate-500 mt-0.5">Browse, filter, and inspect all accessible shared expenses.</p>
        </div>
        <a routerLink="/expenses/new" class="sg-btn-primary">
          + Add Expense
        </a>
      </div>

      <!-- Filters -->
      <div class="sg-card p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3 items-end">
        <div>
          <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">Search</label>
          <input type="text" [(ngModel)]="search" (keyup.enter)="load(true)" placeholder="Description..." class="sg-input" />
        </div>

        <div>
          <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">Group</label>
          <select [(ngModel)]="groupId" (change)="load(true)" class="sg-input">
            <option value="">All groups &amp; direct</option>
            @for (g of groups(); track g.id) {
              <option [value]="g.id">{{ g.name }}</option>
            }
          </select>
        </div>

        <div>
          <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">Category</label>
          <select [(ngModel)]="category" (change)="load(true)" class="sg-input">
            <option value="">All categories</option>
            @for (cat of categories; track cat) {
              <option [value]="cat">{{ cat }}</option>
            }
          </select>
        </div>

        <div>
          <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">From date</label>
          <input type="date" [(ngModel)]="fromDate" (change)="load(true)" class="sg-input" />
        </div>

        <div class="flex items-center justify-between gap-2 pb-1">
          <label class="inline-flex items-center gap-2 text-xs font-medium text-slate-600 cursor-pointer">
            <input type="checkbox" [(ngModel)]="includeReversed" (change)="load(true)" class="accent-emerald-600 w-4 h-4" />
            <span>Show reversed</span>
          </label>
          <button type="button" (click)="load(true)" class="px-4 py-2.5 rounded-xl bg-slate-900 hover:bg-slate-800 text-white text-xs font-semibold transition">
            Apply
          </button>
        </div>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <div class="sg-card overflow-hidden">
        @if (loading() && expenses().length === 0) {
          <div class="p-10 text-center text-sm text-slate-500">Loading expenses...</div>
        } @else if (expenses().length === 0) {
          <div class="p-12 text-center space-y-3">
            <div class="text-sm text-slate-500">No expenses match your filters.</div>
            <a routerLink="/expenses/new" class="sg-btn-primary">Add an expense</a>
          </div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (exp of expenses(); track exp.id) {
              <a [routerLink]="['/expenses', exp.id]" class="p-4 sm:px-6 flex items-center justify-between hover:bg-slate-50 transition">
                <div class="min-w-0">
                  <div class="flex flex-wrap items-center gap-2">
                    <span class="font-semibold text-slate-900 truncate">{{ exp.description }}</span>
                    <span class="text-[11px] px-2 py-0.5 rounded-full bg-slate-100 text-slate-600 font-medium">{{ exp.category }}</span>
                    @if (exp.status === 'Reversed') {
                      <span class="text-[11px] px-2 py-0.5 rounded-full bg-rose-100 text-rose-700 font-semibold">Reversed</span>
                    }
                  </div>
                  <div class="text-xs text-slate-500 mt-1">
                    {{ exp.expenseDate }} · {{ exp.groupName || 'Direct Expense' }} · {{ exp.splitMethod }} split
                  </div>
                </div>
                <div class="text-right shrink-0 pl-4">
                  <div class="text-sm font-bold tabular-nums text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
                  <div class="text-xs font-semibold tabular-nums mt-0.5"
                    [class.text-emerald-600]="exp.currentUserNetImpactMinor > 0"
                    [class.text-rose-600]="exp.currentUserNetImpactMinor < 0"
                    [class.text-slate-400]="exp.currentUserNetImpactMinor === 0">
                    {{ exp.currentUserNetImpactMinor | money: exp.currency: true }}
                  </div>
                </div>
              </a>
            }
          </div>

          @if (hasMore()) {
            <div class="p-4 border-t border-slate-100 text-center bg-slate-50/50">
              <button type="button" (click)="loadMore()" [disabled]="loading()" class="sg-btn-secondary py-2">
                {{ loading() ? 'Loading...' : 'Load more expenses' }}
              </button>
            </div>
          }
        }
      </div>
    </div>
  `,
})
export class ExpensesPageComponent implements OnInit {
  private readonly api = inject(ApiService);

  protected readonly categories = EXPENSE_CATEGORIES;
  protected readonly groups = signal<Group[]>([]);
  protected readonly expenses = signal<Expense[]>([]);
  protected readonly loading = signal(true);
  protected readonly hasMore = signal(false);
  protected readonly error = signal<string | null>(null);

  protected search = '';
  protected groupId = '';
  protected category = '';
  protected fromDate = '';
  protected includeReversed = false;
  private continuationToken: string | null = null;

  ngOnInit(): void {
    this.api.listGroups(true).subscribe({ next: (g) => this.groups.set(g) });
    this.load(true);
  }

  load(reset = true): void {
    if (reset) {
      this.continuationToken = null;
      this.expenses.set([]);
    }
    this.loading.set(true);
    this.error.set(null);

    this.api
      .listExpenses({
        search: this.search || undefined,
        groupId: this.groupId || undefined,
        category: (this.category as ExpenseCategory) || undefined,
        fromDate: this.fromDate || undefined,
        includeReversed: this.includeReversed,
        pageSize: 20,
        continuationToken: this.continuationToken || undefined,
      })
      .subscribe({
        next: (res) => {
          this.expenses.update((prev) => (reset ? res.items : [...prev, ...res.items]));
          this.continuationToken = res.continuationToken ?? null;
          this.hasMore.set(res.hasMore);
          this.loading.set(false);
        },
        error: (err) => {
          this.error.set(extractErrorMessage(err));
          this.loading.set(false);
        },
      });
  }

  loadMore(): void {
    if (this.hasMore()) {
      this.load(false);
    }
  }
}
