import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { SUPPORTED_CURRENCIES, extractErrorMessage } from '../../core/utils/formatters';
import { BrandLogoComponent } from '../../shared/components/brand-logo.component';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, BrandLogoComponent],
  template: `
    <div class="min-h-screen grid lg:grid-cols-2 bg-white">
      <div class="hidden lg:flex flex-col justify-between bg-[#0B1614] text-white p-12 relative overflow-hidden">
        <div class="absolute -top-24 -right-24 w-96 h-96 rounded-full bg-emerald-500/15 blur-3xl"></div>
        <div class="relative">
          <app-brand-logo [size]="42" theme="dark" />
        </div>

        <div class="relative space-y-5 max-w-md">
          <h2 class="font-display text-4xl font-extrabold leading-tight">Everything you need to stay square with friends.</h2>
          <ul class="space-y-3 text-sm text-slate-300">
            <li class="flex items-center gap-2.5">
              <span class="w-5 h-5 rounded-full bg-emerald-500/20 text-emerald-300 flex items-center justify-center text-xs">✓</span>
              <span>Equal, exact, percentage, and ratio-based splitting</span>
            </li>
            <li class="flex items-center gap-2.5">
              <span class="w-5 h-5 rounded-full bg-emerald-500/20 text-emerald-300 flex items-center justify-center text-xs">✓</span>
              <span>Multi-payer support and simplified group debts</span>
            </li>
            <li class="flex items-center gap-2.5">
              <span class="w-5 h-5 rounded-full bg-emerald-500/20 text-emerald-300 flex items-center justify-center text-xs">✓</span>
              <span>Full &amp; partial settlements with recipient confirmation</span>
            </li>
            <li class="flex items-center gap-2.5">
              <span class="w-5 h-5 rounded-full bg-emerald-500/20 text-emerald-300 flex items-center justify-center text-xs">✓</span>
              <span>Monthly reports and CSV transaction exports</span>
            </li>
          </ul>
        </div>

        <div class="relative text-xs text-slate-400">Free for personal groups, flatmates, trips, and couples.</div>
      </div>

      <div class="flex items-center justify-center p-6 sm:p-10 bg-[#F6F8FA] dark:bg-[#070D0C]">
        <div class="w-full max-w-lg space-y-6">
          <div class="lg:hidden flex justify-center">
            <app-brand-logo [size]="40" theme="auto" />
          </div>

          <div class="space-y-1 text-center lg:text-left">
            <h1 class="text-2xl sm:text-3xl font-extrabold text-slate-900">Create your account</h1>
            <p class="text-sm text-slate-500">Get started in under a minute.</p>
          </div>

          <div class="sg-card p-6 sm:p-8 space-y-5">
            @if (error()) {
              <div class="p-3.5 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm font-medium">{{ error() }}</div>
            }

            <form [formGroup]="form" (ngSubmit)="submit()" class="space-y-4">
              <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div class="sm:col-span-2">
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Display name</label>
                  <input type="text" formControlName="displayName" placeholder="Aarav Sharma" class="sg-input" />
                </div>

                <div class="sm:col-span-2">
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Email address</label>
                  <input type="email" formControlName="email" autocomplete="email" placeholder="aarav@example.com" class="sg-input" />
                </div>

                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Password (8+ chars)</label>
                  <input type="password" formControlName="password" autocomplete="new-password" placeholder="••••••••" class="sg-input" />
                </div>

                <div>
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Default currency</label>
                  <select formControlName="preferredCurrency" class="sg-input">
                    @for (c of currencies; track c) {
                      <option [value]="c">{{ c }}</option>
                    }
                  </select>
                </div>

                <div class="sm:col-span-2">
                  <label class="block text-xs font-semibold uppercase tracking-wider text-slate-500 mb-1.5">Phone number (optional)</label>
                  <input type="tel" formControlName="phoneNumber" placeholder="+91 98765 43210" class="sg-input" />
                </div>
              </div>

              <button type="submit" [disabled]="form.invalid || loading()" class="sg-btn-primary w-full py-3">
                {{ loading() ? 'Creating account...' : 'Create account' }}
              </button>
            </form>
          </div>

          <p class="text-center text-sm text-slate-600">
            Already have an account?
            <a routerLink="/login" class="font-semibold text-emerald-600 hover:underline">Sign in</a>
          </p>
        </div>
      </div>
    </div>
  `,
})
export class RegisterComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly currencies = SUPPORTED_CURRENCIES;
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    displayName: ['', [Validators.required, Validators.minLength(2)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    preferredCurrency: ['INR', [Validators.required]],
    phoneNumber: [''],
  });

  submit(): void {
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);

    const val = this.form.getRawValue();
    this.auth
      .register({
        displayName: val.displayName,
        email: val.email,
        password: val.password,
        preferredCurrency: val.preferredCurrency,
        phoneNumber: val.phoneNumber || null,
      })
      .subscribe({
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
