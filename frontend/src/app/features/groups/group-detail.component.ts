import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  AuditEvent,
  Expense,
  GroupBalances,
  GroupCategory,
  GroupDetail,
  GroupMemberRole,
  UserSummary,
} from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import {
  GROUP_CATEGORIES,
  SUPPORTED_CURRENCIES,
  avatarColorClass,
  extractErrorMessage,
  getInitials,
} from '../../core/utils/formatters';
import { MoneyPipe } from '../../shared/pipes/money.pipe';

@Component({
  selector: 'app-group-detail',
  standalone: true,
  imports: [RouterLink, FormsModule, ReactiveFormsModule, MoneyPipe],
  template: `
    <div class="space-y-6">
      <a routerLink="/groups" class="inline-flex items-center gap-1.5 text-sm font-semibold text-emerald-600 hover:underline">
        ← Back to Groups
      </a>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="h-44 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
      } @else if (group()) {
        <!-- Group Header -->
        <div class="sg-card p-6 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div class="flex items-start gap-4">
            <span [class]="'w-14 h-14 rounded-2xl text-lg font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(group()!.name)">
              {{ initials(group()!.name) }}
            </span>
            <div>
              <div class="flex flex-wrap items-center gap-2">
                <h1 class="text-2xl font-extrabold text-slate-900">{{ group()!.name }}</h1>
                @if (group()!.isArchived) {
                  <span class="text-xs px-2.5 py-0.5 rounded-full bg-amber-100 text-amber-800 font-semibold">Archived</span>
                }
              </div>
              <p class="text-sm text-slate-500 mt-0.5">
                {{ group()!.category }} · {{ group()!.defaultCurrency }} · {{ group()!.members.length }} members · Role: <strong class="text-slate-700">{{ group()!.currentUserRole }}</strong>
              </p>
              @if (group()!.description) {
                <p class="text-sm text-slate-600 mt-1">{{ group()!.description }}</p>
              }
            </div>
          </div>

          <div class="flex flex-wrap gap-2.5">
            @if (!group()!.isArchived) {
              <a [routerLink]="['/expenses/new']" [queryParams]="{ groupId: group()!.id }" class="sg-btn-primary">
                + Add Expense
              </a>
              <a [routerLink]="['/settlements']" [queryParams]="{ groupId: group()!.id }" class="sg-btn-secondary">
                Settle Up
              </a>
            }
          </div>
        </div>

        <!-- Pill Tabs -->
        <div class="flex gap-1.5 bg-slate-200/60 p-1 rounded-2xl overflow-x-auto w-full sm:w-fit">
          @for (t of tabs; track t.id) {
            <button
              type="button"
              (click)="activeTab.set(t.id)"
              class="px-4 py-2 text-xs sm:text-sm font-semibold rounded-xl whitespace-nowrap transition"
              [class.bg-white]="activeTab() === t.id"
              [class.text-slate-900]="activeTab() === t.id"
              [class.shadow-xs]="activeTab() === t.id"
              [class.text-slate-600]="activeTab() !== t.id"
            >
              {{ t.label }}
            </button>
          }
        </div>

        <!-- Tab: Expenses -->
        @if (activeTab() === 'expenses') {
          <div class="sg-card p-5 sm:p-6">
            @if (expenses().length === 0) {
              <div class="py-10 text-center text-sm text-slate-500">No expenses in this group yet.</div>
            } @else {
              <div class="divide-y divide-slate-100">
                @for (exp of expenses(); track exp.id) {
                  <a [routerLink]="['/expenses', exp.id]" class="py-3.5 flex items-center justify-between hover:bg-slate-50 -mx-2 px-2 rounded-xl transition">
                    <div class="min-w-0">
                      <div class="flex items-center gap-2">
                        <span class="text-sm font-semibold text-slate-900 truncate">{{ exp.description }}</span>
                        @if (exp.status === 'Reversed') {
                          <span class="text-[11px] px-2 py-0.5 rounded-full bg-rose-100 text-rose-700 font-semibold">Reversed</span>
                        }
                      </div>
                      <div class="text-xs text-slate-500 mt-0.5">{{ exp.expenseDate }} · {{ exp.category }} · {{ exp.splitMethod }}</div>
                    </div>
                    <div class="text-right shrink-0 pl-4">
                      <div class="text-sm font-bold tabular-nums text-slate-900">{{ exp.totalAmountMinor | money: exp.currency }}</div>
                      <div class="text-xs font-semibold tabular-nums" [class.text-emerald-600]="exp.currentUserNetImpactMinor > 0" [class.text-rose-600]="exp.currentUserNetImpactMinor < 0">
                        {{ exp.currentUserNetImpactMinor | money: exp.currency: true }}
                      </div>
                    </div>
                  </a>
                }
              </div>
            }
          </div>
        }

        <!-- Tab: Balances -->
        @if (activeTab() === 'balances') {
          @if (!balances() || balances()!.balancesByCurrency.length === 0) {
            <div class="sg-card p-10 text-center text-sm text-slate-500">
              All group balances are settled.
            </div>
          } @else {
            <div class="space-y-4">
              <label class="inline-flex items-center gap-2 text-sm font-medium text-slate-700 cursor-pointer">
                <input type="checkbox" [(ngModel)]="simplifyDebts" class="accent-emerald-600" />
                <span>Show simplified debt suggestions</span>
              </label>

              @for (cur of balances()!.balancesByCurrency; track cur.currency) {
                <div class="sg-card p-6 space-y-5">
                  <div class="flex items-center justify-between border-b border-slate-100 pb-3">
                    <span class="font-bold text-slate-900">{{ cur.currency }} Member Balances</span>
                  </div>

                  <div class="divide-y divide-slate-100">
                    @for (mb of cur.memberBalances; track mb.userId) {
                      <div class="py-3 flex items-center justify-between text-sm gap-3">
                        <div class="flex items-center gap-3 min-w-0">
                          <span [class]="'w-9 h-9 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(mb.displayName)">
                            {{ initials(mb.displayName) }}
                          </span>
                          <div class="min-w-0">
                            <div class="font-semibold text-slate-900 truncate">{{ mb.displayName }}</div>
                            <div class="text-xs text-slate-500 tabular-nums">
                              Paid {{ mb.paidMinor | money: cur.currency }} · Share {{ mb.shareMinor | money: cur.currency }}
                            </div>
                          </div>
                        </div>
                        <div class="font-bold tabular-nums shrink-0" [class.text-emerald-600]="mb.netBalanceMinor > 0" [class.text-rose-600]="mb.netBalanceMinor < 0" [class.text-slate-600]="mb.netBalanceMinor === 0">
                          {{ mb.netBalanceMinor | money: cur.currency: true }}
                        </div>
                      </div>
                    }
                  </div>

                  @if (simplifyDebts && cur.simplifiedDebts.length > 0) {
                    <div class="pt-4 border-t border-slate-100 space-y-2.5">
                      <div class="text-[11px] font-bold uppercase tracking-wider text-slate-400">Suggested Simplified Payments</div>
                      @for (sd of cur.simplifiedDebts; track sd.fromUserId + sd.toUserId) {
                        <div class="p-3.5 rounded-xl bg-emerald-50/70 border border-emerald-200/70 flex flex-wrap items-center justify-between gap-2 text-sm">
                          <span><strong>{{ sd.fromUserName }}</strong> pays <strong>{{ sd.toUserName }}</strong></span>
                          <div class="flex items-center gap-3">
                            <span class="font-extrabold tabular-nums text-emerald-700">{{ sd.amountMinor | money: sd.currency }}</span>
                            <a [routerLink]="['/settlements']"
                              [queryParams]="{ groupId: group()!.id, payerId: sd.fromUserId, recipientId: sd.toUserId, currency: sd.currency }"
                              class="px-3 py-1 rounded-lg bg-emerald-600 text-white text-xs font-semibold hover:bg-emerald-700">
                              Record
                            </a>
                          </div>
                        </div>
                      }
                    </div>
                  }
                </div>
              }
            </div>
          }
        }

        <!-- Tab: Members -->
        @if (activeTab() === 'members') {
          <div class="sg-card p-6 space-y-5">
            @if (canAddMembers()) {
              <div class="space-y-3 pb-5 border-b border-slate-100">
                <div class="text-sm font-bold text-slate-900">Add Member</div>
                <div class="flex flex-col sm:flex-row gap-2">
                  <input type="text" [(ngModel)]="memberSearch" (keyup.enter)="searchUsers()"
                    placeholder="Search registered users by email or name..."
                    class="sg-input flex-1" />
                  <button type="button" (click)="searchUsers()" class="sg-btn-primary shrink-0">Search</button>
                </div>
                @if (userResults().length > 0) {
                  <div class="divide-y divide-slate-100 pt-2">
                    @for (u of userResults(); track u.id) {
                      <div class="py-2.5 flex items-center justify-between text-sm">
                        <span><strong>{{ u.displayName }}</strong> <span class="text-slate-500">({{ u.email }})</span></span>
                        <button type="button" (click)="addMember(u.id)" class="sg-btn-primary py-1.5 px-3 text-xs">Add</button>
                      </div>
                    }
                  </div>
                }
              </div>
            }

            <div class="divide-y divide-slate-100">
              @for (m of group()!.members; track m.userId) {
                <div class="py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                  <div class="flex items-center gap-3">
                    <span [class]="'w-9 h-9 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(m.displayName)">
                      {{ initials(m.displayName) }}
                    </span>
                    <div>
                      <div class="text-sm font-semibold text-slate-900">{{ m.displayName }}</div>
                      <div class="text-xs text-slate-500">{{ m.email }} · {{ m.role }}</div>
                    </div>
                  </div>
                  <div class="flex items-center gap-2">
                    @if (canManageRoles() && m.role !== 'Owner') {
                      <select [ngModel]="m.role" (ngModelChange)="changeRole(m.userId, $event)"
                        class="px-2.5 py-1.5 rounded-xl border border-slate-200 text-xs font-semibold bg-white">
                        <option value="Member">Member</option>
                        <option value="Admin">Admin</option>
                      </select>
                    }
                    @if (canRemoveMember(m.role, m.userId)) {
                      <button type="button" (click)="removeMember(m.userId)"
                        class="px-3 py-1.5 rounded-xl text-xs font-semibold text-rose-600 hover:bg-rose-50">Remove</button>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        }

        <!-- Tab: Activity -->
        @if (activeTab() === 'activity') {
          <div class="sg-card p-6">
            @if (activity().length === 0) {
              <div class="py-8 text-center text-sm text-slate-500">No audit events recorded yet.</div>
            } @else {
              <div class="space-y-4">
                @for (ev of activity(); track ev.id) {
                  <div class="flex gap-3 text-sm">
                    <span class="w-2 h-2 rounded-full bg-emerald-500 mt-2 shrink-0"></span>
                    <div>
                      <div class="font-semibold text-slate-900">{{ ev.summary }}</div>
                      <div class="text-xs text-slate-500 mt-0.5">{{ ev.action }} · by {{ ev.actorName }} · {{ ev.createdAt }}</div>
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        }

        <!-- Tab: Settings -->
        @if (activeTab() === 'settings') {
          <div class="sg-card p-6 space-y-6">
            @if (group()!.currentUserRole === 'Owner' || group()!.currentUserRole === 'Admin') {
              <form [formGroup]="editForm" (ngSubmit)="saveSettings()" class="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Group name</label>
                  <input type="text" formControlName="name" class="sg-input" />
                </div>
                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Category</label>
                  <select formControlName="category" class="sg-input">
                    @for (c of categories; track c) {
                      <option [value]="c">{{ c }}</option>
                    }
                  </select>
                </div>
                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Default currency</label>
                  <select formControlName="defaultCurrency" class="sg-input">
                    @for (c of currencies; track c) {
                      <option [value]="c">{{ c }}</option>
                    }
                  </select>
                </div>
                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Description</label>
                  <input type="text" formControlName="description" class="sg-input" />
                </div>
                <div class="sm:col-span-2">
                  <button type="submit" class="sg-btn-primary">Save Changes</button>
                </div>
              </form>
            }

            <div class="pt-5 border-t border-slate-200 flex flex-wrap gap-3">
              @if (group()!.currentUserRole !== 'Owner') {
                <button type="button" (click)="leaveGroup()"
                  class="px-4 py-2 rounded-xl border border-rose-300 text-rose-700 text-sm font-semibold hover:bg-rose-50">
                  Leave Group
                </button>
              }
              @if (canArchive()) {
                @if (!group()!.isArchived) {
                  <button type="button" (click)="setArchive(true)"
                    class="px-4 py-2 rounded-xl border border-amber-300 text-amber-800 text-sm font-semibold hover:bg-amber-50">
                    Archive Group
                  </button>
                } @else {
                  <button type="button" (click)="setArchive(false)"
                    class="px-4 py-2 rounded-xl border border-emerald-300 text-emerald-700 text-sm font-semibold hover:bg-emerald-50">
                    Restore Group
                  </button>
                }
              }
              @if (group()!.currentUserRole === 'Owner') {
                @if (!confirmDelete()) {
                  <button type="button" (click)="confirmDelete.set(true)"
                    class="px-4 py-2 rounded-xl bg-rose-600 text-white text-sm font-semibold hover:bg-rose-700">
                    Delete Group
                  </button>
                } @else {
                  <button type="button" (click)="deleteGroup()"
                    class="px-4 py-2 rounded-xl bg-rose-700 text-white text-sm font-semibold">Confirm Permanent Delete</button>
                  <button type="button" (click)="confirmDelete.set(false)" class="sg-btn-secondary py-2">Cancel</button>
                }
              }
            </div>
          </div>
        }
      }
    </div>
  `,
})
export class GroupDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  protected readonly categories = GROUP_CATEGORIES;
  protected readonly currencies = SUPPORTED_CURRENCIES;

  protected readonly tabs = [
    { id: 'expenses' as const, label: 'Expenses' },
    { id: 'balances' as const, label: 'Balances' },
    { id: 'members' as const, label: 'Members' },
    { id: 'activity' as const, label: 'Activity' },
    { id: 'settings' as const, label: 'Settings' },
  ];

  protected readonly activeTab = signal<'expenses' | 'balances' | 'members' | 'activity' | 'settings'>('expenses');
  protected readonly loading = signal(true);
  protected readonly confirmDelete = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly group = signal<GroupDetail | null>(null);
  protected readonly expenses = signal<Expense[]>([]);
  protected readonly balances = signal<GroupBalances | null>(null);
  protected readonly activity = signal<AuditEvent[]>([]);
  protected readonly userResults = signal<UserSummary[]>([]);

  protected simplifyDebts = true;
  protected memberSearch = '';
  private groupId = '';

  protected readonly editForm = this.fb.nonNullable.group({
    name: ['', [Validators.required]],
    description: [''],
    category: ['Trip' as GroupCategory],
    defaultCurrency: ['INR'],
  });

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

  ngOnInit(): void {
    this.groupId = this.route.snapshot.paramMap.get('groupId')!;
    this.loadAll();
  }

  loadAll(): void {
    this.loading.set(true);
    this.api.getGroup(this.groupId).subscribe({
      next: (g) => {
        this.group.set(g);
        this.editForm.patchValue({
          name: g.name,
          description: g.description || '',
          category: g.category,
          defaultCurrency: g.defaultCurrency,
        });
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });

    this.api.listExpenses({ groupId: this.groupId, includeReversed: true, pageSize: 50 }).subscribe({
      next: (res) => this.expenses.set(res.items),
    });
    this.api.getGroupBalances(this.groupId).subscribe({
      next: (b) => this.balances.set(b),
    });
    this.api.getGroupActivity(this.groupId).subscribe({
      next: (a) => this.activity.set(a),
    });
  }

  canAddMembers(): boolean {
    const g = this.group();
    if (!g || g.isArchived) return false;
    return g.currentUserRole === 'Owner' || g.currentUserRole === 'Admin' || g.permissions.memberCanAddMembers;
  }

  canManageRoles(): boolean {
    const g = this.group();
    if (!g) return false;
    return g.currentUserRole === 'Owner' || (g.currentUserRole === 'Admin' && g.permissions.adminCanChangeMemberRoles);
  }

  canRemoveMember(role: GroupMemberRole, userId: string): boolean {
    const g = this.group();
    const myId = this.auth.currentUser()?.id;
    if (!g || userId === myId || role === 'Owner') return false;
    if (g.currentUserRole === 'Owner') return true;
    return g.currentUserRole === 'Admin' && role === 'Member';
  }

  canArchive(): boolean {
    const g = this.group();
    if (!g) return false;
    return g.currentUserRole === 'Owner' || (g.currentUserRole === 'Admin' && g.permissions.adminCanArchiveGroup);
  }

  searchUsers(): void {
    if (this.memberSearch.trim().length < 2) return;
    this.api.searchUsers(this.memberSearch.trim()).subscribe({
      next: (res) => {
        const existing = new Set(this.group()?.members.map((m) => m.userId) ?? []);
        this.userResults.set(res.filter((u) => !existing.has(u.id)));
      },
    });
  }

  addMember(userId: string): void {
    this.error.set(null);
    this.api.addGroupMember(this.groupId, userId).subscribe({
      next: () => {
        this.toast.success('Member added to group.');
        this.userResults.set([]);
        this.memberSearch = '';
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  changeRole(userId: string, role: GroupMemberRole): void {
    this.api.updateMemberRole(this.groupId, userId, role).subscribe({
      next: () => {
        this.toast.success('Member role updated.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  removeMember(userId: string): void {
    this.api.removeGroupMember(this.groupId, userId).subscribe({
      next: () => {
        this.toast.info('Member removed.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  leaveGroup(): void {
    this.error.set(null);
    this.api.leaveGroup(this.groupId).subscribe({
      next: () => {
        this.toast.info('You left the group.');
        void this.router.navigate(['/groups']);
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  saveSettings(): void {
    if (this.editForm.invalid || !this.group()) return;
    const val = this.editForm.getRawValue();
    this.api
      .updateGroup(this.groupId, {
        name: val.name,
        description: val.description || null,
        category: val.category,
        defaultCurrency: val.defaultCurrency,
        permissions: this.group()!.permissions,
      })
      .subscribe({
        next: () => {
          this.toast.success('Group settings saved.');
          this.loadAll();
        },
        error: (err) => this.error.set(extractErrorMessage(err)),
      });
  }

  setArchive(archive: boolean): void {
    const obs = archive ? this.api.archiveGroup(this.groupId) : this.api.restoreGroup(this.groupId);
    obs.subscribe({
      next: () => {
        this.toast.success(archive ? 'Group archived.' : 'Group restored.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  deleteGroup(): void {
    this.error.set(null);
    this.api.deleteGroup(this.groupId).subscribe({
      next: () => {
        this.toast.info('Group deleted.');
        void this.router.navigate(['/groups']);
      },
      error: (err) => {
        this.confirmDelete.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
