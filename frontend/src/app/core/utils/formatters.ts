export const SUPPORTED_CURRENCIES = ['INR', 'USD', 'EUR', 'GBP', 'AUD', 'CAD', 'SGD', 'AED', 'JPY'] as const;

export const EXPENSE_CATEGORIES = [
  'Food',
  'Groceries',
  'Rent',
  'Utilities',
  'Travel',
  'Transport',
  'Hotel',
  'Shopping',
  'Entertainment',
  'Healthcare',
  'Education',
  'Other',
] as const;

export const GROUP_CATEGORIES = ['Trip', 'Home', 'Couple', 'Office', 'Friends', 'Other'] as const;

export const PAYMENT_METHODS = ['UPI', 'Cash', 'BankTransfer', 'Other'] as const;

export function getCurrencyScale(currency: string): number {
  return currency?.toUpperCase() === 'JPY' ? 1 : 100;
}

export function toMinorUnits(majorAmount: number, currency: string): number {
  const scale = getCurrencyScale(currency);
  return Math.round(majorAmount * scale);
}

export function fromMinorUnits(minorAmount: number, currency: string): number {
  const scale = getCurrencyScale(currency);
  return minorAmount / scale;
}

export function formatMoney(minorAmount: number, currency = 'INR', showSign = false): string {
  const code = (currency || 'INR').toUpperCase();
  const digits = code === 'JPY' ? 0 : 2;
  const value = fromMinorUnits(Math.abs(minorAmount), code);
  const locale = code === 'INR' ? 'en-IN' : 'en-US';

  const formatted = new Intl.NumberFormat(locale, {
    style: 'currency',
    currency: code,
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
  }).format(value);

  if (minorAmount < 0) {
    return `-${formatted}`;
  }
  if (showSign && minorAmount > 0) {
    return `+${formatted}`;
  }
  return formatted;
}

export function todayIsoDate(): string {
  return offsetIsoDate(0);
}

export function offsetIsoDate(daysOffset: number): string {
  const now = new Date();
  now.setDate(now.getDate() + daysOffset);
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function startOfMonthIsoDate(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  return `${y}-${m}-01`;
}

export function extractErrorMessage(err: unknown): string {
  if (!err || typeof err !== 'object') {
    return 'An unexpected error occurred.';
  }
  const httpErr = err as { error?: { detail?: string; title?: string; message?: string }; message?: string };
  if (httpErr.error?.detail) return httpErr.error.detail;
  if (httpErr.error?.message) return httpErr.error.message;
  if (httpErr.error?.title) return httpErr.error.title;
  if (httpErr.message) return httpErr.message;
  return 'Request failed. Please try again.';
}

const AVATAR_PALETTES = [
  'bg-emerald-100 text-emerald-700 ring-emerald-200/70',
  'bg-sky-100 text-sky-700 ring-sky-200/70',
  'bg-indigo-100 text-indigo-700 ring-indigo-200/70',
  'bg-amber-100 text-amber-800 ring-amber-200/70',
  'bg-rose-100 text-rose-700 ring-rose-200/70',
  'bg-teal-100 text-teal-700 ring-teal-200/70',
];

export function avatarColorClass(seed: string): string {
  let hash = 0;
  for (let i = 0; i < seed.length; i++) {
    hash = (hash * 31 + seed.charCodeAt(i)) | 0;
  }
  return AVATAR_PALETTES[Math.abs(hash) % AVATAR_PALETTES.length];
}

export function getInitials(name: string): string {
  const parts = (name || 'U').trim().split(/\s+/);
  if (parts.length >= 2) {
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }
  return (parts[0] || 'U').slice(0, 2).toUpperCase();
}
