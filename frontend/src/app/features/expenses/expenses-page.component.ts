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
          <h1 class="text-2xl font-bold text-slate-900">Expense History</h1>
          <p class="text-sm text-slate-500">Browse, filter, and inspect all accessible shared expenses.</p>
        </div>
        <a routerLink="/expenses/new" class="px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold shadow-sm text-center">
          + Add Expense
        </a>
      </div>

      <!-- Filters -->
      <div class="bg-white rounded-2xl border border-slate-200 p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
        <input type="text" [(ngModel)]="search" (keyup.enter)="load(true)" placeholder="Search description..."
          class="px-3 py-2 rounded-xl border border-slate-200 text-sm" />

        <select [(ngModel)]="groupId" (change)="load(true)" class="px-3 py-2 rounded-xl border border-slate-200 bg-white text-sm">
          <option value="">All groups & direct</option>
          @for (g of groups(); track g.id) {
            <option [value]="g.id">{{ g.name }}</option>
          }
        </select>

        <select [(ngModel)]="category" (change)="load(true)" class="px-3 py-2 rounded-xl border border-slate-200 bg-white text-sm">
          <option value="">All categories</option>
          @for (cat of categories; track cat) {
            <option [value]="cat">{{ cat }}</option>
          }
        </select>

        <input type="date" [(ngModel)]="fromDate" (change)="load(true)" class="px-3 py-2 rounded-xl border border-slate-200 text-sm" />

        <div class="flex items-center justify-between gap-2">
          <label class="inline-flex items-center gap-2 text-xs text-slate-600 cursor-pointer">
            <input type="checkbox" [(ngModel)]="includeReversed" (change)="load(true)" />
            <span>Show reversed</span>
          </label>
          <button type="button" (click)="load(true)" class="px-3 py-2 rounded-xl bg-slate-900 text-white text-xs font-semibold">Apply</button>
        </div>
      </div>

      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      <div class="bg-white rounded-2xl border border-slate-200 overflow-hidden">
        @if (loading() && expenses().length === 0) {
          <div class="p-8 text-center text-sm text-slate-500">Loading expenses...</div>
        } @else if (expenses().length === 0) {
          <div class="p-10 text-center space-y-2">
            <div class="text-sm text-slate-500">No expenses match your filters.</div>
            <a routerLink="/expenses/new" class="inline-block text-sm font-semibold text-emerald-600 hover:underline">Add an expense</a>
          </div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (exp of expenses(); track exp.id) {
              <a [routerLink]="['/expenses', exp.id]" class="p-4 flex items-center justify-between hover:bg-slate-50 transition">
                <div class="min-w-0">
                  <div class="flex items-center gap-2">
                    <span class="font-semibold text-slate-900 truncate">{{ exp.description }}</span>
                    @if (exp.status === 'Reversed') {
                      <span class="text-xs px-2 py-0.5 rounded bg-rose-100 text-rose-700 font-medium">Reversed</span>
                    }
                  </div>
                  <div class="text-xs text-slate-500 mt-0.5">
                    {{ exp.expenseDate }} · {{ exp.groupName || 'Direct Expense' }} · {{ exp.category }} · {{ exp.splitMethod }}
                  </div>
                </div>
                <div class="text-right shrink-0 pl-4">
                  <div class="text-sm font-bold text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
                  <div class="text-xs font-medium"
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
            <div class="p-4 border-t border-slate-100 text-center">
              <button type="button" (click)="loadMore()" [disabled]="loading()"
                class="px-4 py-2 rounded-xl border border-slate-200 text-sm font-medium text-slate-700 hover:bg-slate-50">
                {{ loading() ? 'Loading...' : 'Load more' }}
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
