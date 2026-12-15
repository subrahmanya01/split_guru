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
import {
  PAYMENT_METHODS,
  SUPPORTED_CURRENCIES,
  extractErrorMessage,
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
        <h1 class="text-2xl font-bold text-slate-900">Settlements</h1>
        <p class="text-sm text-slate-500">Record full or partial repayments completed outside the app.</p>
      </div>

      <div class="p-4 rounded-xl bg-amber-50 border border-amber-200 text-amber-900 text-xs sm:text-sm">
        <strong>Note:</strong> SplitGuru does not transfer money. Recording a settlement logs a payment that you and the other user already completed externally (e.g., via Cash, UPI, or Bank Transfer).
      </div>

      @if (notice()) {
        <div class="p-3 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{{ notice() }}</div>
      }
      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      <!-- Record settlement form -->
      <div class="bg-white rounded-2xl border border-slate-200 p-6 space-y-4">
        <h2 class="font-semibold text-slate-900">Record an External Payment</h2>
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Group (optional — leave blank for direct)</label>
            <select [(ngModel)]="groupId" (ngModelChange)="onGroupChange($event)"
              class="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-sm">
              <option value="">Direct (across overall friend balance)</option>
              @for (g of groups(); track g.id) {
                <option [value]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Payer (who paid)</label>
            <select [(ngModel)]="payerUserId" class="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-sm">
              <option value="">Select payer...</option>
              @for (p of participantOptions(); track p.userId) {
                <option [value]="p.userId">{{ p.displayName }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Recipient (who received)</label>
            <select [(ngModel)]="recipientUserId" class="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-sm">
              <option value="">Select recipient...</option>
              @for (p of participantOptions(); track p.userId) {
                <option [value]="p.userId">{{ p.displayName }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Amount & Currency</label>
            <div class="flex gap-2">
              <select [(ngModel)]="currency" class="w-24 px-2 py-2 rounded-xl border border-slate-300 bg-white text-sm">
                @for (c of currencies; track c) {
                  <option [value]="c">{{ c }}</option>
                }
              </select>
              <input type="number" step="0.01" min="0.01" [(ngModel)]="amountMajor"
                class="flex-1 px-3 py-2 rounded-xl border border-slate-300 text-sm" />
            </div>
          </div>

          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Payment Method</label>
            <select [(ngModel)]="paymentMethod" class="w-full px-3 py-2 rounded-xl border border-slate-300 bg-white text-sm">
              @for (m of paymentMethods; track m) {
                <option [value]="m">{{ m }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-medium text-slate-600 mb-1">Date</label>
            <input type="date" [(ngModel)]="settlementDate" class="w-full px-3 py-2 rounded-xl border border-slate-300 text-sm" />
          </div>

          <div class="sm:col-span-2 lg:col-span-3 flex flex-col sm:flex-row gap-3 items-stretch sm:items-center">
            <input type="text" [(ngModel)]="notes" placeholder="Optional reference note (e.g. UPI transaction note)"
              class="flex-1 px-3 py-2 rounded-xl border border-slate-300 text-sm" />
            <button type="button" (click)="recordSettlement()" [disabled]="saving()"
              class="px-5 py-2.5 rounded-xl bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white text-sm font-semibold">
              {{ saving() ? 'Recording...' : 'Record Settlement' }}
            </button>
          </div>
        </div>
      </div>

      <!-- History -->
      <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
        <h2 class="font-semibold text-slate-900">Settlement History</h2>

        @if (loading()) {
          <div class="py-6 text-center text-sm text-slate-500">Loading settlements...</div>
        } @else if (settlements().length === 0) {
          <div class="py-8 text-center text-sm text-slate-500">No settlements recorded yet.</div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (s of settlements(); track s.id) {
              <div class="py-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <div>
                  <div class="text-sm font-semibold text-slate-900">
                    {{ s.payerName }} → {{ s.recipientName }}
                    <span class="ml-2 text-xs px-2 py-0.5 rounded-full font-medium"
                      [class.bg-emerald-100]="s.status === 'Confirmed'" [class.text-emerald-700]="s.status === 'Confirmed'"
                      [class.bg-blue-50]="s.status === 'Recorded'" [class.text-blue-700]="s.status === 'Recorded'"
                      [class.bg-amber-100]="s.status === 'Disputed'" [class.text-amber-800]="s.status === 'Disputed'"
                      [class.bg-rose-100]="s.status === 'Reversed'" [class.text-rose-700]="s.status === 'Reversed'">
                      {{ s.status }}
                    </span>
                  </div>
                  <div class="text-xs text-slate-500 mt-0.5">
                    {{ s.settlementDate }} · {{ s.paymentMethod }} · {{ s.groupName || 'Direct' }}
                    @if (s.notes) { · {{ s.notes }} }
                    @if (s.disputeReason) { · Dispute: {{ s.disputeReason }} }
                    @if (s.reversalReason) { · Reversed: {{ s.reversalReason }} }
                  </div>
                </div>

                <div class="flex items-center gap-2 shrink-0">
                  <span class="text-sm font-bold text-slate-900 mr-2">{{ s.amountMinor | money: s.currency }}</span>

                  @if (s.recipientUserId === myId() && s.status === 'Recorded') {
                    <button type="button" (click)="confirm(s.id)"
                      class="px-2.5 py-1 rounded-lg bg-emerald-600 text-white text-xs font-semibold hover:bg-emerald-700">Confirm</button>
                  }
                  @if (s.recipientUserId === myId() && (s.status === 'Recorded' || s.status === 'Confirmed')) {
                    <button type="button" (click)="dispute(s.id)"
                      class="px-2.5 py-1 rounded-lg border border-amber-300 text-amber-800 text-xs font-semibold hover:bg-amber-50">Dispute</button>
                  }
                  @if (s.status !== 'Reversed') {
                    <button type="button" (click)="reverse(s.id)"
                      class="px-2.5 py-1 rounded-lg border border-rose-200 text-rose-600 text-xs font-semibold hover:bg-rose-50">Reverse</button>
                  }
                </div>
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

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly paymentMethods = PAYMENT_METHODS;

  protected readonly groups = signal<Group[]>([]);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly groupMembers = signal<GroupMember[]>([]);
  protected readonly settlements = signal<Settlement[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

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
    this.notice.set(null);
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
          this.notice.set('Settlement recorded and balances updated.');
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
        this.notice.set('Settlement confirmed.');
        this.loadSettlements();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  dispute(id: string): void {
    const reason = prompt('Reason for disputing this settlement:');
    if (!reason || reason.trim().length < 3) return;
    this.api.disputeSettlement(id, reason.trim()).subscribe({
      next: () => {
        this.notice.set('Settlement disputed and removed from active balances.');
        this.loadSettlements();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  reverse(id: string): void {
    const reason = prompt('Reason for reversing this erroneous settlement:');
    if (!reason || reason.trim().length < 3) return;
    this.api.reverseSettlement(id, reason.trim()).subscribe({
      next: () => {
        this.notice.set('Settlement reversed.');
        this.loadSettlements();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
