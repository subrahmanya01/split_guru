import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  ExpenseCategory,
  ExpenseSplitInput,
  Friend,
  Group,
  SplitMethod,
} from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import {
  EXPENSE_CATEGORIES,
  SUPPORTED_CURRENCIES,
  avatarColorClass,
  extractErrorMessage,
  fromMinorUnits,
  getInitials,
  offsetIsoDate,
  toMinorUnits,
  todayIsoDate,
} from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

interface PersonOption {
  userId: string;
  displayName: string;
  email: string;
  paidMajor: number;
  selected: boolean;
  exactMajor: number;
  percentage: number;
  ratio: number;
}

@Component({
  selector: 'app-expense-form',
  standalone: true,
  imports: [FormsModule, RouterLink, MoneyPipe],
  template: `
    <div class="max-w-3xl space-y-6">
      <div class="flex items-center justify-between">
        <div>
          <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">
            {{ isEdit() ? 'Edit Expense' : duplicateId ? 'Duplicate Expense' : 'Add Expense' }}
          </h1>
          <p class="text-sm text-slate-500 mt-0.5">Split between a group or directly with friends using any split method.</p>
        </div>
        <a routerLink="/expenses" class="sg-btn-secondary py-2 px-3.5 text-xs">Cancel</a>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <div class="sg-card p-6 sm:p-8 space-y-6">
        <!-- Scope selection -->
        @if (!isEdit()) {
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-4 pb-6 border-b border-slate-100">
            <div>
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Expense scope</label>
              <div class="grid grid-cols-2 gap-1.5 bg-slate-100 p-1 rounded-xl">
                <button type="button" (click)="setMode('group')"
                  class="py-2 rounded-lg text-xs font-bold transition"
                  [class.bg-white]="mode === 'group'" [class.text-slate-900]="mode === 'group'" [class.shadow-xs]="mode === 'group'"
                  [class.text-slate-500]="mode !== 'group'">
                  Group Expense
                </button>
                <button type="button" (click)="setMode('direct')"
                  class="py-2 rounded-lg text-xs font-bold transition"
                  [class.bg-white]="mode === 'direct'" [class.text-slate-900]="mode === 'direct'" [class.shadow-xs]="mode === 'direct'"
                  [class.text-slate-500]="mode !== 'direct'">
                  Direct Friend
                </button>
              </div>
            </div>

            @if (mode === 'group') {
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Select Group</label>
                <select [(ngModel)]="selectedGroupId" (ngModelChange)="onGroupChange($event)" class="sg-input">
                  <option value="">Choose a group...</option>
                  @for (g of groups(); track g.id) {
                    <option [value]="g.id">{{ g.name }} ({{ g.defaultCurrency }})</option>
                  }
                </select>
              </div>
            } @else {
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Select Friend</label>
                <select [(ngModel)]="selectedFriendId" (ngModelChange)="onFriendChange($event)" class="sg-input">
                  <option value="">Choose a friend...</option>
                  @for (f of friends(); track f.userId) {
                    <option [value]="f.userId">{{ f.displayName }} ({{ f.email }})</option>
                  }
                </select>
              </div>
            }
          </div>
        }

        <!-- Core fields -->
        <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="sm:col-span-2">
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Description</label>
            <input type="text" [(ngModel)]="description" placeholder="e.g. Dinner at Fisherman's Wharf" class="sg-input" />
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Total amount</label>
            <div class="flex gap-2">
              <select [(ngModel)]="currency" class="w-24 px-2.5 py-2.5 rounded-xl border border-slate-200 bg-white text-sm font-semibold">
                @for (c of currencies; track c) {
                  <option [value]="c">{{ c }}</option>
                }
              </select>
              <input type="number" step="0.01" min="0.01" [(ngModel)]="totalMajor" (ngModelChange)="onTotalChange()"
                placeholder="0.00" class="sg-input flex-1 font-semibold tabular-nums" />
            </div>
          </div>

          <div>
            <div class="flex items-center justify-between mb-1.5">
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500">Date</label>
              <div class="flex gap-1.5">
                <button type="button" (click)="expenseDate = today()" class="text-[11px] font-semibold text-emerald-600 hover:underline">Today</button>
                <span class="text-slate-300">·</span>
                <button type="button" (click)="expenseDate = yesterday()" class="text-[11px] font-semibold text-slate-500 hover:underline">Yesterday</button>
              </div>
            </div>
            <input type="date" [(ngModel)]="expenseDate" class="sg-input" />
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Category</label>
            <select [(ngModel)]="category" class="sg-input">
              @for (cat of categories; track cat) {
                <option [value]="cat">{{ cat }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Notes (optional)</label>
            <input type="text" [(ngModel)]="notes" placeholder="Receipt ref or details" class="sg-input" />
          </div>
        </div>

        <!-- Payers section -->
        @if (people().length > 0) {
          <div class="space-y-3 pt-5 border-t border-slate-100">
            <div class="flex items-center justify-between">
              <h2 class="text-sm font-bold text-slate-900">Who paid?</h2>
              <label class="inline-flex items-center gap-2 text-xs font-semibold text-slate-600 cursor-pointer">
                <input type="checkbox" [(ngModel)]="multiPayerMode" (ngModelChange)="onMultiPayerToggle($event)" class="accent-emerald-600" />
                <span>Multiple payers</span>
              </label>
            </div>

            @if (!multiPayerMode) {
              <select [(ngModel)]="singlePayerId" (ngModelChange)="onSinglePayerChange($event)" class="sg-input sm:w-80">
                @for (p of people(); track p.userId) {
                  <option [value]="p.userId">{{ p.displayName }}</option>
                }
              </select>
            } @else {
              <div class="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                @for (p of people(); track p.userId) {
                  <div class="flex items-center justify-between p-3 rounded-xl border border-slate-200 bg-slate-50/50 gap-3">
                    <span class="text-sm font-medium text-slate-800 truncate">{{ p.displayName }}</span>
                    <input type="number" step="0.01" min="0" [(ngModel)]="p.paidMajor"
                      class="w-28 px-2.5 py-1.5 rounded-lg border border-slate-200 bg-white text-sm text-right font-semibold tabular-nums" />
                  </div>
                }
              </div>
              <div class="text-xs font-semibold tabular-nums" [class.text-emerald-600]="payerDiffMinor() === 0" [class.text-rose-600]="payerDiffMinor() !== 0">
                Payers total: {{ payerSumMinor() | money: currency }} / {{ totalMinor() | money: currency }}
              </div>
            }
          </div>

          <!-- Split Method & Participants -->
          <div class="space-y-4 pt-5 border-t border-slate-100">
            <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
              <h2 class="text-sm font-bold text-slate-900">Split between participants</h2>
              <div class="inline-flex bg-slate-100 p-1 rounded-xl gap-1">
                @for (m of splitMethods; track m) {
                  <button type="button" (click)="setSplitMethod(m)"
                    class="px-3 py-1.5 rounded-lg text-xs font-bold transition"
                    [class.bg-slate-900]="splitMethod === m" [class.text-white]="splitMethod === m" [class.shadow-xs]="splitMethod === m"
                    [class.text-slate-600]="splitMethod !== m">
                    {{ m }}
                  </button>
                }
              </div>
            </div>

            <div class="divide-y divide-slate-100 border border-slate-200 rounded-2xl overflow-hidden">
              @for (p of people(); track p.userId) {
                <div class="p-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-white">
                  <label class="inline-flex items-center gap-3 cursor-pointer">
                    <input type="checkbox" [(ngModel)]="p.selected" (ngModelChange)="recalcPreview()" class="accent-emerald-600 w-4 h-4" />
                    <span [class]="'w-8 h-8 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(p.displayName)">
                      {{ initials(p.displayName) }}
                    </span>
                    <span class="text-sm font-semibold text-slate-900">{{ p.displayName }}</span>
                  </label>

                  @if (p.selected) {
                    <div class="flex items-center gap-3 justify-end">
                      @if (splitMethod === 'Exact') {
                        <div class="flex items-center gap-1.5">
                          <span class="text-xs font-semibold text-slate-400">{{ currency }}</span>
                          <input type="number" step="0.01" min="0" [(ngModel)]="p.exactMajor" (ngModelChange)="recalcPreview()"
                            class="w-28 px-2.5 py-1.5 rounded-lg border border-slate-200 text-sm text-right font-semibold tabular-nums" />
                        </div>
                      } @else if (splitMethod === 'Percentage') {
                        <div class="flex items-center gap-1.5">
                          <input type="number" step="0.01" min="0" max="100" [(ngModel)]="p.percentage" (ngModelChange)="recalcPreview()"
                            class="w-24 px-2.5 py-1.5 rounded-lg border border-slate-200 text-sm text-right font-semibold tabular-nums" />
                          <span class="text-xs font-semibold text-slate-500">%</span>
                        </div>
                      } @else if (splitMethod === 'Ratio') {
                        <div class="flex items-center gap-1.5">
                          <input type="number" step="1" min="1" [(ngModel)]="p.ratio" (ngModelChange)="recalcPreview()"
                            class="w-20 px-2.5 py-1.5 rounded-lg border border-slate-200 text-sm text-right font-semibold tabular-nums" />
                          <span class="text-xs text-slate-500">shares</span>
                        </div>
                      }
                      <span class="text-sm font-bold text-emerald-700 w-24 text-right tabular-nums">
                        {{ previewShareFor(p.userId) | money: currency }}
                      </span>
                    </div>
                  }
                </div>
              }
            </div>
          </div>
        } @else {
          <div class="p-6 rounded-2xl bg-slate-50 border border-dashed border-slate-200 text-sm text-slate-500 text-center">
            Select a group or friend above to load participants and calculate shares.
          </div>
        }

        <div class="flex justify-end gap-3 pt-5 border-t border-slate-100">
          <a routerLink="/expenses" class="sg-btn-secondary">Cancel</a>
          <button type="button" (click)="submit()" [disabled]="saving()" class="sg-btn-primary px-6">
            {{ saving() ? 'Saving...' : isEdit() ? 'Update Expense' : 'Save Expense' }}
          </button>
        </div>
      </div>
    </div>
  `,
})
export class ExpenseFormComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  protected readonly categories = EXPENSE_CATEGORIES;
  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly splitMethods: SplitMethod[] = ['Equal', 'Exact', 'Percentage', 'Ratio'];

  protected readonly groups = signal<Group[]>([]);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly people = signal<PersonOption[]>([]);
  protected readonly previewMap = signal<Map<string, number>>(new Map());
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly isEdit = signal(false);

  protected editExpenseId: string | null = null;
  protected expectedETag: string | null = null;
  protected duplicateId: string | null = null;

  protected mode: 'group' | 'direct' = 'group';
  protected selectedGroupId = '';
  protected selectedFriendId = '';
  protected description = '';
  protected currency = 'INR';
  protected totalMajor = 0;
  protected expenseDate = todayIsoDate();
  protected category: ExpenseCategory = 'Food';
  protected notes = '';
  protected splitMethod: SplitMethod = 'Equal';
  protected multiPayerMode = false;
  protected singlePayerId = '';

  protected readonly totalMinor = computed(() => toMinorUnits(Number(this.totalMajor) || 0, this.currency));
  protected readonly payerSumMinor = computed(() =>
    this.people().reduce((acc, p) => acc + toMinorUnits(Number(p.paidMajor) || 0, this.currency), 0)
  );
  protected readonly payerDiffMinor = computed(() => this.totalMinor() - this.payerSumMinor());

  private readonly idempotencyKey = crypto.randomUUID ? crypto.randomUUID() : `idem-${Date.now()}`;

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

  today(): string {
    return todayIsoDate();
  }

  yesterday(): string {
    return offsetIsoDate(-1);
  }

  ngOnInit(): void {
    const me = this.auth.currentUser();
    if (me) {
      this.currency = me.preferredCurrency || 'INR';
      this.singlePayerId = me.id;
    }

    this.api.listGroups(false).subscribe({ next: (g) => this.groups.set(g) });
    this.api.listFriends().subscribe({ next: (f) => this.friends.set(f) });

    this.editExpenseId = this.route.snapshot.paramMap.get('expenseId');
    this.duplicateId = this.route.snapshot.queryParamMap.get('duplicate');
    const qGroupId = this.route.snapshot.queryParamMap.get('groupId');
    const qFriendId = this.route.snapshot.queryParamMap.get('friendId');

    if (this.editExpenseId) {
      this.isEdit.set(true);
      this.loadExistingExpense(this.editExpenseId, false);
    } else if (this.duplicateId) {
      this.loadExistingExpense(this.duplicateId, true);
    } else if (qGroupId) {
      this.mode = 'group';
      this.selectedGroupId = qGroupId;
      this.onGroupChange(qGroupId);
    } else if (qFriendId) {
      this.mode = 'direct';
      this.selectedFriendId = qFriendId;
      this.loadDirectFriendPeople(qFriendId);
    }
  }

  setMode(m: 'group' | 'direct'): void {
    this.mode = m;
    this.people.set([]);
    this.previewMap.set(new Map());
    if (m === 'group' && this.selectedGroupId) this.onGroupChange(this.selectedGroupId);
    if (m === 'direct' && this.selectedFriendId) this.loadDirectFriendPeople(this.selectedFriendId);
  }

  onGroupChange(groupId: string): void {
    if (!groupId) {
      this.people.set([]);
      return;
    }
    this.api.getGroup(groupId).subscribe({
      next: (g) => {
        if (!this.isEdit() && !this.duplicateId) {
          this.currency = g.defaultCurrency;
        }
        const meId = this.auth.currentUser()?.id || '';
        const list = g.members
          .filter((m) => m.status === 'Active')
          .map((m) => ({
            userId: m.userId,
            displayName: m.displayName,
            email: m.email,
            paidMajor: m.userId === meId ? Number(this.totalMajor) || 0 : 0,
            selected: true,
            exactMajor: 0,
            percentage: Number((100 / Math.max(1, g.members.length)).toFixed(2)),
            ratio: 1,
          }));
        this.people.set(list);
        if (!this.singlePayerId || !list.some((p) => p.userId === this.singlePayerId)) {
          this.singlePayerId = list.some((p) => p.userId === meId) ? meId : list[0]?.userId || '';
        }
        this.syncSinglePayer();
        this.recalcPreview();
      },
    });
  }

  onFriendChange(friendId: string): void {
    if (!friendId) {
      this.people.set([]);
      return;
    }
    this.loadDirectFriendPeople(friendId);
  }

  private loadDirectFriendPeople(friendId: string): void {
    const me = this.auth.currentUser();
    if (!me) return;
    this.api.getFriendBalance(friendId).subscribe({
      next: (res) => {
        const list: PersonOption[] = [
          {
            userId: me.id,
            displayName: `${me.displayName} (You)`,
            email: me.email,
            paidMajor: Number(this.totalMajor) || 0,
            selected: true,
            exactMajor: 0,
            percentage: 50,
            ratio: 1,
          },
          {
            userId: res.friend.id,
            displayName: res.friend.displayName,
            email: res.friend.email,
            paidMajor: 0,
            selected: true,
            exactMajor: 0,
            percentage: 50,
            ratio: 1,
          },
        ];
        this.people.set(list);
        this.singlePayerId = me.id;
        this.syncSinglePayer();
        this.recalcPreview();
      },
    });
  }

  private loadExistingExpense(id: string, asDuplicate: boolean): void {
    this.api.getExpenseDetail(id).subscribe({
      next: ({ expense }) => {
        this.expectedETag = asDuplicate ? null : expense.eTag ?? null;
        this.description = asDuplicate ? `${expense.description} (Copy)` : expense.description;
        this.currency = expense.currency;
        this.totalMajor = fromMinorUnits(expense.totalAmountMinor, expense.currency);
        this.expenseDate = asDuplicate ? todayIsoDate() : expense.expenseDate;
        this.category = expense.category;
        this.notes = expense.notes || '';
        this.splitMethod = expense.splitMethod;
        this.multiPayerMode = expense.payers.length > 1;
        this.singlePayerId = expense.payers[0]?.userId || '';

        if (expense.groupId) {
          this.mode = 'group';
          this.selectedGroupId = expense.groupId;
          this.api.getGroup(expense.groupId).subscribe({
            next: (g) => {
              const splitByUser = new Map(expense.splits.map((s) => [s.userId, s]));
              const payerByUser = new Map(expense.payers.map((p) => [p.userId, p.amountMinor]));
              const list: PersonOption[] = g.members
                .filter((m) => m.status === 'Active' || splitByUser.has(m.userId) || payerByUser.has(m.userId))
                .map((m) => {
                  const sp = splitByUser.get(m.userId);
                  return {
                    userId: m.userId,
                    displayName: m.displayName,
                    email: m.email,
                    paidMajor: fromMinorUnits(payerByUser.get(m.userId) ?? 0, expense.currency),
                    selected: !!sp,
                    exactMajor: sp ? fromMinorUnits(sp.shareMinor, expense.currency) : 0,
                    percentage: sp?.percentage ?? 0,
                    ratio: sp?.ratio ?? 1,
                  };
                });
              this.people.set(list);
              this.recalcPreview();
            },
          });
        } else {
          this.mode = 'direct';
          const meId = this.auth.currentUser()?.id;
          const other = expense.splits.find((s) => s.userId !== meId) ?? expense.payers.find((p) => p.userId !== meId);
          this.selectedFriendId = other?.userId || '';
          const splitByUser = new Map(expense.splits.map((s) => [s.userId, s]));
          const payerByUser = new Map(expense.payers.map((p) => [p.userId, p.amountMinor]));
          const uniqueIds = Array.from(new Set([...expense.payers.map((p) => p.userId), ...expense.splits.map((s) => s.userId)]));
          const list: PersonOption[] = uniqueIds.map((uid) => {
            const sp = splitByUser.get(uid);
            const name = sp?.displayName || expense.payers.find((p) => p.userId === uid)?.displayName || uid;
            return {
              userId: uid,
              displayName: name,
              email: '',
              paidMajor: fromMinorUnits(payerByUser.get(uid) ?? 0, expense.currency),
              selected: !!sp,
              exactMajor: sp ? fromMinorUnits(sp.shareMinor, expense.currency) : 0,
              percentage: sp?.percentage ?? 50,
              ratio: sp?.ratio ?? 1,
            };
          });
          this.people.set(list);
          this.recalcPreview();
        }
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  onTotalChange(): void {
    this.syncSinglePayer();
    this.recalcPreview();
  }

  onMultiPayerToggle(multi: boolean): void {
    if (!multi) {
      this.syncSinglePayer();
    }
  }

  onSinglePayerChange(userId: string): void {
    this.singlePayerId = userId;
    this.syncSinglePayer();
  }

  private syncSinglePayer(): void {
    if (this.multiPayerMode) return;
    const total = Number(this.totalMajor) || 0;
    this.people.update((list) =>
      list.map((p) => ({
        ...p,
        paidMajor: p.userId === this.singlePayerId ? total : 0,
      }))
    );
  }

  setSplitMethod(method: SplitMethod): void {
    this.splitMethod = method;
    this.recalcPreview();
  }

  recalcPreview(): void {
    const total = toMinorUnits(Number(this.totalMajor) || 0, this.currency);
    const selected = this.people().filter((p) => p.selected);
    if (total <= 0 || selected.length === 0) {
      this.previewMap.set(new Map());
      return;
    }

    const inputs: ExpenseSplitInput[] = selected.map((p) => ({
      userId: p.userId,
      exactAmountMinor: this.splitMethod === 'Exact' ? toMinorUnits(Number(p.exactMajor) || 0, this.currency) : null,
      percentage: this.splitMethod === 'Percentage' ? Number(p.percentage) || 0 : null,
      ratio: this.splitMethod === 'Ratio' ? Number(p.ratio) || 1 : null,
    }));

    this.api.previewSplit(total, this.splitMethod, inputs).subscribe({
      next: (res) => {
        const m = new Map<string, number>();
        res.splits.forEach((s) => m.set(s.userId, s.shareMinor));
        this.previewMap.set(m);
      },
      error: () => {
        // Ignore transient invalid input during typing
      },
    });
  }

  previewShareFor(userId: string): number {
    return this.previewMap().get(userId) ?? 0;
  }

  submit(): void {
    this.error.set(null);
    const totalMinor = toMinorUnits(Number(this.totalMajor) || 0, this.currency);
    if (!this.description.trim()) {
      this.error.set('Please enter an expense description.');
      return;
    }
    if (totalMinor <= 0) {
      this.error.set('Please enter a positive expense amount.');
      return;
    }

    const payers = this.multiPayerMode
      ? this.people()
          .map((p) => ({ userId: p.userId, amountMinor: toMinorUnits(Number(p.paidMajor) || 0, this.currency) }))
          .filter((p) => p.amountMinor > 0)
      : [{ userId: this.singlePayerId, amountMinor: totalMinor }];

    const splits: ExpenseSplitInput[] = this.people()
      .filter((p) => p.selected)
      .map((p) => ({
        userId: p.userId,
        exactAmountMinor: this.splitMethod === 'Exact' ? toMinorUnits(Number(p.exactMajor) || 0, this.currency) : null,
        percentage: this.splitMethod === 'Percentage' ? Number(p.percentage) || 0 : null,
        ratio: this.splitMethod === 'Ratio' ? Number(p.ratio) || 1 : null,
      }));

    if (splits.length === 0) {
      this.error.set('Select at least one participant.');
      return;
    }

    this.saving.set(true);

    if (this.isEdit() && this.editExpenseId) {
      this.api
        .updateExpense(this.editExpenseId, {
          description: this.description.trim(),
          totalAmountMinor: totalMinor,
          currency: this.currency,
          expenseDate: this.expenseDate,
          category: this.category,
          notes: this.notes || null,
          splitMethod: this.splitMethod,
          payers,
          splits,
          expectedETag: this.expectedETag,
        })
        .subscribe({
          next: (updated) => {
            this.saving.set(false);
            this.toast.success('Expense updated.');
            void this.router.navigate(['/expenses', updated.id]);
          },
          error: (err) => {
            this.saving.set(false);
            this.error.set(extractErrorMessage(err));
          },
        });
    } else {
      this.api
        .createExpense({
          groupId: this.mode === 'group' ? this.selectedGroupId || null : null,
          description: this.description.trim(),
          totalAmountMinor: totalMinor,
          currency: this.currency,
          expenseDate: this.expenseDate,
          category: this.category,
          notes: this.notes || null,
          splitMethod: this.splitMethod,
          payers,
          splits,
          idempotencyKey: this.idempotencyKey,
        })
        .subscribe({
          next: (created) => {
            this.saving.set(false);
            this.toast.success('Expense saved and balances updated.');
            void this.router.navigate(['/expenses', created.id]);
          },
          error: (err) => {
            this.saving.set(false);
            this.error.set(extractErrorMessage(err));
          },
        });
    }
  }
}
