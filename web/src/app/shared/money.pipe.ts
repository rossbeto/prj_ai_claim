import { Pipe, PipeTransform } from '@angular/core';
import { money } from './format';

@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  transform(amount: number | null | undefined, currency?: string | null): string {
    return money(amount, currency);
  }
}
