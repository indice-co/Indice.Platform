import { LocalizedDatePipe } from './localized-date.pipe';

describe('LocalizedDatePipe', () => {
  const pipe = new LocalizedDatePipe();
  const date = new Date(2025, 2, 15, 0, 5);

  it('formats both date styles in multiple browser-supported languages', () => {
    for (const locale of ['en', 'el', 'de', 'fr', 'es']) {
      const day = new Intl.DateTimeFormat(locale, { month: 'short', day: 'numeric' }).format(date);
      const time = new Intl.DateTimeFormat(locale, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(date);
      const monthYear = new Intl.DateTimeFormat(locale, { month: 'short', year: 'numeric' }).format(date);
      expect(pipe.transform(date, locale, 'dateTime')).withContext(locale).toBe(`${day} · ${time}`);
      expect(pipe.transform(date, locale, 'monthYear')).withContext(locale).toBe(monthYear);
    }
    expect(pipe.transform(date, 'en', 'dateTime')).toBe('Mar 15 · 00:05');
    expect(pipe.transform(date, 'en', 'monthYear')).toBe('Mar 2025');
  });

  it('supports date strings and timestamps in the local time zone', () => {
    const expected = pipe.transform(date, 'fr', 'dateTime');
    expect(pipe.transform(date.toISOString(), 'fr', 'dateTime')).toBe(expected);
    expect(pipe.transform(date.getTime(), 'fr', 'dateTime')).toBe(expected);
  });

  it('warns and uses English for unsupported and malformed locales', () => {
    const warning = spyOn(console, 'warn');
    const expected = pipe.transform(date, 'en', 'dateTime');
    for (const locale of ['zz', 'bad_locale']) {
      expect(pipe.transform(date, locale, 'dateTime')).toBe(expected);
      expect(warning).toHaveBeenCalledWith(`Date locale '${locale}' is not supported by this browser; dates will use English.`);
    }
  });

  it('returns null for absent dates and surfaces invalid date values', () => {
    expect(pipe.transform(null, 'en', 'dateTime')).toBeNull();
    expect(pipe.transform(undefined, 'en', 'dateTime')).toBeNull();
    expect(pipe.transform('', 'en', 'dateTime')).toBeNull();
    expect(() => pipe.transform('not a date', 'en', 'dateTime')).toThrowError(RangeError);
  });
});
