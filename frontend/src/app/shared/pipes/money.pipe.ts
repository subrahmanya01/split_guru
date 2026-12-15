import { Pipe, PipeTransform } from '@angular/core';
import { formatMoney } from '../../core/utils/formatters';

@Pipe({
  name: 'money',
  standalone: true,
})
export class MoneyPipe implements PipeTransform {
  transform(minorAmount: number | null | undefined, currency = 'INR', showSign = false): string {
    return formatMoney(minorAmount ?? 0, currency, showSign);
  }
}
