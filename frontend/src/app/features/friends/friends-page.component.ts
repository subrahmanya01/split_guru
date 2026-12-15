import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Friend, FriendRequest, UserSummary } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-friends-page',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-6">
      <div>
        <h1 class="text-2xl font-bold text-slate-900">Friends</h1>
        <p class="text-sm text-slate-500">Find registered users, manage friend requests, and view shared balances.</p>
      </div>

      @if (notice()) {
        <div class="p-3 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{{ notice() }}</div>
      }
      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      <!-- Find users -->
      <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
        <h2 class="font-semibold text-slate-900">Add a Friend</h2>
        <div class="flex gap-2">
          <input
            type="text"
            [(ngModel)]="searchQuery"
            (keyup.enter)="searchUsers()"
            placeholder="Search by email or display name..."
            class="flex-1 px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm"
          />
          <button
            type="button"
            (click)="searchUsers()"
            class="px-4 py-2 rounded-xl bg-emerald-600 hover:bg-emerald-700 text-white text-sm font-semibold"
          >
            Search
          </button>
        </div>

        @if (searchResults().length > 0) {
          <div class="divide-y divide-slate-100 border-t border-slate-100 pt-2">
            @for (u of searchResults(); track u.id) {
              <div class="py-2.5 flex items-center justify-between">
                <div>
                  <div class="text-sm font-semibold text-slate-900">{{ u.displayName }}</div>
                  <div class="text-xs text-slate-500">{{ u.email }}</div>
                </div>
                <button
                  type="button"
                  (click)="sendRequest(u.id)"
                  class="px-3 py-1.5 rounded-lg bg-emerald-50 text-emerald-700 hover:bg-emerald-100 text-xs font-semibold"
                >
                  Send Request
                </button>
              </div>
            }
          </div>
        }
      </div>

      <!-- Pending Requests -->
      @if (requests().length > 0) {
        <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
          <h2 class="font-semibold text-slate-900">Pending Friend Requests ({{ requests().length }})</h2>
          <div class="divide-y divide-slate-100">
            @for (req of requests(); track req.requestId) {
              <div class="py-3 flex items-center justify-between gap-3">
                <div>
                  <div class="text-sm font-semibold text-slate-900">{{ req.displayName }}</div>
                  <div class="text-xs text-slate-500">{{ req.email }} · {{ req.direction === 'Incoming' ? 'Incoming request' : 'Sent by you' }}</div>
                </div>
                @if (req.direction === 'Incoming') {
                  <div class="flex gap-2">
                    <button type="button" (click)="accept(req.requestId)"
                      class="px-3 py-1.5 rounded-lg bg-emerald-600 text-white text-xs font-semibold hover:bg-emerald-700">Accept</button>
                    <button type="button" (click)="reject(req.requestId)"
                      class="px-3 py-1.5 rounded-lg border border-slate-200 text-slate-600 text-xs font-medium hover:bg-slate-50">Reject</button>
                  </div>
                } @else {
                  <span class="text-xs px-2.5 py-1 rounded-full bg-amber-50 text-amber-700 font-medium">Pending</span>
                }
              </div>
            }
          </div>
        </div>
      }

      <!-- Friends List -->
      <div class="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
        <h2 class="font-semibold text-slate-900">Your Friends ({{ friends().length }})</h2>
        @if (loading()) {
          <div class="py-6 text-center text-sm text-slate-500">Loading friends...</div>
        } @else if (friends().length === 0) {
          <div class="py-8 text-center text-sm text-slate-500">No friends added yet. Search above to connect!</div>
        } @else {
          <div class="divide-y divide-slate-100">
            @for (f of friends(); track f.userId) {
              <div class="py-3 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                <div>
                  <a [routerLink]="['/friends', f.userId]" class="text-sm font-semibold text-slate-900 hover:text-emerald-600">
                    {{ f.displayName }}
                  </a>
                  <div class="text-xs text-slate-500">{{ f.email }}</div>
                </div>
                <div class="flex items-center gap-2">
                  <a [routerLink]="['/friends', f.userId]"
                    class="px-3 py-1.5 rounded-lg border border-slate-200 text-xs font-medium text-slate-700 hover:bg-slate-50">
                    View Balance
                  </a>
                  <a [routerLink]="['/expenses/new']" [queryParams]="{ friendId: f.userId }"
                    class="px-3 py-1.5 rounded-lg bg-emerald-50 text-emerald-700 text-xs font-semibold hover:bg-emerald-100">
                    + Expense
                  </a>
                  @if (confirmRemoveId() === f.userId) {
                    <button type="button" (click)="removeFriend(f.userId)"
                      class="px-2.5 py-1.5 rounded-lg bg-rose-600 text-white text-xs font-semibold">Confirm</button>
                    <button type="button" (click)="confirmRemoveId.set(null)" class="text-xs text-slate-500">Cancel</button>
                  } @else {
                    <button type="button" (click)="confirmRemoveId.set(f.userId)"
                      class="px-2.5 py-1.5 rounded-lg text-xs text-rose-600 hover:bg-rose-50">Remove</button>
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

  protected readonly loading = signal(true);
  protected readonly friends = signal<Friend[]>([]);
  protected readonly requests = signal<FriendRequest[]>([]);
  protected readonly searchResults = signal<UserSummary[]>([]);
  protected readonly confirmRemoveId = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected searchQuery = '';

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
    this.notice.set(null);
    this.api.sendFriendRequest(targetUserId).subscribe({
      next: () => {
        this.notice.set('Friend request sent.');
        this.searchResults.update((list) => list.filter((u) => u.id !== targetUserId));
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  accept(requestId: string): void {
    this.api.acceptFriendRequest(requestId).subscribe({
      next: () => {
        this.notice.set('Friend request accepted.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  reject(requestId: string): void {
    this.api.rejectFriendRequest(requestId).subscribe({
      next: () => {
        this.notice.set('Friend request rejected.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  removeFriend(userId: string): void {
    this.api.removeFriend(userId).subscribe({
      next: () => {
        this.confirmRemoveId.set(null);
        this.notice.set('Friend removed. Historical records are preserved.');
        this.loadAll();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
