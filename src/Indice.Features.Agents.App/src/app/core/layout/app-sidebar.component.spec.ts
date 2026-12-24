import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AUTH_SETTINGS, AuthService } from '@indice/ng-auth';
import { of } from 'rxjs';

import { AppSidebarComponent } from './app-sidebar.component';
import { AppLanguagesService } from '../services/app-languages.service';
import { ConversationListItem } from '../services/dex-api.service';
import { provideTranslateTesting } from '../../../testing/translate-testing';

const SESSIONS = [
  new ConversationListItem({ id: 'c1', title: 'Vector search', lastActivityAt: new Date() }),
  new ConversationListItem({ id: 'c2', title: 'Onboarding', lastActivityAt: new Date() }),
  new ConversationListItem({ id: 'c3', title: undefined, lastActivityAt: new Date() }),
];

const signedInUser = {
  expired: false,
  profile: { sub: 'sub-1', name: 'Test User', email: 'test.user@example.com' },
};

const authStub = {
  user$: of(signedInUser),
  getCurrentUser: () => signedInUser,
  getAuthorizationHeaderValue: () => 'Bearer user',
  getDisplayName: () => 'Test User',
  getEmail: () => 'test.user@example.com',
  getSubjectId: () => 'sub-1',
  signinRedirect: () => undefined,
  signoutRedirect: () => undefined,
} as unknown as AuthService;

