import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { extractErrorMessage } from '../../core/utils/formatters';
import { BrandLogoComponent } from '../../shared/components/brand-logo.component';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, BrandLogoComponent],
  template: `
    <div class="min-h-screen grid lg:grid-cols-2 bg-white">
      <!-- Left brand showcase (desktop) -->
      <div class="hidden lg:flex flex-col justify-between bg-[#0B1614] text-white p-12 relative overflow-hidden">
        <div class="absolute -top-24 -right-24 w-96 h-96 rounded-full bg-emerald-500/15 blur-3xl"></div>
        <div class="absolute -bottom-24 -left-24 w-96 h-96 rounded-full bg-teal-400/10 blur-3xl"></div>

        <div class="relative">
          <app-brand-logo [size]="42" theme="dark" />
        </div>

        <div class="relative space-y-6 max-w-md">
          <div class="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-emerald-500/15 border border-emerald-400/25 text-emerald-300 text-xs font-semibold">
            Precision Ledger · Zero Guesswork
          </div>
          <h2 class="font-display text-4xl font-extrabold leading-tight">
            Split shared expenses without awkward math.
          </h2>
          <p class="text-slate-300 text-sm leading-relaxed">
            Track group trips, household bills, and friend IOUs with exact, percentage, or ratio splits, simplified debts, and full audit traceability.
          </p>

          <!-- Illustrative summary card -->
          <div class="bg-white/10 backdrop-blur-md border border-white/15 rounded-2xl p-5 space-y-3">
            <div class="flex items-center justify-between text-xs text-emerald-200">
              <span class="font-semibold">Goa Weekend · Sample Ledger</span>
              <span>INR</span>
            </div>
            <div class="flex items-center justify-between text-sm">
              <span class="text-slate-200">Villa &amp; Dinner (3-way equal)</span>
              <span class="font-bold tabular-nums text-white">₹12,000.00</span>
            </div>
            <div class="pt-2 border-t border-white/10 flex items-center justify-between text-xs">
              <span class="text-slate-300">Your net position</span>
              <span class="font-bold text-emerald-300 tabular-nums">+₹8,000.00 owed to you</span>
            </div>
          </div>
        </div>

        <div class="relative text-xs text-slate-400">
          Built with integer minor-unit accuracy and auditable balance reconciliation.
        </div>
      </div>

      <!-- Right form panel -->
      <div class="flex items-center justify-center p-6 sm:p-10 bg-[#F6F8FA] dark:bg-[#070D0C]">
        <div class="w-full max-w-md space-y-7">
          <div class="lg:hidden flex justify-center">
            <app-brand-logo [size]="40" theme="auto" />
          </div>

          <div class="space-y-1.5 text-center lg:text-left">
            <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Welcome back</h1>
            <p class="text-sm text-slate-500">Sign in to view your groups, balances, and recent expenses.</p>
          </div>

          <div class="sg-card p-6 sm:p-8 space-y-5">
            @if (error()) {
              <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
            }

            <form [formGroup]="form" (ngSubmit)="submit()" class="space-y-4">
              <div>
                <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Email address</label>
                <input
                  type="email"
                  formControlName="email"
                  autocomplete="email"
                  placeholder="you@example.com"
                  class="sg-input"
                />
              </div>

              <div>
                <div class="flex items-center justify-between mb-1.5">
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500">Password</label>
                  <a routerLink="/forgot-password" class="text-xs font-semibold text-emerald-600 hover:text-emerald-700 hover:underline">Forgot password?</a>
                </div>
                <div class="relative">
                  <input
                    [type]="showPassword() ? 'text' : 'password'"
                    formControlName="password"
                    autocomplete="current-password"
                    placeholder="Enter your password"
                    class="sg-input pr-14"
                  />
                  <button
                    type="button"
                    (click)="showPassword.set(!showPassword())"
                    class="absolute right-3 top-2.5 text-xs font-semibold text-slate-400 hover:text-slate-600"
                  >
                    {{ showPassword() ? 'Hide' : 'Show' }}
                  </button>
                </div>
              </div>

              <button
                type="submit"
                [disabled]="form.invalid || loading()"
                class="sg-btn-primary w-full py-3"
              >
                {{ loading() ? 'Signing in...' : 'Sign in' }}
              </button>
            </form>
          </div>

          <p class="text-center text-sm text-slate-600">
            New to SplitGuru?
            <a routerLink="/register" class="font-semibold text-emerald-600 hover:text-emerald-700 hover:underline">Create a free account</a>
          </p>
        </div>
      </div>
    </div>
  `,
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly loading = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  submit(): void {
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);

    this.auth.login(this.form.getRawValue()).subscribe({
      next: () => {
        this.loading.set(false);
        void this.router.navigate(['/dashboard']);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(extractErrorMessage(err));
      },
    });
  }
}
