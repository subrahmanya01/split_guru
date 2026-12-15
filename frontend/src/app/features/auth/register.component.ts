import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { SUPPORTED_CURRENCIES, extractErrorMessage } from '../../core/utils/formatters';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-gradient-to-br from-emerald-50 via-white to-slate-100 p-4">
      <div class="w-full max-w-lg bg-white rounded-2xl shadow-lg border border-slate-200 p-8 space-y-6">
        <div class="text-center space-y-2">
          <div class="w-12 h-12 rounded-2xl bg-emerald-600 text-white font-extrabold text-lg flex items-center justify-center mx-auto shadow">SG</div>
          <h1 class="text-2xl font-bold text-slate-900">Create your SplitGuru account</h1>
          <p class="text-sm text-slate-500">Split group trips, rent, and everyday bills effortlessly.</p>
        </div>

        @if (error()) {
          <div class="p-3 rounded-xl bg-rose-50 border border-rose-200 text-rose-700 text-sm">{{ error() }}</div>
        }

        <form [formGroup]="form" (ngSubmit)="submit()" class="space-y-4">
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div class="sm:col-span-2">
              <label class="block text-sm font-medium text-slate-700 mb-1">Display name</label>
              <input type="text" formControlName="displayName" placeholder="Aarav Sharma"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>

            <div class="sm:col-span-2">
              <label class="block text-sm font-medium text-slate-700 mb-1">Email address</label>
              <input type="email" formControlName="email" placeholder="aarav@example.com"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>

            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Password (min 8 chars)</label>
              <input type="password" formControlName="password" placeholder="••••••••"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>

            <div>
              <label class="block text-sm font-medium text-slate-700 mb-1">Preferred currency</label>
              <select formControlName="preferredCurrency"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm bg-white">
                @for (c of currencies; track c) {
                  <option [value]="c">{{ c }}</option>
                }
              </select>
            </div>

            <div class="sm:col-span-2">
              <label class="block text-sm font-medium text-slate-700 mb-1">Phone number (optional)</label>
              <input type="tel" formControlName="phoneNumber" placeholder="+91 98765 43210"
                class="w-full px-3.5 py-2.5 rounded-xl border border-slate-300 focus:border-emerald-500 outline-none text-sm" />
            </div>
          </div>

          <button
            type="submit"
            [disabled]="form.invalid || loading()"
            class="w-full py-2.5 px-4 rounded-xl bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white font-semibold text-sm transition shadow-sm"
          >
            {{ loading() ? 'Creating account...' : 'Create account' }}
          </button>
        </form>

        <p class="text-center text-sm text-slate-600">
          Already have an account?
          <a routerLink="/login" class="font-semibold text-emerald-600 hover:underline">Sign in</a>
        </p>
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
