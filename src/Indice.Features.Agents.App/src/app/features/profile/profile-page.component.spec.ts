import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AUTH_SETTINGS, AuthService } from '@indice/ng-auth';
import { of } from 'rxjs';

import { AppLanguagesService } from '../../core/services/app-languages.service';
import { ConversationListItem, DexApiService } from '../../core/services/dex-api.service';
import { provideTranslateTesting } from '../../../testing/translate-testing';
import { ProfilePageComponent } from './profile-page.component';

describe('ProfilePageComponent date locales', () => {
  it('renders all profile dates in each selected language', async () => {
    const date = new Date(2025, 2, 15, 12);
    await TestBed.configureTestingModule({
      imports: [ProfilePageComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: AUTH_SETTINGS, useValue: { authority: 'https://identity.test' } },
        { provide: AuthService, useValue: {
          getDisplayName: () => 'Demo', getFullName: () => '', getUserName: () => '', getEmail: () => '',
          hasVerifiedEmail: () => false, getSubjectId: () => '', isAdmin: () => false, getUserProfile: () => ({}),
        } },
        { provide: DexApiService, useValue: {
          getMe: () => of({ createdAt: date, lastSeenAt: date }),
          list: () => of({ count: 1, items: [new ConversationListItem({ id: 'c1', title: 'Recent chat', createdAt: date, lastActivityAt: date })] }),
        } },
      ],
    }).compileComponents();
    const languages = TestBed.inject(AppLanguagesService);
    const fixture = TestBed.createComponent(ProfilePageComponent);
    for (const locale of ['en', 'el', 'de', 'fr']) {
      languages.setSelected(locale);
      await fixture.whenStable();
      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
      const monthYear = new Intl.DateTimeFormat(locale, { month: 'short', year: 'numeric' }).format(date);
      const day = new Intl.DateTimeFormat(locale, { month: 'short', day: 'numeric' }).format(date);
      expect(text).withContext(locale).toContain(monthYear);
      expect(text.split(day).length - 1).withContext(locale).toBe(2);
    }
  });
});
