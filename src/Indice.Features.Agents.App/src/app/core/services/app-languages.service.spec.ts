import { provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { AuthService } from '@indice/ng-auth';
import { BehaviorSubject } from 'rxjs';

import { AppLanguagesService } from './app-languages.service';
import { DEX_API_BASE_URL } from './dex-api.service';

describe('AppLanguagesService', () => {
  let user$: BehaviorSubject<unknown>;
  let http: HttpTestingController;

  function create(): AppLanguagesService {
    const service = TestBed.inject(AppLanguagesService);
    http = TestBed.inject(HttpTestingController);
    return service;
  }

  beforeEach(() => {
    localStorage.removeItem('dex.lang');
    user$ = new BehaviorSubject<unknown>(null);
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ fallbackLang: 'en' }),
        { provide: AuthService, useValue: { user$ } },
        { provide: DEX_API_BASE_URL, useValue: 'https://dex.test/api/' },
      ],
    });
  });

  afterEach(() => {
    http.verify();
    localStorage.removeItem('dex.lang');
  });

  it('starts in English and lists the host languages', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'en', nativeName: 'English', englishName: 'English' },
      { lang: 'el', nativeName: 'Ελληνικά', englishName: 'Greek' },
      { lang: 'de', nativeName: 'Deutsch', englishName: 'German' },
    ]);

    expect(service.current()).toBe('en');
    expect(TestBed.inject(TranslateService).getCurrentLang()).toBe('en');
    expect(service.languages().map((l) => l.code)).toEqual(['EN', 'EL', 'DE']);
  });

  it('keeps the built-in languages when the endpoint fails', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush(null, { status: 500, statusText: 'Error' });

    expect(service.languages().map((l) => l.code)).toEqual(['EN', 'EL']);
  });

  it('uses the language picked earlier in this browser over the profile locale', () => {
    localStorage.setItem('dex.lang', 'el');
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([]);
    user$.next({ profile: { locale: 'en' } });

    expect(service.current()).toBe('el');
    expect(document.documentElement.lang).toBe('el');
  });

  it('follows a supported profile locale', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([]);
    user$.next({ profile: { locale: 'el' } });

    expect(service.current()).toBe('el');
  });

  it('ignores an unsupported profile locale', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([]);
    user$.next({ profile: { locale: 'fr' } });

    expect(service.current()).toBe('en');
  });

  it('waits for the host languages before applying an early profile locale', () => {
    const service = create();
    user$.next({ profile: { locale: 'de' } });
    expect(service.current()).toBe('en');
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'de', nativeName: 'Deutsch', englishName: 'German' },
    ]);
    expect(service.current()).toBe('de');
    expect(TestBed.inject(TranslateService).getCurrentLang()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
    expect(localStorage.getItem('dex.lang')).toBeNull();
  });

  it('validates early profile locales against fallback languages if the endpoint fails', () => {
    const service = create();
    user$.next({ profile: { locale: 'el' } });
    http.expectOne('https://dex.test/api/languages').flush(null, { status: 500, statusText: 'Error' });
    expect(service.current()).toBe('el');
  });

  it('does not apply an unsupported early profile locale', () => {
    const service = create();
    user$.next({ profile: { locale: 'de' } });
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'fr', nativeName: 'Français', englishName: 'French' },
    ]);
    expect(service.current()).toBe('en');
  });

  it('does not override a choice made before a delayed profile or language response', () => {
    const service = create();
    service.setSelected('fr');
    user$.next({ profile: { locale: 'de' } });
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'de', nativeName: 'Deutsch', englishName: 'German' },
      { lang: 'fr', nativeName: 'Français', englishName: 'French' },
    ]);
    expect(service.current()).toBe('fr');
    expect(localStorage.getItem('dex.lang')).toBe('fr');
  });

  it('does not override a choice made after languages load but before the profile arrives', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([]);
    service.setSelected('en');
    user$.next({ profile: { locale: 'el' } });
    expect(service.current()).toBe('en');
    expect(localStorage.getItem('dex.lang')).toBe('en');
  });

  it('switches language and remembers the pick', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([]);

    service.setSelected('EL');

    expect(service.selected()).toBe('EL');
    expect(TestBed.inject(TranslateService).getCurrentLang()).toBe('el');
    expect(localStorage.getItem('dex.lang')).toBe('el');
  });

  it('activates and remembers additional host-supported languages', () => {
    const service = create();
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'fr', nativeName: 'Français', englishName: 'French' },
      { lang: 'de', nativeName: 'Deutsch', englishName: 'German' },
    ]);
    for (const language of ['fr', 'de']) {
      service.setSelected(language);
      expect(service.current()).toBe(language);
      expect(document.documentElement.lang).toBe(language);
      expect(localStorage.getItem('dex.lang')).toBe(language);
    }
  });
});