describe('AppSidebarComponent', () => {
  let fixture: ComponentFixture<AppSidebarComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppSidebarComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: AuthService, useValue: authStub },
        { provide: AUTH_SETTINGS, useValue: { authority: 'https://my.indice.gr' } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(AppSidebarComponent);
    fixture.componentRef.setInput('sessions', SESSIONS);
    fixture.componentRef.setInput('activeId', 'c1');
    await fixture.whenStable();
  });

  it('expanded: renders search, every conversation, and the account block last', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('input[type=search]')).withContext('search field').toBeTruthy();
    expect(el.querySelectorAll('nav ul > li').length).toBe(3);
    expect(el.textContent).toContain('Vector search');
    expect(el.textContent).toContain('Untitled conversation');
    expect(el.textContent).toContain('New chat');
    expect(el.querySelector('app-powered-by')).withContext('powered-by').toBeTruthy();
    const rail = el.querySelector('aside')!;
    expect(rail.lastElementChild!.querySelector('app-sidebar-account'))
      .withContext('account anchors the bottom')
      .toBeTruthy();
  });

  it('renders conversation dates in each selected language', async () => {
    const date = new Date(2025, 2, 15, 12);
    fixture.componentRef.setInput('sessions', [new ConversationListItem({ id: 'dated', title: 'Dated chat', lastActivityAt: date })]);
    const languages = TestBed.inject(AppLanguagesService);
    for (const locale of ['en', 'el', 'de', 'fr']) {
      languages.setSelected(locale);
      await fixture.whenStable();
      const expected = new Intl.DateTimeFormat(locale, { month: 'short', day: 'numeric' }).format(date);
      expect((fixture.nativeElement as HTMLElement).textContent).withContext(locale).toContain(expected);
    }
  });

  it('expanded: delete is visible on touch and hover-revealed from md up', () => {
    const trash = (fixture.nativeElement as HTMLElement).querySelector(
      'button[aria-label="Delete conversation"]',
    )!;
    expect(trash).toBeTruthy();
    expect(trash.className).toContain('md:opacity-0');
    expect(trash.className).toContain('md:group-hover:opacity-100');
    expect(trash.className).withContext('never hidden on touch').not.toMatch(/(^|\s)opacity-0(\s|$)/);
  });

  it('collapsed: shows navigation actions rather than individual sessions', async () => {
    fixture.componentRef.setInput('collapsed', true);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('input[type=search]')).withContext('search hidden').toBeNull();
    expect(el.querySelectorAll('nav li').length).toBe(0);
    expect(el.querySelector('button[aria-label="Search conversations"]')).toBeTruthy();
    expect(el.querySelector('button[aria-label="History"]')).toBeTruthy();
    expect(el.querySelector('button[aria-label="New chat"]')).toBeTruthy();
    expect(el.querySelector('button[aria-label="Expand sidebar"]')).toBeTruthy();
    expect(el.querySelector('app-sidebar-account')).withContext('account stays').toBeTruthy();
  });

  it('heads the rail with a full-size toggle icon and no logo, expanded or collapsed', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const header = el.querySelector('aside')!.firstElementChild!;
    for (const collapsed of [false, true]) {
      fixture.componentRef.setInput('collapsed', collapsed);
      await fixture.whenStable();
      expect(header.querySelector('img')).withContext(`collapsed: ${collapsed}`).toBeNull();
      expect(header.querySelectorAll('svg').length).toBe(1);
      const icon = header.querySelector('button svg')!.getBoundingClientRect();
      expect(icon.width).withContext(`collapsed: ${collapsed}`).toBe(20);
      expect(icon.height).toBe(20);
      expect(header.querySelector('a') === null).withContext('name only when expanded').toBe(collapsed);
    }
  });

  it('says what the assistant is beside its name, unless the theme hides that', async () => {
    const root = document.documentElement;
    const el = fixture.nativeElement as HTMLElement;
    const header = el.querySelector('aside')!.firstElementChild!;
    const title = header.querySelector('a')!;
    const height = header.getBoundingClientRect().height;
    expect(title.textContent?.trim()).toBe('Dex AI');
    const [name, suffix] = Array.from(title.children);
    expect(suffix.getBoundingClientRect().top).withContext('on the same line as the name').toBe(name.getBoundingClientRect().top);
    expect(Number(getComputedStyle(suffix).fontWeight)).withContext('lighter than the name').toBeLessThan(Number(getComputedStyle(name).fontWeight));

    // Set on <html> and touch `data-theme`, as a theme change does, so brand.ts re-reads the switch.
    const setHidden = async (hidden: boolean) => {
      if (hidden) {
        root.style.setProperty('--hide-assistant-tagline', 'true');
      } else {
        root.style.removeProperty('--hide-assistant-tagline');
      }
      root.setAttribute('data-theme', root.getAttribute('data-theme') || 'dex');
      await Promise.resolve();
      await fixture.whenStable();
    };
    try {
      await setHidden(true);
      expect(title.textContent?.trim()).toBe('Dex');
      expect(header.getBoundingClientRect().height).withContext('the header keeps its height either way').toBe(height);
    } finally {
      await setHidden(false);
    }
    expect(title.textContent?.trim()).toBe('Dex AI');
  });

  it('delete asks for confirmation before emitting', async () => {
    const removed: string[] = [];
    fixture.componentInstance.removed.subscribe((id: string) => removed.push(id));
    const el = fixture.nativeElement as HTMLElement;

    el.querySelector<HTMLButtonElement>('button[aria-label="Delete conversation"]')!.click();
    await fixture.whenStable();

    const dialog = el.querySelector<HTMLDialogElement>('dialog')!;
    expect(dialog.open).withContext('confirm dialog opened').toBe(true);
    expect(removed).withContext('nothing deleted yet').toEqual([]);
    expect(dialog.textContent).toContain('Vector search');

    Array.from(dialog.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Delete')!
      .click();
    await fixture.whenStable();

    expect(removed).toEqual(['c1']);
    expect(dialog.open).withContext('dialog closed').toBe(false);
  });

  it('cancel closes the dialog without deleting', async () => {
    const removed: string[] = [];
    fixture.componentInstance.removed.subscribe((id: string) => removed.push(id));
    const el = fixture.nativeElement as HTMLElement;

    el.querySelector<HTMLButtonElement>('button[aria-label="Delete conversation"]')!.click();
    await fixture.whenStable();
    const dialog = el.querySelector<HTMLDialogElement>('dialog')!;
    Array.from(dialog.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Cancel')!
      .click();
    await fixture.whenStable();

    expect(removed).toEqual([]);
    expect(dialog.open).toBe(false);
  });

  it('account popover opens upward and offers Profile and Sign out', () => {
    const account = (fixture.nativeElement as HTMLElement).querySelector('app-sidebar-account')!;
    expect(account.textContent).toContain('Test User');
    expect(account.textContent).toContain('test.user@example.com');
    expect(account.querySelector('a[href="/profile"]')).withContext('profile link').toBeTruthy();
    expect(account.textContent).toContain('Sign out');
    expect(account.querySelector('.dropdown-top')).withContext('opens upward').toBeTruthy();
  });
});
