import { ApplicationInitStatus, inject, provideAppInitializer, provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '@indice/ng-auth';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { BehaviorSubject } from 'rxjs';

import { AppLanguagesService } from './app-languages.service';
import { DEX_API_BASE_URL } from './dex-api.service';

describe('UI translation startup', () => {
  let user$: BehaviorSubject<unknown>;
  let http: HttpTestingController;

  beforeEach(() => {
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
});
