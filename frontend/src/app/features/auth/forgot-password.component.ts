import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { BrandLogoComponent } from '../../shared/components/brand-logo.component';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, BrandLogoComponent],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-[#F6F8FA] p-4">
      <div class="w-full max-w-md space-y-6">
        <div class="text-center space-y-3">
          <div class="flex justify-center">
            <app-brand-logo [size]="42" theme="light" />
          </div>
          <h1 class="text-2xl font-extrabold text-slate-900">Reset your password</h1>
          <p class="text-sm text-slate-500">Request a reset token and choose a new password.</p>
        </div>

        <div class="sg-card p-7 space-y-5">
          @if (error()) {
            <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
          }
          @if (message()) {
            <div class="p-3.5 rounded-xl bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm space-y-2">
              <div class="font-medium">{{ message() }}</div>
              @if (tokenPreview()) {
                <div class="text-xs font-mono break-all bg-white p-2.5 rounded-lg border border-emerald-200 text-slate-800">
                  Reset token: {{ tokenPreview() }}
                </div>
              }
            </div>
          }

          @if (!stepReset()) {
            <form [formGroup]="requestForm" (ngSubmit)="requestReset()" class="space-y-4">
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Account email</label>
                <input type="email" formControlName="email" placeholder="you@example.com" class="sg-input" />
              </div>
              <button type="submit" [disabled]="requestForm.invalid || loading()" class="sg-btn-primary w-full py-3">
                {{ loading() ? 'Generating...' : 'Send reset token' }}
              </button>
            </form>
          } @else {
            <form [formGroup]="resetForm" (ngSubmit)="completeReset()" class="space-y-4">
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Reset token</label>
                <input type="text" formControlName="token" class="sg-input font-mono" />
              </div>
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">New password (8+ chars)</label>
                <input type="password" formControlName="newPassword" class="sg-input" />
              </div>
              <button type="submit" [disabled]="resetForm.invalid || loading()" class="sg-btn-primary w-full py-3">
                {{ loading() ? 'Resetting...' : 'Reset password' }}
              </button>
            </form>
          }

          <div class="flex justify-between items-center pt-2 border-t border-slate-100 text-xs text-slate-600">
            <a routerLink="/login" class="text-emerald-600 font-semibold hover:underline">← Back to sign in</a>
            <button type="button" (click)="stepReset.set(!stepReset())" class="font-medium hover:text-slate-900 hover:underline">
              {{ stepReset() ? 'Request another token' : 'Already have a token?' }}
            </button>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class ForgotPasswordComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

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
        this.toast.success('Password reset complete. Sign in with your new password.');
        void this.router.navigate(['/login']);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
