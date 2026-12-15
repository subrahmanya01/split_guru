import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminUser, AuditEvent } from '../../core/models/api.models';
import { ApiService } from '../../core/services/api.service';
import { ToastService } from '../../core/services/toast.service';
import { extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-admin-page',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="space-y-6">
      <div>
        <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">System Administration</h1>
        <p class="text-sm text-slate-500 mt-0.5">Search user accounts, manage suspensions, and inspect system audit events.</p>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <div class="sg-card p-6 space-y-4">
        <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <h2 class="font-bold text-slate-900">Users</h2>
          <div class="flex gap-2">
            <input type="text" [(ngModel)]="userQuery" (keyup.enter)="loadUsers()" placeholder="Filter users..." class="sg-input py-2 w-56" />
            <button type="button" (click)="loadUsers()" class="px-4 py-2 rounded-xl bg-slate-900 text-white text-xs font-semibold">Search</button>
          </div>
        </div>

        <div class="divide-y divide-slate-100">
          @for (u of users(); track u.id) {
            <div class="py-3.5 flex items-center justify-between gap-3 text-sm">
              <div>
                <div class="font-semibold text-slate-900">{{ u.displayName }} <span class="text-xs font-normal text-slate-500">({{ u.role }})</span></div>
                <div class="text-xs text-slate-500">
                  {{ u.email }} ·
                  <span [class.text-rose-600]="u.isSuspended" [class.text-emerald-600]="!u.isSuspended && u.isActive">
                    {{ u.isSuspended ? 'Suspended' : u.isActive ? 'Active' : 'Inactive' }}
                  </span>
                </div>
              </div>
              <button type="button" (click)="toggleSuspend(u)"
                class="px-3.5 py-1.5 rounded-xl text-xs font-semibold border transition"
                [class.border-rose-200]="!u.isSuspended" [class.text-rose-600]="!u.isSuspended" [class.hover:bg-rose-50]="!u.isSuspended"
                [class.border-emerald-200]="u.isSuspended" [class.text-emerald-700]="u.isSuspended" [class.hover:bg-emerald-50]="u.isSuspended">
                {{ u.isSuspended ? 'Reactivate' : 'Suspend' }}
              </button>
            </div>
          }
        </div>
      </div>

      <div class="sg-card p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Recent Audit Events</h2>
        <div class="space-y-3">
          @for (ev of auditEvents(); track ev.id) {
            <div class="flex gap-3 text-sm">
              <span class="w-2 h-2 rounded-full bg-slate-400 mt-2 shrink-0"></span>
              <div>
                <div class="font-semibold text-slate-900">[{{ ev.aggregateType }}] {{ ev.summary }}</div>
                <div class="text-xs text-slate-500 mt-0.5">{{ ev.action }} · by {{ ev.actorName }} · {{ ev.createdAt }}</div>
              </div>
            </div>
          }
        </div>
      </div>
    </div>
  `,
})
export class AdminPageComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly users = signal<AdminUser[]>([]);
  protected readonly auditEvents = signal<AuditEvent[]>([]);
  protected readonly error = signal<string | null>(null);
  protected userQuery = '';

  ngOnInit(): void {
    this.loadUsers();
    this.loadAudit();
  }

  loadUsers(): void {
    this.api.adminListUsers(this.userQuery || undefined).subscribe({
      next: (res) => this.users.set(res.items),
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  loadAudit(): void {
    this.api.adminListAuditEvents().subscribe({
      next: (res) => this.auditEvents.set(res.items),
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }

  toggleSuspend(user: AdminUser): void {
    this.api.adminSetSuspension(user.id, !user.isSuspended, 'Admin action').subscribe({
      next: () => {
        this.toast.info(user.isSuspended ? 'User reactivated.' : 'User suspended.');
        this.loadUsers();
        this.loadAudit();
      },
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
