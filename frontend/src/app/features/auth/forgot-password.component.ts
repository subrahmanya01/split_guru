import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-gradient-to-br from-emerald-50 via-white to-slate-100 p-4">
      <div class="w-full max-w-md bg-white rounded-2xl shadow-lg border border-slate-200 p-8 space-y-6">
        <div class="text-center space-y-1">
          <h1 class="text-2xl font-bold text-slate-900">Reset your password</h1>
          <p class="text-sm text-slate-500">Request a reset token and choose a new password.</p>
        </div>

        @if (error()) {
          <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
        }
        @if (message()) {
          <div class="p-3 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm space-y-1">
            <div>{{ message() }}</div>
            @if (tokenPreview()) {
              <div class="text-xs font-mono break-all bg-white p-2 rounded border border-emerald-200">
                Dev reset token: {{ tokenPreview() }}
              </div>
            }
          </div>
        }

        @if (!stepReset()) {
          <form [formGroup]="requestForm" (ngSubmit)="requestReset()" class="space-y-4">
            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Account email</label>
              <input type="email" formControlName="email" placeholder="you@example.com"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>
            <button type="submit" [disabled]="requestForm.invalid || loading()"
              class="w-full py-2.5 px-4 rounded-xl bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white font-semibold text-sm">
              {{ loading() ? 'Generating...' : 'Send reset token' }}
            </button>
          </form>
        } @else {
          <form [formGroup]="resetForm" (ngSubmit)="completeReset()" class="space-y-4">
            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Reset token</label>
              <input type="text" formControlName="token"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm font-mono" />
            </div>
            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">New password (min 8 chars)</label>
              <input type="password" formControlName="newPassword"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>
            <button type="submit" [disabled]="resetForm.invalid || loading()"
              class="w-full py-2.5 px-4 rounded-xl bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white font-semibold text-sm">
              {{ loading() ? 'Resetting...' : 'Reset password' }}
            </button>
          </form>
        }

        <div class="flex justify-between text-xs text-slate-600">
          <a routerLink="/login" class="text-emerald-600 font-semibold hover:underline">Back to sign in</a>
          <button type="button" (click)="stepReset.set(!stepReset())" class="hover:underline">
            {{ stepReset() ? 'Request another token' : 'Already have a token?' }}
          </button>
        </div>
      </div>
    </div>
  `,
})
export class ForgotPasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly message = signal<string | null>(null);
  protected readonly tokenPreview = signal<string | null>(null);
  protected readonly stepReset = signal(false);

  protected readonly requestForm = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  protected readonly resetForm = this.fb.nonNullable.group({
    token: ['', [Validators.required]],
    newPassword: ['', [Validators.required, Validators.minLength(8)]],
  });

  requestReset(): void {
    if (this.requestForm.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    this.auth.forgotPassword(this.requestForm.getRawValue().email).subscribe({
      next: (res) => {
        this.loading.set(false);
        this.message.set(res.message);
        this.tokenPreview.set(res.resetTokenPreview ?? null);
        if (res.resetTokenPreview) {
          this.resetForm.patchValue({ token: res.resetTokenPreview });
        }
        this.stepReset.set(true);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }

  completeReset(): void {
    if (this.resetForm.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    const { token, newPassword } = this.resetForm.getRawValue();
    this.auth.resetPassword(token, newPassword).subscribe({
      next: () => {
        this.loading.set(false);
        void this.router.navigate(['/login']);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
