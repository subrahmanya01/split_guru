import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Friend, Group, GroupCategory } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { GROUP_CATEGORIES, SUPPORTED_CURRENCIES, extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-groups-page',
  standalone: true,
  imports: [RouterLink, ReactiveFormsModule, FormsModule],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Groups</h1>
          <p class="text-sm text-slate-500">Organize trips, flatmates, couples, and shared events.</p>
        </div>
        <button
          type="button"
          (click)="showCreate.set(!showCreate())"
          class="px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold shadow-sm"
        >
          {{ showCreate() ? 'Close Form' : '+ Create Group' }}
        </button>
      </div>

      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      @if (showCreate()) {
        <div class="bg-white rounded-2xl border border-slate-200 p-6 space-y-4">
          <h2 class="font-semibold text-slate-900">New Group</h2>
          <form [formGroup]="form" (ngSubmit)="createGroup()" class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Group name</label>
              <input type="text" formControlName="name" placeholder="Goa Weekend"
                class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>

            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Category</label>
              <select formControlName="category" class="w-full px-3.5 py-2 rounded-xl border border-slate-300 bg-white text-sm">
                @for (cat of categories; track cat) {
                  <option [value]="cat">{{ cat }}</option>
                }
              </select>
            </div>

            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Default currency</label>
              <select formControlName="defaultCurrency" class="w-full px-3.5 py-2 rounded-xl border border-slate-300 bg-white text-sm">
                @for (cur of currencies; track cur) {
                  <option [value]="cur">{{ cur }}</option>
                }
              </select>
            </div>

            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Description (optional)</label>
              <input type="text" formControlName="description" placeholder="Shared villa and travel"
                class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>

            @if (friends().length > 0) {
              <div class="sm:col-span-2 space-y-2">
                <label class="block text-sm font-medium text-slate-700">Add friends to group</label>
                <div class="flex flex-wrap gap-2">
                  @for (f of friends(); track f.userId) {
                    <label class="inline-flex items-center gap-2 px-3 py-1.5 rounded-lg border border-slate-200 text-xs cursor-pointer hover:bg-slate-50">
                      <input type="checkbox" [checked]="selectedFriendIds().has(f.userId)" (change)="toggleFriend(f.userId)" />
                      <span>{{ f.displayName }}</span>
                    </label>
                  }
                </div>
              </div>
            }

            <div class="sm:col-span-2 flex justify-end gap-2">
              <button type="button" (click)="showCreate.set(false)" class="px-4 py-2 rounded-xl border border-slate-200 text-sm">Cancel</button>
              <button type="submit" [disabled]="form.invalid || creating()"
                class="px-5 py-2 rounded-xl bg-emerald-600 text-white text-sm font-semibold hover:bg-emerald-700 disabled:opacity-50">
                {{ creating() ? 'Creating...' : 'Create Group' }}
              </button>
            </div>
          </form>
        </div>
      }

      <div class="flex items-center gap-2 text-sm">
        <label class="inline-flex items-center gap-2 text-slate-600 cursor-pointer">
          <input type="checkbox" [(ngModel)]="includeArchived" (change)="load()" />
          <span>Show archived groups</span>
        </label>
      </div>

      @if (loading()) {
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          @for (i of [1,2]; track i) {
            <div class="h-28 bg-white rounded-2xl border border-slate-200 animate-pulse"></div>
          }
        </div>
      } @else if (groups().length === 0) {
        <div class="bg-white rounded-2xl border border-slate-200 p-8 text-center text-sm text-slate-500">
          No groups yet. Create your first group to start sharing expenses!
        </div>
      } @else {
        <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
          @for (g of groups(); track g.id) {
            <a [routerLink]="['/groups', g.id]" class="bg-white rounded-2xl border border-slate-200 p-5 hover:border-emerald-300 hover:shadow-sm transition block space-y-2">
              <div class="flex items-start justify-between gap-2">
                <div>
                  <h3 class="font-semibold text-slate-900">{{ g.name }}</h3>
                  <p class="text-xs text-slate-500">{{ g.description || g.category }}</p>
                </div>
                <span class="text-xs px-2.5 py-0.5 rounded-full font-medium"
                  [class.bg-slate-100]="!g.isArchived" [class.text-slate-700]="!g.isArchived"
                  [class.bg-amber-50]="g.isArchived" [class.text-amber-700]="g.isArchived">
                  {{ g.isArchived ? 'Archived' : g.category }}
                </span>
              </div>
              <div class="flex items-center justify-between text-xs text-slate-500 pt-2 border-t border-slate-100">
                <span>{{ g.activeMemberCount }} members · Role: {{ g.currentUserRole }}</span>
                <span class="font-semibold text-slate-700">{{ g.defaultCurrency }}</span>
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
          this.load();
        },
        error: (err) => {
          this.creating.set(false);
          this.error.set(extractErrorMessage(err));
        },
      });
  }
}
