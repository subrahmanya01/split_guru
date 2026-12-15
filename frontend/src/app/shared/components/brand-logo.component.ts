import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-brand-logo',
  standalone: true,
  template: `
    <div class="inline-flex items-center gap-3 select-none">
      <svg
        [attr.width]="size"
        [attr.height]="size"
        viewBox="0 0 64 64"
        fill="none"
        class="shrink-0 drop-shadow-sm"
        aria-hidden="true"
      >
        <defs>
          <linearGradient id="sgLogoGrad" x1="6" y1="6" x2="58" y2="58" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#10B981" />
            <stop offset="100%" stop-color="#047857" />
          </linearGradient>
        </defs>
        <rect x="4" y="4" width="56" height="56" rx="16" fill="url(#sgLogoGrad)" />
        <path
          d="M29.5 16C20.94 16 14 22.94 14 31.5C14 38.85 19.12 45 26 46.6V38.1C23.06 36.84 21 33.92 21 30.5C21 25.8 24.8 22 29.5 22V16Z"
          fill="#FFFFFF"
        />
        <path
          d="M34.5 48C43.06 48 50 41.06 50 32.5C50 25.15 44.88 19 38 17.4V25.9C40.94 27.16 43 30.08 43 33.5C43 38.2 39.2 42 34.5 42V48Z"
          fill="#A7F3D0"
        />
        <rect
          x="30.25"
          y="14"
          width="3.5"
          height="36"
          rx="1.75"
          transform="rotate(14 32 32)"
          fill="#FFFFFF"
          opacity="0.95"
        />
      </svg>

      <div class="leading-tight">
        <div
          class="font-display font-extrabold tracking-tight"
          [class.text-white]="theme === 'dark'"
          [class.text-slate-900]="theme === 'light'"
          [class.dark:text-white]="theme === 'auto'"
          [class.text-slate-900]="theme === 'auto' || theme === 'light'"
          [class.text-lg]="size >= 38"
          [class.text-base]="size < 38"
        >
          Split<span [class.text-emerald-400]="theme === 'dark'" [class.text-emerald-600]="theme !== 'dark'" [class.dark:text-emerald-400]="theme === 'auto'">Guru</span>
        </div>
        @if (subtitle) {
          <div
            class="text-[11px] font-medium tracking-wide"
            [class.text-slate-400]="theme === 'dark'"
            [class.text-slate-500]="theme !== 'dark'"
          >
            {{ subtitle }}
          </div>
        }
      </div>
    </div>
  `,
})
export class BrandLogoComponent {
  @Input() size = 38;
  @Input() theme: 'light' | 'dark' | 'auto' = 'light';
  @Input() subtitle = '';
}
