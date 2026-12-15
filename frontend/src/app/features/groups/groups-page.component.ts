import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Friend, Group, GroupCategory } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { ToastService } from '../../core/services/toast.service';
import {
  GROUP_CATEGORIES,
  SUPPORTED_CURRENCIES,
  avatarColorClass,
  extractErrorMessage,
  getInitials,
} from '../../core/utils/formatters';

@Component({
  selector: 'app-groups-page',
  standalone: true,
  imports: [RouterLink, ReactiveFormsModule, FormsModule],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Groups</h1>
          <p class="text-sm text-slate-500 mt-0.5">Organize trips, flatmates, couples, and shared events.</p>
        </div>
        <button type="button" (click)="showCreate.set(!showCreate())" class="sg-btn-primary">
          {{ showCreate() ? 'Close Form' : '+ Create Group' }}
        </button>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      @if (showCreate()) {
        <div class="sg-card p-6 space-y-5">
          <h2 class="font-bold text-slate-900">Create a New Group</h2>
          <form [formGroup]="form" (ngSubmit)="createGroup()" class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Group name</label>
              <input type="text" formControlName="name" placeholder="Goa Weekend" class="sg-input" />
            </div>

            <div>
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Category</label>
              <select formControlName="category" class="sg-input">
                @for (cat of categories; track cat) {
                  <option [value]="cat">{{ cat }}</option>
                }
              </select>
            </div>

            <div>
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Default currency</label>
              <select formControlName="defaultCurrency" class="sg-input">
                @for (cur of currencies; track cur) {
                  <option [value]="cur">{{ cur }}</option>
                }
              </select>
            </div>

            <div>
              <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Description (optional)</label>
              <input type="text" formControlName="description" placeholder="Shared villa and travel" class="sg-input" />
            </div>

            @if (friends().length > 0) {
              <div class="sm:col-span-2 space-y-2">
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500">Add friends to group</label>
                <div class="flex flex-wrap gap-2">
                  @for (f of friends(); track f.userId) {
                    <label class="inline-flex items-center gap-2 px-3 py-1.5 rounded-xl border text-xs font-medium cursor-pointer transition"
                      [class.bg-emerald-50]="selectedFriendIds().has(f.userId)"
                      [class.border-emerald-300]="selectedFriendIds().has(f.userId)"
                      [class.text-emerald-800]="selectedFriendIds().has(f.userId)"
                      [class.border-slate-200]="!selectedFriendIds().has(f.userId)">
                      <input type="checkbox" [checked]="selectedFriendIds().has(f.userId)" (change)="toggleFriend(f.userId)" class="accent-emerald-600" />
                      <span>{{ f.displayName }}</span>
                    </label>
                  }
                </div>
              </div>
            }

            <div class="sm:col-span-2 flex justify-end gap-2 pt-2 border-t border-slate-100">
              <button type="button" (click)="showCreate.set(false)" class="sg-btn-secondary">Cancel</button>
              <button type="submit" [disabled]="form.invalid || creating()" class="sg-btn-primary">
                {{ creating() ? 'Creating...' : 'Create Group' }}
              </button>
            </div>
          </form>
        </div>
      }

      <div class="flex items-center justify-between">
        <label class="inline-flex items-center gap-2 text-sm text-slate-600 cursor-pointer font-medium">
          <input type="checkbox" [(ngModel)]="includeArchived" (change)="load()" class="accent-emerald-600 rounded" />
          <span>Show archived groups</span>
        </label>
      </div>

      @if (loading()) {
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          @for (i of [1,2,3,4]; track i) {
            <div class="h-32 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
          }
        </div>
      } @else if (groups().length === 0) {
        <div class="sg-card p-10 text-center text-sm text-slate-500">
          No groups yet. Create your first group to start sharing expenses!
        </div>
      } @else {
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          @for (g of groups(); track g.id) {
            <a [routerLink]="['/groups', g.id]" class="sg-card-hover p-5 block space-y-4">
              <div class="flex items-start justify-between gap-3">
                <div class="flex items-center gap-3.5 min-w-0">
                  <span [class]="'w-11 h-11 rounded-xl text-sm font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(g.name)">
                    {{ initials(g.name) }}
                  </span>
                  <div class="min-w-0">
                    <h3 class="font-bold text-slate-900 truncate">{{ g.name }}</h3>
                    <p class="text-xs text-slate-500 truncate">{{ g.description || g.category }}</p>
                  </div>
                </div>
                <span class="text-xs px-2.5 py-0.5 rounded-full font-semibold shrink-0"
                  [class.bg-slate-100]="!g.isArchived" [class.text-slate-700]="!g.isArchived"
                  [class.bg-amber-100]="g.isArchived" [class.text-amber-800]="g.isArchived">
                  {{ g.isArchived ? 'Archived' : g.category }}
                </span>
              </div>
              <div class="flex items-center justify-between text-xs text-slate-500 pt-3 border-t border-slate-100">
                <span>{{ g.activeMemberCount }} active members · <strong class="text-slate-700">{{ g.currentUserRole }}</strong></span>
                <span class="font-bold text-slate-800 px-2 py-0.5 rounded bg-slate-100">{{ g.defaultCurrency }}</span>
              </div>
            </a>
          }
        </div>
      }
    </div>
  `,
})
export class GroupsPageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  protected readonly categories = GROUP_CATEGORIES;
  protected readonly currencies = SUPPORTED_CURRENCIES;

  protected readonly loading = signal(true);
  protected readonly creating = signal(false);
  protected readonly showCreate = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly groups = signal<Group[]>([]);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly selectedFriendIds = signal<Set<string>>(new Set());

  protected includeArchived = true;

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
    description: [''],
    category: ['Trip' as GroupCategory, [Validators.required]],
    defaultCurrency: ['INR', [Validators.required]],
  });

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

  ngOnInit(): void {
    this.api.listFriends().subscribe({ next: (f) => this.friends.set(f) });
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.api.listGroups(this.includeArchived).subscribe({
      next: (res) => {
        this.groups.set(res);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });
  }

  toggleFriend(userId: string): void {
    this.selectedFriendIds.update((set) => {
      const next = new Set(set);
      if (next.has(userId)) next.delete(userId);
      else next.add(userId);
      return next;
    });
  }

  createGroup(): void {
    if (this.form.invalid) return;
    this.creating.set(true);
    this.error.set(null);
    const val = this.form.getRawValue();
    this.api
      .createGroup({
        name: val.name,
        description: val.description || null,
        category: val.category,
        defaultCurrency: val.defaultCurrency,
        initialMemberUserIds: Array.from(this.selectedFriendIds()),
      })
      .subscribe({
        next: () => {
          this.creating.set(false);
          this.showCreate.set(false);
          this.form.reset({ name: '', description: '', category: 'Trip', defaultCurrency: 'INR' });
          this.selectedFriendIds.set(new Set());
          this.toast.success('Group created.');
          this.load();
        },
        error: (err) => {
          this.creating.set(false);
          this.error.set(extractErrorMessage(err));
        },
      });
  }
}
