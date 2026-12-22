import { Pipe, PipeTransform } from '@angular/core';

export type LocalizedDateStyle = 'dateTime' | 'monthYear';

/** Formats dates using the browser's locale data, without requiring Angular locale registrations. */
@Pipe({ name: 'localizedDate' })
export class LocalizedDatePipe implements PipeTransform {
  transform(value: Date | string | number | null | undefined, locale: string, style: LocalizedDateStyle): string | null {
    if (value == null || value === '') {
      return null;
    }
    let supported: boolean;
    try {
      supported = Intl.DateTimeFormat.supportedLocalesOf([locale]).length > 0;
    } catch (error) {
      if (!(error instanceof RangeError)) {
        throw error;
      }
      supported = false;
    }
    if (!supported) {
      console.warn(`Date locale '${locale}' is not supported by this browser; dates will use English.`);
    }
    const effectiveLocale = supported ? locale : 'en';
    const date = value instanceof Date ? value : new Date(value);
    if (style === 'monthYear') {
      return new Intl.DateTimeFormat(effectiveLocale, { month: 'short', year: 'numeric' }).format(date);
    }
    const day = new Intl.DateTimeFormat(effectiveLocale, { month: 'short', day: 'numeric' }).format(date);
    const time = new Intl.DateTimeFormat(effectiveLocale, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(date);
    return `${day} · ${time}`;
  }
}
