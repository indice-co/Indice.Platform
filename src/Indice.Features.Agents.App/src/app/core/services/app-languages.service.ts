import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpBackend, HttpClient } from '@angular/common/http';
import { TranslateService } from '@ngx-translate/core';
import { AuthService } from '@indice/ng-auth';
import { User } from 'oidc-client-ts';
import { BehaviorSubject, catchError, filter, forkJoin, map, of, switchMap, take } from 'rxjs';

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
 * Starts with the language the visitor picked earlier in this browser, else the signed-in user's profile `locale`
 * (when supported), else English.
 */
@Injectable({ providedIn: 'root' })
export class AppLanguagesService {
  private readonly translate = inject(TranslateService);
  private readonly auth = inject(AuthService);
  private readonly apiBaseUrl = (inject(DEX_API_BASE_URL, { optional: true }) ?? '').replace(/\/$/, '');
  // A bare HttpClient over HttpBackend so the languages call bypasses the auth / accept-language interceptors.
  private readonly http = new HttpClient(inject(HttpBackend));
  private readonly requestedLanguage = new BehaviorSubject(DEFAULT_LANGUAGE);
  private requestVersion = 0;

  readonly languages = signal<AppLanguage[]>(FALLBACK_LANGUAGES);
  readonly selected = signal(DEFAULT_LANGUAGE.toUpperCase());
  /** The current language in lower case (`en`, `el`), e.g. for the `date` pipe locale. */
  readonly current = computed(() => this.selected().toLowerCase());

  constructor() {
    const stored = readStoredLanguage();
    this.apply(stored || DEFAULT_LANGUAGE);
    this.loadAvailableLanguages();
    if (!stored) {
      this.auth.user$
        .pipe(
          filter((user): user is User => !!user?.profile?.locale),
          take(1),
        )
        .subscribe((user) => {
          const locale = user.profile.locale!.toUpperCase();
          // An unsupported profile locale must not override the default.
          if (this.languages().some((l) => l.code === locale)) {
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

  /** Switch the UI language and remember the pick. */
  setSelected(lang: string): void {
    this.apply(lang, true);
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
      });
  }
}

function readStoredLanguage(): string | null {
  try {
    return localStorage.getItem(LANGUAGE_STORAGE_KEY)?.trim() || null;
  } catch {
    return null;
  }
}
