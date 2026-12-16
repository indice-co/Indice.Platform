import { Provider, signal } from '@angular/core';
import { TranslateLoader, TranslationObject, provideTranslateLoader, provideTranslateService } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';

import en from '../../../Indice.Features.Agents.Server/Resources/Agents.Ui.TranslationApi.resx';
import { AppLanguage, AppLanguagesService } from '../app/core/services/app-languages.service';

/** The server's English resx as the nested graph `/agents-i18n.en.json` serves, so specs assert on the real strings. */
export const EN_TRANSLATIONS: TranslationObject = parseResx(en);

class EnglishLoader implements TranslateLoader {
  getTranslation(): Observable<TranslationObject> {
    return of(EN_TRANSLATIONS);
  }
}

/** A stand-in for {@link AppLanguagesService}: English selected, English and Greek offered, no HTTP. */
export function createLanguagesStub(languages: AppLanguage[] = [{ code: 'EN', name: 'English' }, { code: 'EL', name: 'Ελληνικά' }]) {
  const selected = signal('EN');
  const current = signal('en');
  return {
    languages: signal(languages),
    selected,
    current,
    setSelected: (lang: string) => {
      selected.set(lang.toUpperCase());
      current.set(lang.toLowerCase());
    },
  };
}

/** Translations in English, loaded synchronously from the server resx, plus a stub {@link AppLanguagesService}. */
export function provideTranslateTesting(): Provider[] {
  return [
    provideTranslateService({ loader: provideTranslateLoader(EnglishLoader), lang: 'en', fallbackLang: 'en' }),
    { provide: AppLanguagesService, useFactory: createLanguagesStub },
  ];
}

function parseResx(xml: string): TranslationObject {
  const graph: Record<string, unknown> = {};
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  for (const data of Array.from(doc.querySelectorAll('root > data'))) {
    const path = data.getAttribute('name')!.split('.');
    const value = data.querySelector('value')?.textContent ?? '';
    let node = graph;
    for (const segment of path.slice(0, -1)) {
      node = (node[segment] ??= {}) as Record<string, unknown>;
    }
    node[path[path.length - 1]] = value;
  }
  return graph as TranslationObject;
}
