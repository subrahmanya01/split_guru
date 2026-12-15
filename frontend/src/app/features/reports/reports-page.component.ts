import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Group, ReportSummary } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-reports-page',
  standalone: true,
  imports: [FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Reports & Exports</h1>
          <p class="text-sm text-slate-500">Monthly summaries, category breakdown, group spending, and CSV export.</p>
        </div>
        <div class="flex gap-2">
          <button type="button" (click)="exportCsv()"
            class="px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold shadow-sm">
            Export CSV
          </button>
          <button type="button" (click)="printReport()"
            class="px-4 py-2 rounded-xl border border-slate-200 bg-white hover:bg-slate-50 text-slate-700 text-sm font-semibold">
            Print / PDF
          </button>
        </div>
      </div>

      <!-- Filters -->
      <div class="bg-white rounded-2xl border border-slate-200 p-4 flex flex-wrap items-center gap-3">
        <input type="date" [(ngModel)]="fromDate" (change)="load()" class="px-3 py-2 rounded-xl border border-slate-200 text-sm" />
        <input type="date" [(ngModel)]="toDate" (change)="load()" class="px-3 py-2 rounded-xl border border-slate-200 text-sm" />
        <select [(ngModel)]="groupId" (change)="load()" class="px-3 py-2 rounded-xl border border-slate-200 bg-white text-sm">
          <option value="">All groups</option>
          @for (g of groups(); track g.id) {
            <option [value]="g.id">{{ g.name }}</option>
          }
        </select>
      </div>

      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-44 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (report()) {
        <!-- Paid by me vs My Share -->
        <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
          @for (p of report()!.paidByMeTotals; track p.currency) {
            <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-1">
              <div class="text-xs font-bold text-slate-400">{{ p.currency }} Paid vs Share</div>
              <div class="text-lg font-bold text-slate-900">Paid: {{ p.totalOwedToUserMinor | money: p.currency }}</div>
              <div class="text-sm text-slate-600">Your share: {{ p.totalUserOwesMinor | money: p.currency }}</div>
            </div>
          }
        </div>

        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <!-- Monthly summary -->
          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <h2 class="font-semibold text-slate-900">Monthly Summary</h2>
            @if (report()!.monthly.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No data for this period.</p>
            } @else {
              <div class="overflow-x-auto">
                <table class="w-full text-sm">
                  <thead>
                    <tr class="text-left text-xs text-slate-400 border-b border-slate-100">
                      <th class="py-2">Month</th>
                      <th class="py-2">Count</th>
                      <th class="py-2 text-right">Your Share</th>
                      <th class="py-2 text-right">You Paid</th>
                    </tr>
                  </thead>
                  <tbody class="divide-y divide-slate-100">
                    @for (m of report()!.monthly; track m.month + m.currency) {
                      <tr>
                        <td class="py-2.5 font-medium">{{ m.month }} ({{ m.currency }})</td>
                        <td class="py-2.5 text-slate-500">{{ m.expenseCount }}</td>
                        <td class="py-2.5 text-right font-semibold">{{ m.userShareMinor | money: m.currency }}</td>
                        <td class="py-2.5 text-right text-emerald-700">{{ m.userPaidMinor | money: m.currency }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </div>

          <!-- Category breakdown -->
          <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <h2 class="font-semibold text-slate-900">Category Breakdown</h2>
            @if (report()!.categories.length === 0) {
              <p class="text-sm text-slate-500 py-4 text-center">No category data.</p>
            } @else {
              <div class="space-y-3">
                @for (c of report()!.categories; track c.category + c.currency) {
                  <div>
                    <div class="flex justify-between text-sm mb-1">
                      <span class="font-medium text-slate-800">{{ c.category }} ({{ c.expenseCount }})</span>
                      <span class="font-semibold text-slate-900">{{ c.userShareMinor | money: c.currency }}</span>
                    </div>
                    <div class="h-2 rounded-full bg-slate-100 overflow-hidden">
                      <div class="h-full bg-emerald-500 rounded-full" [style.width.%]="categoryPercent(c.userShareMinor)"></div>
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        </div>

        <!-- Group spending -->
        <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
          <h2 class="font-semibold text-slate-900">Group-wise Spending</h2>
          @if (report()!.groups.length === 0) {
            <p class="text-sm text-slate-500 py-4 text-center">No group expenses in this period.</p>
          } @else {
            <div class="divide-y divide-slate-100">
              @for (g of report()!.groups; track g.groupId + g.currency) {
                <div class="py-2.5 flex items-center justify-between text-sm">
                  <div>
                    <span class="font-semibold text-slate-900">{{ g.groupName }}</span>
                    <span class="text-xs text-slate-500 ml-2">{{ g.expenseCount }} expenses</span>
                  </div>
                  <div class="text-right">
                    <div class="font-bold text-slate-900">Total: {{ g.totalSpentMinor | money: g.currency }}</div>
                    <div class="text-xs text-slate-500">Your share: {{ g.userShareMinor | money: g.currency }}</div>
                  </div>
                </div>
              }
            </div>
          }
        </div>
      }
    </div>
  `,
})
export class ReportsPageComponent implements OnInit {
  private readonly api = inject(ApiService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly groups = signal<Group[]>([]);
  protected readonly report = signal<ReportSummary | null>(null);

  protected fromDate = '';
  protected toDate = '';
  protected groupId = '';

  ngOnInit(): void {
    this.api.listGroups(true).subscribe({ next: (g) => this.groups.set(g) });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api
      .getReportSummary({
        fromDate: this.fromDate || undefined,
        toDate: this.toDate || undefined,
        groupId: this.groupId || undefined,
      })
      .subscribe({
        next: (res) => {
          this.report.set(res);
          this.loading.set(false);
        },
        error: (err) => {
          this.error.set(extractErrorMessage(err));
          this.loading.set(false);
        },
      });
  }

  categoryPercent(share: number): number {
    const max = Math.max(1, ...(this.report()?.categories.map((c) => c.userShareMinor) ?? [1]));
    return Math.round((share / max) * 100);
  }

  exportCsv(): void {
    this.api
      .exportExpensesCsv({
        fromDate: this.fromDate || undefined,
        toDate: this.toDate || undefined,
        groupId: this.groupId || undefined,
      })
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const a = document.createElement('a');
          a.href = url;
          a.download = `splitguru-expenses-${new Date().toISOString().slice(0, 10)}.csv`;
          a.click();
          URL.revokeObjectURL(url);
        },
        error: (err) => this.error.set(extractErrorMessage(err)),
      });
  }

  printReport(): void {
    window.print();
  }
}
