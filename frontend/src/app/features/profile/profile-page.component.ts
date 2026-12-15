import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { SUPPORTED_CURRENCIES, extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-profile-page',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="max-w-2xl space-y-6">
      <div>
        <h1 class="text-2xl font-bold text-slate-900">Profile & Settings</h1>
        <p class="text-sm text-slate-500">Manage your personal details, currency preferences, and account security.</p>
      </div>

      @if (notice()) {
        <div class="p-3 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{{ notice() }}</div>
      }
      @if (error()) {
        <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
      }

      <!-- Profile form -->
      <div class="bg-white rounded-2xl border border-slate-200 p-6 space-y-4">
        <h2 class="font-semibold text-slate-900">Personal Details</h2>
        <form [formGroup]="profileForm" (ngSubmit)="saveProfile()" class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="sm:col-span-2">
            <label class="block text-sm font-medium text-slate-700 mb-1">Email</label>
            <input type="email" [value]="auth.currentUser()?.email || ''" disabled
              class="w-full px-3.5 py-2 rounded-xl border border-slate-200 bg-slate-50 text-slate-500 text-sm" />
          </div>

          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">Display name</label>
            <input type="text" formControlName="displayName"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>

          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">Phone number</label>
            <input type="tel" formControlName="phoneNumber"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>

          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">Preferred currency</label>
            <select formControlName="preferredCurrency"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 bg-white text-sm">
              @for (c of currencies; track c) {
                <option [value]="c">{{ c }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">Locale</label>
            <input type="text" formControlName="locale"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>

          <div class="sm:col-span-2">
            <label class="block text-sm font-medium text-slate-700 mb-1">Timezone</label>
            <input type="text" formControlName="timezone"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>

          <div class="sm:col-span-2">
            <button type="submit" [disabled]="profileForm.invalid || saving()"
              class="px-5 py-2.5 rounded-xl bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white text-sm font-semibold">
              {{ saving() ? 'Saving...' : 'Save profile' }}
            </button>
          </div>
        </form>
      </div>

      <!-- Change password -->
      <div class="bg-white rounded-2xl border border-slate-200 p-6 space-y-4">
        <h2 class="font-semibold text-slate-900">Change Password</h2>
        <form [formGroup]="passwordForm" (ngSubmit)="changePassword()" class="space-y-4">
          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">Current password</label>
            <input type="password" formControlName="currentPassword"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>
          <div>
            <label class="block text-sm font-medium text-slate-700 mb-1">New password (min 8 chars)</label>
            <input type="password" formControlName="newPassword"
              class="w-full px-3.5 py-2 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
          </div>
          <button type="submit" [disabled]="passwordForm.invalid || changingPwd()"
            class="px-5 py-2.5 rounded-xl bg-slate-900 hover:bg-slate-800 disabled:opacity-50 text-white text-sm font-semibold">
            {{ changingPwd() ? 'Updating...' : 'Update password' }}
          </button>
        </form>
      </div>

      <!-- Deactivate account -->
      <div class="bg-white rounded-2xl border border-rose-200 p-6 space-y-3">
        <h2 class="font-semibold text-rose-700">Danger Zone</h2>
        <p class="text-sm text-slate-600">Deactivating your account signs you out and prevents future logins while preserving historical ledger records.</p>
        @if (!confirmDeactivate()) {
          <button type="button" (click)="confirmDeactivate.set(true)"
            class="px-4 py-2 rounded-xl border border-rose-300 text-rose-700 text-sm font-semibold hover:bg-rose-50">
            Deactivate account
          </button>
        } @else {
          <div class="flex items-center gap-3">
            <button type="button" (click)="deactivate()"
              class="px-4 py-2 rounded-xl bg-rose-600 text-white text-sm font-semibold hover:bg-rose-700">
              Confirm deactivation
            </button>
            <button type="button" (click)="confirmDeactivate.set(false)" class="text-sm text-slate-600 hover:underline">Cancel</button>
          </div>
        }
      </div>
    </div>
  `,
})
export class ProfilePageComponent implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly fb = inject(FormBuilder);

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly saving = signal(false);
  protected readonly changingPwd = signal(false);
  protected readonly confirmDeactivate = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly profileForm = this.fb.nonNullable.group({
    displayName: ['', [Validators.required, Validators.minLength(2)]],
    phoneNumber: [''],
    preferredCurrency: ['INR', [Validators.required]],
    locale: ['en-IN', [Validators.required]],
    timezone: ['Asia/Kolkata', [Validators.required]],
  });

  protected readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: ['', [Validators.required]],
    newPassword: ['', [Validators.required, Validators.minLength(8)]],
  });

  ngOnInit(): void {
    this.auth.loadMe().subscribe({
      next: (u) => {
        this.profileForm.patchValue({
          displayName: u.displayName,
          phoneNumber: u.phoneNumber || '',
          preferredCurrency: u.preferredCurrency,
          locale: u.locale,
          timezone: u.timezone,
        });
      },
    });
  }

  saveProfile(): void {
    if (this.profileForm.invalid) return;
    this.saving.set(true);
    this.error.set(null);
    this.notice.set(null);
    const val = this.profileForm.getRawValue();
    this.auth
      .updateMe({
        displayName: val.displayName,
        phoneNumber: val.phoneNumber || null,
        profileImageUrl: this.auth.currentUser()?.profileImageUrl ?? null,
        preferredCurrency: val.preferredCurrency,
        locale: val.locale,
        timezone: val.timezone,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.notice.set('Profile updated.');
        },
        error: (err) => {
          this.saving.set(false);
          this.error.set(extractErrorMessage(err));
        },
      });
  }

  changePassword(): void {
    if (this.passwordForm.invalid) return;
    this.changingPwd.set(true);
    this.error.set(null);
    this.notice.set(null);
    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).subscribe({
      next: () => {
        this.changingPwd.set(false);
        this.passwordForm.reset();
        this.notice.set('Password changed successfully.');
      },
      error: (err) => {
        this.changingPwd.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }

  deactivate(): void {
    this.auth.deactivateAccount().subscribe({
      error: (err) => this.error.set(extractErrorMessage(err)),
    });
  }
}
