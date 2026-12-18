import { ApplicationInitStatus, inject, provideAppInitializer, provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '@indice/ng-auth';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { BehaviorSubject } from 'rxjs';

import { EMBED_MODE } from '../embed/embed-mode';
import { AppLanguagesService } from './app-languages.service';
import { DEX_API_BASE_URL } from './dex-api.service';

describe('UI translation startup', () => {
  let user$: BehaviorSubject<unknown>;
  let http: HttpTestingController;
  let originalUrl: string;

  beforeEach(() => {
    originalUrl = window.location.href;
    localStorage.removeItem('dex.lang');
    user$ = new BehaviorSubject<unknown>(null);
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({
          loader: provideTranslateHttpLoader({ prefix: 'https://dex.test/api/agents-i18n.', useHttpBackend: true, failOnError: true }),
          fallbackLang: 'en',
        }),
        provideAppInitializer(() => inject(AppLanguagesService).initialTranslations()),
        { provide: AuthService, useValue: { user$ } },
        { provide: DEX_API_BASE_URL, useValue: 'https://dex.test/api' },
      ],
    });
  });

  afterEach(() => {
    http.verify();
    localStorage.removeItem('dex.lang');
    window.history.replaceState(null, '', originalUrl);
  });

  it('waits for both the saved language and the English fallback before bootstrapping', async () => {
    localStorage.setItem('dex.lang', 'el');
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    const english = http.expectOne('https://dex.test/api/agents-i18n.en.json');
    const greek = http.expectOne('https://dex.test/api/agents-i18n.el.json');
    http.expectOne('https://dex.test/api/languages').flush([]);

    expect(status.done).toBeFalse();
    greek.flush({ chat: { hero: 'Greek greeting' } });
    expect(status.done).toBeFalse();
    english.flush({ chat: { hero: 'English greeting' } });
    await status.donePromise;

    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Greek greeting');
    expect(TestBed.inject(AppLanguagesService).current()).toBe('el');
  });

  it('activates a saved additional language at startup', async () => {
    localStorage.setItem('dex.lang', 'de');
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([{ lang: 'de', nativeName: 'Deutsch', englishName: 'German' }]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({});
    http.expectOne('https://dex.test/api/agents-i18n.de.json').flush({ chat: { hero: 'Hallo' } });
    await status.donePromise;

    const service = TestBed.inject(AppLanguagesService);
    expect(service.current()).toBe('de');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Hallo');
  });

  it('waits for a profile language requested while the initial language is loading', async () => {
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    const english = http.expectOne('https://dex.test/api/agents-i18n.en.json');
    http.expectOne('https://dex.test/api/languages').flush([]);
    user$.next({ profile: { locale: 'el' } });
    const greek = http.expectOne('https://dex.test/api/agents-i18n.el.json');

    english.flush({ chat: { hero: 'English greeting' } });
    expect(status.done).toBeFalse();
    greek.flush({ chat: { hero: 'Greek greeting' } });
    await status.donePromise;

    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Greek greeting');
    expect(TestBed.inject(AppLanguagesService).current()).toBe('el');
  });

  it('applies an early profile locale when host languages arrive after startup', async () => {
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    user$.next({ profile: { locale: 'de' } });
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({ chat: { hero: 'Hello' } });
    await status.donePromise;

    http.expectOne('https://dex.test/api/languages').flush([{ lang: 'de', nativeName: 'Deutsch', englishName: 'German' }]);
    http.expectOne('https://dex.test/api/agents-i18n.de.json').flush({ chat: { hero: 'Hallo' } });
    expect(TestBed.inject(AppLanguagesService).current()).toBe('de');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Hallo');
  });

  it('waits for the early profile language if the host responds during startup', async () => {
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    user$.next({ profile: { locale: 'de' } });
    http.expectOne('https://dex.test/api/languages').flush([{ lang: 'de', nativeName: 'Deutsch', englishName: 'German' }]);
    const german = http.expectOne('https://dex.test/api/agents-i18n.de.json');
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({ chat: { hero: 'Hello' } });
    expect(status.done).toBeFalse();
    german.flush({ chat: { hero: 'Hallo' } });
    await status.donePromise;
    expect(TestBed.inject(AppLanguagesService).current()).toBe('de');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Hallo');
  });

  it('does not replace a pending explicit language request with an early profile locale', async () => {
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    user$.next({ profile: { locale: 'de' } });
    const service = TestBed.inject(AppLanguagesService);
    service.setSelected('fr');
    const french = http.expectOne('https://dex.test/api/agents-i18n.fr.json');
    http.expectOne('https://dex.test/api/languages').flush([
      { lang: 'de', nativeName: 'Deutsch', englishName: 'German' },
      { lang: 'fr', nativeName: 'Français', englishName: 'French' },
    ]);
    http.expectNone('https://dex.test/api/agents-i18n.de.json');
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({});
    french.flush({ chat: { hero: 'Bonjour' } });
    await status.donePromise;
    expect(service.current()).toBe('fr');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Bonjour');
    expect(localStorage.getItem('dex.lang')).toBe('fr');
  });

  it('fails startup if the translation request fails instead of rendering keys', async () => {
    spyOn(console, 'warn');
    spyOn(console, 'error');
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    const rejected = expectAsync(status.donePromise).toBeRejected();
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush(null, { status: 500, statusText: 'Error' });
    await rejected;
  });

  it('keeps the previous language when a later switch fails', async () => {
    spyOn(console, 'warn');
    const error = spyOn(console, 'error');
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({ chat: { hero: 'English greeting' } });
    await status.donePromise;
    const service = TestBed.inject(AppLanguagesService);

    service.setSelected('el');
    http.expectOne('https://dex.test/api/agents-i18n.el.json').flush(null, { status: 500, statusText: 'Error' });

    expect(service.current()).toBe('en');
    expect(document.documentElement.lang).toBe('en');
    expect(localStorage.getItem('dex.lang')).toBeNull();
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('English greeting');
    expect(error).toHaveBeenCalled();
  });

  it('keeps the most recent selection when an older request finishes later', async () => {
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({ chat: { hero: 'English greeting' } });
    await status.donePromise;
    const service = TestBed.inject(AppLanguagesService);

    service.setSelected('el');
    const greek = http.expectOne('https://dex.test/api/agents-i18n.el.json');
    service.setSelected('en');
    greek.flush({ chat: { hero: 'Greek greeting' } });

    expect(service.current()).toBe('en');
    expect(document.documentElement.lang).toBe('en');
    expect(localStorage.getItem('dex.lang')).toBe('en');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('English greeting');
  });

  it('loads the widget default before rendering without changing the saved full-page preference', async () => {
    window.history.replaceState(null, '', '?uilang=EL');
    localStorage.setItem('dex.lang', 'en');
    TestBed.overrideProvider(EMBED_MODE, { useValue: true });
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    const english = http.expectOne('https://dex.test/api/agents-i18n.en.json');
    const greek = http.expectOne('https://dex.test/api/agents-i18n.el.json');
    http.expectOne('https://dex.test/api/languages').flush([]);
    english.flush({ chat: { hero: 'English greeting' } });
    expect(status.done).toBeFalse();
    greek.flush({ chat: { hero: 'Greek greeting' } });
    await status.donePromise;

    const service = TestBed.inject(AppLanguagesService);
    expect(service.current()).toBe('el');
    expect(TestBed.inject(TranslateService).instant('chat.hero')).toBe('Greek greeting');
    expect(localStorage.getItem('dex.lang')).toBe('en');
    service.setSelected('en');
    expect(service.current()).toBe('en');
    service.setSelected('el');
    expect(service.current()).toBe('el');
    expect(localStorage.getItem('dex.lang')).toBe('en');
  });

  it('preserves the saved language when the widget has no configured default', async () => {
    window.history.replaceState(null, '', window.location.pathname);
    localStorage.setItem('dex.lang', 'el');
    TestBed.overrideProvider(EMBED_MODE, { useValue: true });
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({});
    http.expectOne('https://dex.test/api/agents-i18n.el.json').flush({});
    await status.donePromise;
    expect(TestBed.inject(AppLanguagesService).current()).toBe('el');
  });

  it('ignores a widget language parameter in the full-page app', async () => {
    window.history.replaceState(null, '', '?uilang=el');
    TestBed.overrideProvider(EMBED_MODE, { useValue: false });
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({});
    http.expectNone('https://dex.test/api/agents-i18n.el.json');
    await status.donePromise;
    expect(TestBed.inject(AppLanguagesService).current()).toBe('en');
  });

  it('warns and uses the existing preference for an invalid widget language', async () => {
    window.history.replaceState(null, '', '?uilang=bad%2Flanguage');
    TestBed.overrideProvider(EMBED_MODE, { useValue: true });
    const warning = spyOn(console, 'warn');
    const status = TestBed.inject(ApplicationInitStatus);
    http = TestBed.inject(HttpTestingController);
    http.expectOne('https://dex.test/api/languages').flush([]);
    http.expectOne('https://dex.test/api/agents-i18n.en.json').flush({});
    await status.donePromise;
    expect(warning).toHaveBeenCalled();
    expect(TestBed.inject(AppLanguagesService).current()).toBe('en');
  });
});
