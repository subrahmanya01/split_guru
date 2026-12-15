import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { ToastService } from '../../core/services/toast.service';
import { SUPPORTED_CURRENCIES, extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-profile-page',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="max-w-2xl space-y-6">
      <div>
        <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Profile &amp; Settings</h1>
        <p class="text-sm text-slate-500 mt-0.5">Manage your personal details, appearance, currency preferences, and security.</p>
      </div>

      @if (error()) {
        <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
      }

      <!-- Appearance -->
      <div class="sg-card p-6 flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h2 class="font-bold text-slate-900">Appearance</h2>
          <p class="text-xs text-slate-500 mt-0.5">Switch between light and dark theme across the app.</p>
        </div>
        <div class="inline-flex bg-slate-100 p-1 rounded-xl gap-1 self-start sm:self-center">
          <button type="button" (click)="theme.setTheme('light')"
            class="px-4 py-2 rounded-lg text-xs font-bold transition"
            [class.bg-white]="theme.theme() === 'light'" [class.text-slate-900]="theme.theme() === 'light'" [class.shadow-xs]="theme.theme() === 'light'"
            [class.text-slate-500]="theme.theme() !== 'light'">
            ☀️ Light
          </button>
          <button type="button" (click)="theme.setTheme('dark')"
            class="px-4 py-2 rounded-lg text-xs font-bold transition"
            [class.bg-emerald-600]="theme.theme() === 'dark'" [class.text-white]="theme.theme() === 'dark'" [class.shadow-xs]="theme.theme() === 'dark'"
            [class.text-slate-500]="theme.theme() !== 'dark'">
            🌙 Dark
          </button>
        </div>
      </div>

      <!-- Profile form -->
      <div class="sg-card p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Personal Details</h2>
        <form [formGroup]="profileForm" (ngSubmit)="saveProfile()" class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="sm:col-span-2">
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Email</label>
            <input type="email" [value]="auth.currentUser()?.email || ''" disabled
              class="w-full px-3.5 py-2.5 rounded-xl border border-slate-200 bg-slate-50 text-slate-500 text-sm" />
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Display name</label>
            <input type="text" formControlName="displayName" class="sg-input" />
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Phone number</label>
            <input type="tel" formControlName="phoneNumber" class="sg-input" />
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Preferred currency</label>
            <select formControlName="preferredCurrency" class="sg-input">
              @for (c of currencies; track c) {
                <option [value]="c">{{ c }}</option>
              }
            </select>
          </div>

          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Locale</label>
            <input type="text" formControlName="locale" class="sg-input" />
          </div>

          <div class="sm:col-span-2">
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Timezone</label>
            <input type="text" formControlName="timezone" class="sg-input" />
          </div>

          <div class="sm:col-span-2 pt-1">
            <button type="submit" [disabled]="profileForm.invalid || saving()" class="sg-btn-primary">
              {{ saving() ? 'Saving...' : 'Save profile' }}
            </button>
          </div>
        </form>
      </div>

      <!-- Change password -->
      <div class="sg-card p-6 space-y-4">
        <h2 class="font-bold text-slate-900">Change Password</h2>
        <form [formGroup]="passwordForm" (ngSubmit)="changePassword()" class="space-y-4">
          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Current password</label>
            <input type="password" formControlName="currentPassword" class="sg-input" />
          </div>
          <div>
            <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">New password (8+ chars)</label>
            <input type="password" formControlName="newPassword" class="sg-input" />
          </div>
          <button type="submit" [disabled]="passwordForm.invalid || changingPwd()"
            class="px-5 py-2.5 rounded-xl bg-slate-900 hover:bg-slate-800 disabled:opacity-50 text-white text-sm font-semibold transition">
            {{ changingPwd() ? 'Updating...' : 'Update password' }}
          </button>
        </form>
      </div>

      <!-- Deactivate account -->
      <div class="bg-white rounded-2xl border border-rose-200 p-6 space-y-3">
        <h2 class="font-bold text-rose-700">Danger Zone</h2>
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
            <button type="button" (click)="confirmDeactivate.set(false)" class="sg-btn-secondary py-2">Cancel</button>
          </div>
        }
      </div>
    </div>
  `,
})
export class ProfilePageComponent implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  private readonly fb = inject(FormBuilder);
  private readonly toast = inject(ToastService);

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly saving = signal(false);
  protected readonly changingPwd = signal(false);
  protected readonly confirmDeactivate = signal(false);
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
          this.toast.success('Profile updated.');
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
    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).subscribe({
      next: () => {
        this.changingPwd.set(false);
        this.passwordForm.reset();
        this.toast.success('Password changed successfully.');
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
