import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Friend, FriendRequest, UserSummary } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { ToastService } from '../../core/services/toast.service';
import { avatarColorClass, extractErrorMessage, getInitials } from '../../core/utils/formatters';

@Component({
  selector: 'app-friends-page',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-6">
      <div>
        <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Friends</h1>
        <p class="text-sm text-slate-500 mt-0.5">Find registered users, manage friend requests, and view shared balances.</p>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <!-- Find users -->
      <div class="sg-card p-5 sm:p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Find &amp; Add Friends</h2>
        <div class="flex flex-col sm:flex-row gap-2.5">
          <input
            type="text"
            [(ngModel)]="searchQuery"
            (keyup.enter)="searchUsers()"
            placeholder="Search by email or display name (min 2 characters)..."
            class="sg-input flex-1"
          />
          <button type="button" (click)="searchUsers()" class="sg-btn-primary shrink-0">
            Search Users
          </button>
        </div>

        @if (searchResults().length > 0) {
          <div class="divide-y divide-slate-100 border-t border-slate-100 pt-2">
            @for (u of searchResults(); track u.id) {
              <div class="py-3 flex items-center justify-between gap-3">
                <div class="flex items-center gap-3 min-w-0">
                  <span [class]="'w-9 h-9 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(u.displayName)">
                    {{ initials(u.displayName) }}
                  </span>
                  <div class="min-w-0">
                    <div class="text-sm font-semibold text-slate-900 truncate">{{ u.displayName }}</div>
                    <div class="text-xs text-slate-500 truncate">{{ u.email }}</div>
                  </div>
                </div>
                <button type="button" (click)="sendRequest(u.id)"
                  class="px-3.5 py-1.5 rounded-xl bg-emerald-50 text-emerald-700 hover:bg-emerald-100 text-xs font-semibold transition shrink-0">
                  + Add Friend
                </button>
              </div>
            }
          </div>
        }
      </div>

      <!-- Pending Requests -->
      @if (requests().length > 0) {
        <div class="sg-card p-5 sm:p-6 space-y-3">
          <div class="flex items-center gap-2">
            <h2 class="font-bold text-slate-900">Pending Requests</h2>
            <span class="text-xs font-bold px-2 py-0.5 rounded-full bg-amber-100 text-amber-800">{{ requests().length }}</span>
          </div>
          <div class="divide-y divide-slate-100">
            @for (req of requests(); track req.requestId) {
              <div class="py-3 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <div class="flex items-center gap-3 min-w-0">
                  <span [class]="'w-9 h-9 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(req.displayName)">
                    {{ initials(req.displayName) }}
                  </span>
                  <div class="min-w-0">
                    <div class="text-sm font-semibold text-slate-900 truncate">{{ req.displayName }}</div>
                    <div class="text-xs text-slate-500 truncate">
                      {{ req.email }} · {{ req.direction === 'Incoming' ? 'Wants to connect' : 'Request sent' }}
                    </div>
                  </div>
                </div>
                @if (req.direction === 'Incoming') {
                  <div class="flex gap-2 shrink-0">
                    <button type="button" (click)="accept(req.requestId)" class="sg-btn-primary py-1.5 px-3 text-xs">Accept</button>
                    <button type="button" (click)="reject(req.requestId)" class="sg-btn-secondary py-1.5 px-3 text-xs">Decline</button>
                  </div>
                } @else {
                  <span class="text-xs px-2.5 py-1 rounded-full bg-amber-50 text-amber-700 font-semibold self-start sm:self-center">Pending</span>
                }
              </div>
            }
          </div>
        </div>
      }

      <!-- Friends List -->
      <div class="sg-card p-5 sm:p-6 space-y-3">
        <div class="flex items-center justify-between">
          <h2 class="font-bold text-slate-900">Your Friends ({{ friends().length }})</h2>
        </div>
        @if (loading()) {
          <div class="py-8 text-center text-sm text-slate-500">Loading friends...</div>
        } @else if (friends().length === 0) {
          <div class="py-10 text-center text-sm text-slate-500">No friends added yet. Search above to connect!</div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (f of friends(); track f.userId) {
              <div class="py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                <div class="flex items-center gap-3 min-w-0">
                  <span [class]="'w-10 h-10 rounded-full text-xs font-bold flex items-center justify-center ring-1 shrink-0 ' + avatarColor(f.displayName)">
                    {{ initials(f.displayName) }}
                  </span>
                  <div class="min-w-0">
                    <a [routerLink]="['/friends', f.userId]" class="text-sm font-semibold text-slate-900 hover:text-emerald-600 truncate block">
                      {{ f.displayName }}
                    </a>
                    <div class="text-xs text-slate-500 truncate">{{ f.email }}</div>
                  </div>
                </div>
                <div class="flex flex-wrap items-center gap-2 shrink-0">
                  <a [routerLink]="['/friends', f.userId]" class="sg-btn-secondary py-1.5 px-3 text-xs">
                    View Balance
                  </a>
                  <a [routerLink]="['/expenses/new']" [queryParams]="{ friendId: f.userId }"
                    class="px-3 py-1.5 rounded-xl bg-emerald-50 text-emerald-700 text-xs font-semibold hover:bg-emerald-100 transition">
                    + Expense
                  </a>
                  @if (confirmRemoveId() === f.userId) {
                    <button type="button" (click)="removeFriend(f.userId)"
                      class="px-2.5 py-1.5 rounded-xl bg-rose-600 text-white text-xs font-semibold">Confirm</button>
                    <button type="button" (click)="confirmRemoveId.set(null)" class="text-xs text-slate-500 px-1">Cancel</button>
                  } @else {
                    <button type="button" (click)="confirmRemoveId.set(f.userId)"
                      class="px-2.5 py-1.5 rounded-xl text-xs font-medium text-rose-600 hover:bg-rose-50 transition">Remove</button>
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
export class FriendsPageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly loading = signal(true);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly requests = signal<FriendRequest[]>([]);
  protected readonly searchResults = signal<UserSummary[]>([]);
  protected readonly confirmRemoveId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected searchQuery = '';

  avatarColor(seed: string): string {
    return avatarColorClass(seed);
  }

  initials(name: string): string {
    return getInitials(name);
  }

  ngOnInit(): void {
    this.loadAll();
  }

  loadAll(): void {
    this.loading.set(true);
    this.api.listFriends().subscribe({
      next: (f) => {
        this.friends.set(f);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(extractErrorMessage(err));
        this.loading.set(false);
      },
    });
    this.api.listFriendRequests().subscribe({ next: (r) => this.requests.set(r) });
  }

  searchUsers(): void {
    if (this.searchQuery.trim().length < 2) return;
    this.error.set(null);
    this.api.searchUsers(this.searchQuery.trim()).subscribe({
      next: (res) => this.searchResults.set(res),
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  sendRequest(targetUserId: string): void {
    this.error.set(null);
    this.api.sendFriendRequest(targetUserId).subscribe({
      next: () => {
        this.toast.success('Friend request sent.');
        this.searchResults.update((list) => list.filter((u) => u.id !== targetUserId));
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  accept(requestId: string): void {
    this.api.acceptFriendRequest(requestId).subscribe({
      next: () => {
        this.toast.success('Friend request accepted.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  reject(requestId: string): void {
    this.api.rejectFriendRequest(requestId).subscribe({
      next: () => {
        this.toast.info('Friend request declined.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  removeFriend(userId: string): void {
    this.api.removeFriend(userId).subscribe({
      next: () => {
        this.confirmRemoveId.set(null);
        this.toast.info('Friend removed. Historical records are preserved.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
