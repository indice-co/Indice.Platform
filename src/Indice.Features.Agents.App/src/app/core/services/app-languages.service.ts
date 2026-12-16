import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpBackend, HttpClient } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';
import { AuthService } from '@indice/ng-auth';
import { User } from 'oidc-client-ts';
import { BehaviorSubject, ReplaySubject, catchError, filter, forkJoin, map, of, switchMap, take } from 'rxjs';

import { EMBED_MODE } from '../embed/embed-mode';
import { DEX_API_BASE_URL } from './dex-api.service';

export interface AppLanguage {
  /** Upper case language code, e.g. `EN`. */
  code: string;
  /** Native name, e.g. `Ελληνικά`. */
  name: string;
}

/** The user interface for a locale, as served by the `/languages` endpoint. */
export interface UiLocale {
  lang: string;
  nativeName: string;
  englishName: string;
}

export const DEFAULT_LANGUAGE = 'en';

const FALLBACK_LANGUAGES: AppLanguage[] = [
  { code: 'EN', name: 'English' },
  { code: 'EL', name: 'Ελληνικά' },
];

/** Where an explicit pick from the language switcher is remembered, so it survives reloads. */
const LANGUAGE_STORAGE_KEY = 'dex.lang';

/**
 * The UI language: the list the host supports (`{api}/languages`), the selected one, and the switch between them.
 *
 * The widget may provide an initial language. Otherwise starts with the visitor's saved language, the signed-in user's
 * profile `locale` (when supported), or English.
 */
@Injectable({ providedIn: 'root' })
export class AppLanguagesService {
  private readonly translate = inject(TranslateService);
  private readonly auth = inject(AuthService);
  private readonly widgetLanguage = inject(EMBED_MODE) ? readWidgetLanguage() : null;
  private readonly apiBaseUrl = (inject(DEX_API_BASE_URL, { optional: true }) ?? '').replace(/\/$/, '');
  // A bare HttpClient over HttpBackend so the languages call bypasses the auth / accept-language interceptors.
  private readonly http = new HttpClient(inject(HttpBackend));
  private readonly requestedLanguage = new BehaviorSubject(DEFAULT_LANGUAGE);
  private readonly languagesReady = new ReplaySubject<void>(1);
  private requestVersion = 0;
  private explicitlySelected = false;

  readonly languages = signal<AppLanguage[]>(FALLBACK_LANGUAGES);
  readonly selected = signal(DEFAULT_LANGUAGE.toUpperCase());
  /** The current translation and request language in lower case. */
  readonly current = computed(() => this.selected().toLowerCase());

  constructor() {
    const stored = readStoredLanguage();
    this.apply(this.widgetLanguage || stored || DEFAULT_LANGUAGE);
    this.loadAvailableLanguages();
    if (!this.widgetLanguage && !stored) {
      this.auth.user$
        .pipe(
          filter((user): user is User => !!user?.profile?.locale),
          take(1),
          switchMap((user) => this.languagesReady.pipe(take(1), map(() => user))),
        )
        .subscribe((user) => {
          const locale = user.profile.locale!.toUpperCase();
          if (!this.explicitlySelected && this.languages().some((l) => l.code === locale)) {
            this.apply(locale);
          }
        });
    }
  }

  /** Complete once the latest requested language and the fallback are ready for the first render. */
  initialTranslations() {
    return this.requestedLanguage.pipe(
      switchMap((lang) => forkJoin([this.translate.use(lang), this.translate.setFallbackLang(DEFAULT_LANGUAGE)])),
      take(1),
    );
  }

  /** Switch the UI language; a widget with an explicit default leaves the full-page preference unchanged. */
  setSelected(lang: string): void {
    this.explicitlySelected = true;
    this.apply(lang, !this.widgetLanguage);
  }

  private apply(lang: string, remember = false): void {
    const language = lang.toLowerCase();
    const requestVersion = ++this.requestVersion;
    this.requestedLanguage.next(language);
    this.translate.use(language).pipe(take(1)).subscribe({
      next: () => {
        if (requestVersion !== this.requestVersion) {
          return;
        }
        this.selected.set(language.toUpperCase());
        document.documentElement.lang = language;
        if (remember) {
          try {
            localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
          } catch {
            // Private browsing can refuse storage — the pick just won't survive the reload.
          }
        }
      },
      error: (error) => console.error(`Failed to load UI language '${language}'.`, error),
    });
  }

  private loadAvailableLanguages(): void {
    this.http
      .get<UiLocale[]>(`${this.apiBaseUrl}/languages`)
      .pipe(
        map((languages) => languages.map((l) => ({ code: l.lang.toUpperCase(), name: l.nativeName }))),
        catchError(() => of(FALLBACK_LANGUAGES)),
      )
      .subscribe((languages) => {
        if (languages.length > 0) {
          this.languages.set(languages);
          this.translate.addLangs(languages.map((l) => l.code.toLowerCase()));
        }
        this.languagesReady.next();
        this.languagesReady.complete();
      });
  }
}

function readWidgetLanguage(): string | null {
  const value = new URLSearchParams(window.location.search).get('uilang')?.trim();
  if (!value) {
    return null;
  }
  if (!/^[a-z]{2}$/iu.test(value)) {
    console.warn(`Invalid widget language '${value}'; expected a two-letter language code.`);
    return null;
  }
  return value.toLowerCase();
}

function readStoredLanguage(): string | null {
  try {
    return localStorage.getItem(LANGUAGE_STORAGE_KEY)?.trim() || null;
  } catch {
    return null;
  }
}
