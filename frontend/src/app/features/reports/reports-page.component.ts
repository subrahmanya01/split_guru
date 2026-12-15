import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Group, ReportSummary } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { ToastService } from '../../core/services/toast.service';
import { extractErrorMessage, offsetIsoDate, startOfMonthIsoDate, todayIsoDate } from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-reports-page',
  standalone: true,
  imports: [FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Reports &amp; Exports</h1>
          <p class="text-sm text-slate-500 mt-0.5">Monthly summaries, category breakdown, group spending, and CSV export.</p>
        </div>
        <div class="flex gap-2.5 no-print">
          <button type="button" (click)="exportCsv()" [disabled]="exporting()" class="sg-btn-primary flex-1 sm:flex-none">
            {{ exporting() ? 'Exporting...' : 'Export CSV' }}
          </button>
          <button type="button" (click)="printReport()" class="sg-btn-secondary flex-1 sm:flex-none">
            Print / PDF
          </button>
        </div>
      </div>

      <!-- Mobile-friendly Filters -->
      <div class="sg-card p-4 space-y-3 no-print">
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
            Last 30 days
          </button>
        </div>

        <div class="grid grid-cols-2 sm:grid-cols-3 gap-3 items-end">
          <div>
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">From date</label>
            <input type="date" [(ngModel)]="fromDate" (change)="load()" class="sg-input" />
          </div>
          <div>
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">To date</label>
            <input type="date" [(ngModel)]="toDate" (change)="load()" class="sg-input" />
          </div>
          <div class="col-span-2 sm:col-span-1">
            <label class="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1">Group</label>
            <select [(ngModel)]="groupId" (change)="load()" class="sg-input">
              <option value="">All groups</option>
              @for (g of groups(); track g.id) {
                <option [value]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>
        </div>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-44 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (report()) {
        <!-- Paid by me vs My Share -->
        @if (report()!.paidByMeTotals.length > 0) {
          <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
            @for (p of report()!.paidByMeTotals; track p.currency) {
              <div class="sg-card p-5 space-y-1.5">
                <div class="text-[11px] font-bold uppercase tracking-wider text-slate-400">{{ p.currency }} Paid vs Share</div>
                <div class="text-xl font-extrabold tabular-nums text-slate-900">Paid: {{ p.totalOwedToUserMinor | money: p.currency }}</div>
                <div class="text-sm text-slate-600 tabular-nums">Your share: {{ p.totalUserOwesMinor | money: p.currency }}</div>
              </div>
            }
          </div>
        }

        <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <!-- Monthly summary -->
          <div class="sg-card p-5 sm:p-6 space-y-4">
            <h2 class="font-bold text-slate-900">Monthly Summary</h2>
            @if (report()!.monthly.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">No data for this period.</p>
            } @else {
              <div class="overflow-x-auto">
                <table class="w-full text-sm">
                  <thead>
                    <tr class="text-left text-[11px] font-bold uppercase tracking-wider text-slate-400 border-b border-slate-100">
                      <th class="py-2.5">Month</th>
                      <th class="py-2.5">Count</th>
                      <th class="py-2.5 text-right">Your Share</th>
                      <th class="py-2.5 text-right">You Paid</th>
                    </tr>
                  </thead>
                  <tbody class="divide-y divide-slate-100">
                    @for (m of report()!.monthly; track m.month + m.currency) {
                      <tr>
                        <td class="py-3 font-semibold text-slate-900">{{ m.month }} <span class="text-xs text-slate-400">({{ m.currency }})</span></td>
                        <td class="py-3 text-slate-500 tabular-nums">{{ m.expenseCount }}</td>
                        <td class="py-3 text-right font-bold tabular-nums text-slate-900">{{ m.userShareMinor | money: m.currency }}</td>
                        <td class="py-3 text-right font-semibold tabular-nums text-emerald-600">{{ m.userPaidMinor | money: m.currency }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </div>

          <!-- Category breakdown -->
          <div class="sg-card p-5 sm:p-6 space-y-4">
            <h2 class="font-bold text-slate-900">Category Breakdown</h2>
            @if (report()!.categories.length === 0) {
              <p class="text-sm text-slate-500 py-6 text-center">No category data.</p>
            } @else {
              <div class="space-y-3.5">
                @for (c of report()!.categories; track c.category + c.currency) {
                  <div>
                    <div class="flex justify-between text-sm mb-1.5">
                      <span class="font-semibold text-slate-800">{{ c.category }} <span class="text-xs font-normal text-slate-400">({{ c.expenseCount }})</span></span>
                      <span class="font-bold tabular-nums text-slate-900">{{ c.userShareMinor | money: c.currency }}</span>
                    </div>
                    <div class="h-2.5 rounded-full bg-slate-100 overflow-hidden">
                      <div class="h-full bg-gradient-to-r from-emerald-500 to-teal-500 rounded-full transition-all duration-300" [style.width.%]="categoryPercent(c.userShareMinor)"></div>
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        </div>

        <!-- Group spending -->
        <div class="sg-card p-5 sm:p-6 space-y-4">
          <h2 class="font-bold text-slate-900">Group-wise Spending</h2>
          @if (report()!.groups.length === 0) {
            <p class="text-sm text-slate-500 py-6 text-center">No group expenses in this period.</p>
          } @else {
            <div class="divide-y divide-slate-100">
              @for (g of report()!.groups; track g.groupId + g.currency) {
                <div class="py-3 flex items-center justify-between text-sm">
                  <div>
                    <span class="font-semibold text-slate-900">{{ g.groupName }}</span>
                    <span class="text-xs text-slate-500 ml-2">{{ g.expenseCount }} expenses</span>
                  </div>
                  <div class="text-right tabular-nums">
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
  private readonly toast = inject(ToastService);

  protected readonly loading = signal(true);
  protected readonly exporting = signal(false);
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
    this.exporting.set(true);
    this.error.set(null);
    this.api
      .exportExpensesCsv({
        fromDate: this.fromDate || undefined,
        toDate: this.toDate || undefined,
        groupId: this.groupId || undefined,
      })
      .subscribe({
        next: (blob) => {
          this.exporting.set(false);
          const csvBlob = new Blob([blob], { type: 'text/csv;charset=utf-8;' });
          const url = URL.createObjectURL(csvBlob);
          const a = document.createElement('a');
          a.style.display = 'none';
          a.href = url;
          a.download = `splitguru-expenses-${todayIsoDate()}.csv`;
          document.body.appendChild(a);
          a.click();
          document.body.removeChild(a);
          setTimeout(() => URL.revokeObjectURL(url), 1000);
          this.toast.success('CSV export downloaded.');
        },
        error: (err) => {
          this.exporting.set(false);
          this.error.set(extractErrorMessage(err));
        },
      });
  }

  printReport(): void {
    window.print();
  }
}
