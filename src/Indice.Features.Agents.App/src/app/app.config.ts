import {
  ApplicationConfig,
  importProvidersFrom,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeEl from '@angular/common/locales/el';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { AUTH_SETTINGS, IndiceAuthModule } from '@indice/ng-auth';
import { provideTranslateService } from '@ngx-translate/core';
import { provideTranslateHttpLoader } from '@ngx-translate/http-loader';
import { provideMarkdown } from 'ngx-markdown';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { settings } from './core/models/settings';
import { acceptLanguageInterceptor } from './core/services/accept-language.interceptor';
import { AppLanguagesService, DEFAULT_LANGUAGE } from './core/services/app-languages.service';
import { DEX_API_BASE_URL } from './core/services/dex-api.service';

// Locale data for the `date` pipe, which follows the UI language.
registerLocaleData(localeEl);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(routes),
    // authInterceptor attaches the user or guest bearer token to HttpClient calls (not fetch — see
    // ChatStreamService). It replaces ng-auth's AuthHttpInterceptor; its doc comment says why.
    provideHttpClient(withXhr(), withInterceptors([authInterceptor, acceptLanguageInterceptor])),
    // UI strings are served by the Agents server from its embedded resources: `{api}/agents-i18n.{lang}.json`.
    // useHttpBackend keeps the translation requests out of the interceptors above.
    provideTranslateService({
      loader: provideTranslateHttpLoader({ prefix: `${settings.api_url}/agents-i18n.`, useHttpBackend: true, failOnError: true }),
      fallbackLang: DEFAULT_LANGUAGE,
    }),
    // Wait for the selected and fallback translations before the first render.
    provideAppInitializer(() => inject(AppLanguagesService).initialTranslations()),
    // @indice/ng-auth is NgModule-based; pull its providers into the standalone bootstrap.
    importProvidersFrom(IndiceAuthModule.forRoot()),
    { provide: AUTH_SETTINGS, useFactory: () => settings.auth_settings },
    { provide: DEX_API_BASE_URL, useFactory: () => settings.api_url },
    // Provide markdown service for rendering markdown content in chat messages.
    provideMarkdown(),
  ],
};
