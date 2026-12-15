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
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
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
