import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

/** The `Accept-Language` value for the current UI language, preferring it over English. */
export function acceptLanguageOf(translate: TranslateService): string {
  const lang = (translate.getCurrentLang() || translate.getFallbackLang() || 'en').toLowerCase();
  return lang === 'en' ? 'en' : `${lang},en;q=0.8`;
}

/**
 * Sends the UI language as `Accept-Language` on every `HttpClient` request, so the server localizes what it renders
 * (prompt suggestions, validation messages). `ChatStreamService` (fetch) sets the same header itself.
 */
export const acceptLanguageInterceptor: HttpInterceptorFn = (request, next) => {
  const translate = inject(TranslateService);
  return next(request.clone({ setHeaders: { 'Accept-Language': acceptLanguageOf(translate) } }));
};
