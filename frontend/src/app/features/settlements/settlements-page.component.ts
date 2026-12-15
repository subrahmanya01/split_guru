import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import {
  Friend,
  Group,
  GroupMember,
  PaymentMethod,
  Settlement,
} from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import {
  PAYMENT_METHODS,
  SUPPORTED_CURRENCIES,
  extractErrorMessage,
  offsetIsoDate,
  toMinorUnits,
  todayIsoDate,
} from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-settlements-page',
  standalone: true,
  imports: [FormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <div>
        <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Settlements</h1>
        <p class="text-sm text-slate-500 mt-0.5">Record full or partial repayments completed outside the app.</p>
      </div>

      <div class="p-4 rounded-2xl bg-amber-50/90 border border-amber-200 text-amber-900 text-xs sm:text-sm flex items-start gap-3">
        <span class="font-bold px-2 py-0.5 rounded-lg bg-amber-200/70 text-amber-900 text-[11px] shrink-0 mt-0.5">NOTICE</span>
        <span>
          SplitGuru does not transfer money. Recording a settlement logs a payment that you and the other user already completed externally (e.g. via Cash, UPI, or Bank Transfer).
        </span>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <!-- Record settlement form -->
      <div class="sg-card p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Record an External Payment</h2>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Group (optional)</label>
            <select [(ngModel)]="groupId" (ngModelChange)="onGroupChange($event)" class="sg-input">
              <option value="">Direct (across overall friend balance)</option>
              @for (g of groups(); track g.id) {
                <option [value]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Payer (who paid)</label>
            <select [(ngModel)]="payerUserId" class="sg-input">
              <option value="">Select payer...</option>
              @for (p of participantOptions(); track p.userId) {
                <option [value]="p.userId">{{ p.displayName }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Recipient (who received)</label>
            <select [(ngModel)]="recipientUserId" class="sg-input">
              <option value="">Select recipient...</option>
              @for (p of participantOptions(); track p.userId) {
                <option [value]="p.userId">{{ p.displayName }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Amount &amp; Currency</label>
            <div class="flex gap-2">
              <select [(ngModel)]="currency" class="w-24 px-2 py-2.5 rounded-xl border border-slate-200 bg-white text-sm font-semibold">
                @for (c of currencies; track c) {
                  <option [value]="c">{{ c }}</option>
                }
              </select>
              <input type="number" step="0.01" min="0.01" [(ngModel)]="amountMajor" class="sg-input flex-1 font-semibold tabular-nums" />
            </div>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Payment Method</label>
            <select [(ngModel)]="paymentMethod" class="sg-input">
              @for (m of paymentMethods; track m) {
                <option [value]="m">{{ m }}</option>
              }
            </select>
          </div>

          <div>
            <div class="flex items-center justify-between mb-1.5">
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500">Date</label>
              <div class="flex gap-1.5">
                <button type="button" (click)="settlementDate = today()" class="text-[11px] font-semibold text-emerald-600 hover:underline">Today</button>
                <span class="text-slate-300">·</span>
                <button type="button" (click)="settlementDate = yesterday()" class="text-[11px] font-semibold text-slate-500 hover:underline">Yesterday</button>
              </div>
            </div>
            <input type="date" [(ngModel)]="settlementDate" class="sg-input" />
          </div>

          <div class="sm:col-span-2 lg:col-span-3 flex flex-col sm:flex-row gap-3 items-stretch sm:items-center pt-1">
            <input type="text" [(ngModel)]="notes" placeholder="Optional reference note (e.g. UPI transaction ref)" class="sg-input flex-1" />
            <button type="button" (click)="recordSettlement()" [disabled]="saving()" class="sg-btn-primary shrink-0 px-6">
              {{ saving() ? 'Recording...' : 'Record Settlement' }}
            </button>
          </div>
        </div>
      </div>

      <!-- History -->
      <div class="sg-card p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Settlement History</h2>

        @if (loading()) {
          <div class="py-8 text-center text-sm text-slate-500">Loading settlements...</div>
        } @else if (settlements().length === 0) {
          <div class="py-10 text-center text-sm text-slate-500">No settlements recorded yet.</div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (s of settlements(); track s.id) {
              <div class="py-4 space-y-3">
                <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                  <div>
                    <div class="flex flex-wrap items-center gap-2 text-sm font-semibold text-slate-900">
                      <span>{{ s.payerName }} → {{ s.recipientName }}</span>
                      <span class="text-[11px] px-2.5 py-0.5 rounded-full font-semibold"
                        [class.bg-emerald-100]="s.status === 'Confirmed'" [class.text-emerald-700]="s.status === 'Confirmed'"
                        [class.bg-sky-50]="s.status === 'Recorded'" [class.text-sky-700]="s.status === 'Recorded'"
                        [class.bg-amber-100]="s.status === 'Disputed'" [class.text-amber-800]="s.status === 'Disputed'"
                        [class.bg-rose-100]="s.status === 'Reversed'" [class.text-rose-700]="s.status === 'Reversed'">
                        {{ s.status }}
                      </span>
                    </div>
                    <div class="text-xs text-slate-500 mt-1">
                      {{ s.settlementDate }} · {{ s.paymentMethod }} · {{ s.groupName || 'Direct' }}
                      @if (s.notes) { · {{ s.notes }} }
                      @if (s.disputeReason) { · <span class="text-amber-700">Dispute: {{ s.disputeReason }}</span> }
                      @if (s.reversalReason) { · <span class="text-rose-600">Reversed: {{ s.reversalReason }}</span> }
                    </div>
                  </div>

                  <div class="flex flex-wrap items-center gap-2 shrink-0">
                    <span class="text-base font-extrabold tabular-nums text-slate-900 mr-2">{{ s.amountMinor | money: s.currency }}</span>

                    @if (s.recipientUserId === myId() && s.status === 'Recorded') {
                      <button type="button" (click)="confirm(s.id)" class="sg-btn-primary py-1.5 px-3 text-xs">Confirm</button>
                    }
                    @if (s.recipientUserId === myId() && (s.status === 'Recorded' || s.status === 'Confirmed')) {
                      <button type="button" (click)="openAction(s.id, 'dispute')"
                        class="px-3 py-1.5 rounded-xl border border-amber-300 text-amber-800 text-xs font-semibold hover:bg-amber-50">Dispute</button>
                    }
                    @if (s.status !== 'Reversed') {
                      <button type="button" (click)="openAction(s.id, 'reverse')"
                        class="px-3 py-1.5 rounded-xl border border-rose-200 text-rose-600 text-xs font-semibold hover:bg-rose-50">Reverse</button>
                    }
                  </div>
                </div>

                @if (pendingAction()?.id === s.id) {
                  <div class="p-3.5 rounded-xl bg-slate-50 border border-slate-200 flex flex-col sm:flex-row gap-2 items-stretch sm:items-center">
                    <input type="text" [(ngModel)]="actionReason"
                      [placeholder]="pendingAction()!.type === 'dispute' ? 'Reason for disputing this payment...' : 'Reason for reversing erroneous settlement...'"
                      class="sg-input flex-1 py-2" />
                    <div class="flex gap-2">
                      <button type="button" (click)="submitAction()"
                        class="px-4 py-2 rounded-xl bg-rose-600 text-white text-xs font-semibold hover:bg-rose-700">
                        {{ pendingAction()!.type === 'dispute' ? 'Submit Dispute' : 'Confirm Reversal' }}
                      </button>
                      <button type="button" (click)="pendingAction.set(null)" class="sg-btn-secondary py-2 px-3 text-xs">Cancel</button>
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        }
      </div>
    </div>
  `,
})
export class SettlementsPageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly paymentMethods = PAYMENT_METHODS;

  protected readonly groups = signal<Group[]>([]);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly groupMembers = signal<GroupMember[]>([]);
  protected readonly settlements = signal<Settlement[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly pendingAction = signal<{ id: string; type: 'dispute' | 'reverse' } | null>(null);

  protected actionReason = '';
  protected groupId = '';
  protected payerUserId = '';
  protected recipientUserId = '';
  protected currency = 'INR';
  protected amountMajor = 0;
  protected paymentMethod: PaymentMethod = 'UPI';
  protected settlementDate = todayIsoDate();
  protected notes = '';

  myId(): string {
    return this.auth.currentUser()?.id ?? '';
  }

  today(): string {
    return todayIsoDate();
  }

  yesterday(): string {
    return offsetIsoDate(-1);
  }

  participantOptions(): Array<{ userId: string; displayName: string }> {
    if (this.groupId && this.groupMembers().length > 0) {
      return this.groupMembers().map((m) => ({ userId: m.userId, displayName: m.displayName }));
    }
    const me = this.auth.currentUser();
    const list: Array<{ userId: string; displayName: string }> = me
      ? [{ userId: me.id, displayName: `${me.displayName} (You)` }]
      : [];
    for (const f of this.friends()) {
      list.push({ userId: f.userId, displayName: f.displayName });
    }
    return list;
  }

  ngOnInit(): void {
    const me = this.auth.currentUser();
    if (me) {
      this.currency = me.preferredCurrency || 'INR';
      this.payerUserId = me.id;
    }

    this.api.listGroups(false).subscribe({ next: (g) => this.groups.set(g) });
    this.api.listFriends().subscribe({ next: (f) => this.friends.set(f) });

    const qGroup = this.route.snapshot.queryParamMap.get('groupId');
    const qFriend = this.route.snapshot.queryParamMap.get('friendId');
    const qPayer = this.route.snapshot.queryParamMap.get('payerId');
    const qRec = this.route.snapshot.queryParamMap.get('recipientId');
    const qCur = this.route.snapshot.queryParamMap.get('currency');

    if (qCur) this.currency = qCur;
    if (qGroup) {
      this.groupId = qGroup;
      this.onGroupChange(qGroup);
    }
    if (qFriend) this.recipientUserId = qFriend;
    if (qPayer) this.payerUserId = qPayer;
    if (qRec) this.recipientUserId = qRec;

    this.loadSettlements();
  }

  onGroupChange(gid: string): void {
    if (!gid) {
      this.groupMembers.set([]);
      return;
    }
    this.api.getGroup(gid).subscribe({
      next: (g) => {
        this.groupMembers.set(g.members);
        this.currency = g.defaultCurrency;
      },
    });
  }

  loadSettlements(): void {
    this.loading.set(true);
    this.api.listSettlements({ pageSize: 50 }).subscribe({
      next: (res) => {
        this.settlements.set(res.items);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });
  }

  recordSettlement(): void {
    this.error.set(null);
    const amountMinor = toMinorUnits(Number(this.amountMajor) || 0, this.currency);
    if (!this.payerUserId || !this.recipientUserId || amountMinor <= 0) {
      this.error.set('Select payer, recipient, and a positive amount.');
      return;
    }

    this.saving.set(true);
    this.api
      .createSettlement({
        groupId: this.groupId || null,
        payerUserId: this.payerUserId,
        recipientUserId: this.recipientUserId,
        amountMinor,
        currency: this.currency,
        settlementDate: this.settlementDate,
        paymentMethod: this.paymentMethod,
        notes: this.notes || null,
        idempotencyKey: `set-${Date.now()}-${Math.random().toString(36).slice(2)}`,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.amountMajor = 0;
          this.notes = '';
          this.toast.success('Settlement recorded and balances updated.');
          this.loadSettlements();
        },
        error: (err) => {
          this.saving.set(false);
          this.error.set(extractErrorMessage(err));
        },
      });
  }

  confirm(id: string): void {
    this.api.confirmSettlement(id).subscribe({
      next: () => {
        this.toast.success('Settlement confirmed.');
        this.loadSettlements();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  openAction(id: string, type: 'dispute' | 'reverse'): void {
    this.actionReason = '';
    this.pendingAction.set({ id, type });
  }

  submitAction(): void {
    const act = this.pendingAction();
    if (!act || this.actionReason.trim().length < 3) {
      this.error.set('Please enter at least 3 characters for the reason.');
      return;
    }
    const obs =
      act.type === 'dispute'
        ? this.api.disputeSettlement(act.id, this.actionReason.trim())
        : this.api.reverseSettlement(act.id, this.actionReason.trim());

    obs.subscribe({
      next: () => {
        this.pendingAction.set(null);
        this.actionReason = '';
        this.toast.info(act.type === 'dispute' ? 'Settlement disputed.' : 'Settlement reversed.');
        this.loadSettlements();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
