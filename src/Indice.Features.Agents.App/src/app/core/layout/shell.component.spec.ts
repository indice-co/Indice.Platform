import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AUTH_SETTINGS, AuthService } from '@indice/ng-auth';
import { of } from 'rxjs';

import { ShellComponent } from './shell.component';
import { ConversationListItem, DexApiService } from '../services/dex-api.service';
import { provideTranslateTesting } from '../../../testing/translate-testing';
import { pinColourScheme, resolveColour } from '../../../testing/colour-testing';

const SESSIONS = [
  new ConversationListItem({ id: 'c1', title: 'Vector search', lastActivityAt: new Date() }),
  new ConversationListItem({ id: 'c2', title: 'Onboarding', lastActivityAt: new Date() }),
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

const dexStub = {
  list: () => of({ count: SESSIONS.length, items: SESSIONS }),
  delete: () => of(void 0),
} as unknown as DexApiService;

describe('ShellComponent', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let desktop: MediaQueryList;

  beforeEach(async () => {
    localStorage.removeItem('dex.rail.collapsed');
    sessionStorage.removeItem('dex.guest.session');
    await TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: AuthService, useValue: authStub },
        { provide: AUTH_SETTINGS, useValue: { authority: 'https://my.indice.gr' } },
        { provide: DexApiService, useValue: dexStub },
      ],
    }).compileComponents();
    desktop = window.matchMedia('(min-width: 0px)');
    spyOn(window, 'matchMedia').and.callThrough().withArgs('(min-width: 64rem)').and.returnValue(desktop);
    fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
  });

  it('frames the routed outlet with the rail, replacing the old top nav', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('app-sidebar').length).withContext('desktop + drawer').toBe(2);
    expect(el.querySelector('router-outlet')).toBeTruthy();
    expect(el.innerHTML).withContext('no top-bar nav links').not.toContain('routerlinkactive');
  });

  it('loads the conversation list on startup', () => {
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Vector search');
  });

  it('keeps language selection in the top bars for signed-in users and out of the rail', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const header = el.querySelector('header')!;
    const desktopBar = header.nextElementSibling!;
    expect(header.querySelector('app-language-switcher button')).toBeTruthy();
    expect(desktopBar.querySelector('app-language-switcher button')).toBeTruthy();
    expect(desktopBar.classList.contains('md:flex')).toBeTrue();
    expect(el.querySelector('app-sidebar app-language-switcher')).toBeNull();

    desktopBar.querySelector<HTMLButtonElement>('button[lang="el"]')!.click();
    await fixture.whenStable();
    expect(desktopBar.querySelector('app-language-switcher')!.textContent).toContain('EL');
    expect(header.querySelector('app-language-switcher')!.textContent).toContain('EL');
  });

  it('shows no guest CTA and offers the profile route to a signed-in user', () => {
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).not.toContain("You're chatting as a guest");
    expect(el.querySelectorAll('a[href="/profile"]').length).withContext('both rails').toBe(2);
    expect(el.textContent).toContain('Test User');
  });

  it('collapse toggle switches the rail width and remembers it', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const rail = el.querySelector('.md\\:block')!;
    expect(rail.classList.contains('w-72')).withContext('starts expanded').toBe(true);

    el.querySelector<HTMLButtonElement>('button[aria-label="Collapse sidebar"]')!.click();
    await fixture.whenStable();

    expect(rail.classList.contains('w-16')).withContext('now the icon rail').toBe(true);
    expect(rail.classList.contains('w-72')).toBe(false);
    expect(localStorage.getItem('dex.rail.collapsed')).toBe('true');
  });

  it('opens search in the tablet overlay without changing desktop preferences', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const rail = el.querySelector('app-sidebar')!;
    const drawer = el.querySelector('[role="dialog"]')!;
    const matches = spyOnProperty(desktop, 'matches', 'get').and.returnValue(false);
    desktop.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    rail.querySelector<HTMLButtonElement>('[aria-label="Search conversations"]')!.click();
    await fixture.whenStable();
    expect(drawer.hasAttribute('inert')).toBeFalse();
    expect(document.activeElement).toBe(drawer.querySelector('input[type=search]'));
    expect(localStorage.getItem('dex.rail.collapsed')).toBeNull();
    matches.and.returnValue(true);
    desktop.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(drawer.hasAttribute('inert')).toBeTrue();
    expect(rail.querySelector('input[type=search]')).toBeTruthy();
  });

  it('burger opens the mobile drawer and the backdrop closes it', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const drawer = el.querySelector('[role="dialog"]')!;
    expect(drawer.classList.contains('-translate-x-full')).withContext('off-canvas').toBe(true);
    expect(drawer.hasAttribute('inert')).withContext('unfocusable while closed').toBe(true);

    el.querySelector<HTMLButtonElement>('button[aria-label="Open conversations"]')!.click();
    await fixture.whenStable();
    expect(drawer.classList.contains('-translate-x-full')).withContext('slid in').toBe(false);
    expect(drawer.hasAttribute('inert')).toBe(false);

    el.querySelector<HTMLElement>('.bg-black\\/40')!.click();
    await fixture.whenStable();
    expect(drawer.classList.contains('-translate-x-full')).withContext('backdrop closed it').toBe(true);
  });

  it('claims aria-modal only while open, and never uses aria-hidden', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const drawer = el.querySelector('[role="dialog"]')!;
    expect(drawer.getAttribute('aria-modal')).withContext('no claim while closed').toBeNull();

    el.querySelector<HTMLButtonElement>('button[aria-label="Open conversations"]')!.click();
    await fixture.whenStable();
    expect(drawer.getAttribute('aria-modal')).toBe('true');
    expect(drawer.hasAttribute('aria-hidden')).withContext('inert covers this').toBe(false);
  });

  it('makes the page behind the drawer inert, so the modal claim is true', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const rail = el.querySelector('.md\\:block')!;
    // The column holding the mobile bar and the routed outlet.
    const main = el.querySelector('header')!.parentElement!;
    expect(rail.hasAttribute('inert')).withContext('reachable while closed').toBe(false);
    expect(main.hasAttribute('inert')).toBe(false);

    el.querySelector<HTMLButtonElement>('button[aria-label="Open conversations"]')!.click();
    await fixture.whenStable();

    expect(rail.hasAttribute('inert')).withContext('background out of the tab order').toBe(true);
    expect(main.hasAttribute('inert')).toBe(true);
    expect(el.querySelector('.bg-black\\/40')!.hasAttribute('inert'))
      .withContext('backdrop stays clickable')
      .toBe(false);
  });

  it('moves focus into the drawer on open and back to the burger on close', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const burger = el.querySelector<HTMLButtonElement>('button[aria-label="Open conversations"]')!;
    const drawer = el.querySelector<HTMLElement>('[role="dialog"]')!;
    expect(document.activeElement).withContext('no focus grab on first render').not.toBe(burger);

    burger.click();
    await fixture.whenStable();
    expect(drawer.contains(document.activeElement)).withContext('focus entered drawer').toBe(true);

    el.querySelector<HTMLElement>('.bg-black\\/40')!.click();
    await fixture.whenStable();
    expect(document.activeElement).withContext('focus returned to the trigger').toBe(burger);
  });

  it('picking a conversation in the drawer closes it', async () => {
    const el = fixture.nativeElement as HTMLElement;
    el.querySelector<HTMLButtonElement>('button[aria-label="Open conversations"]')!.click();
    await fixture.whenStable();

    const drawer = el.querySelector('[role="dialog"]')!;
    drawer.querySelectorAll<HTMLElement>('nav ul > li > div')[1].click();
    await fixture.whenStable();

    expect(drawer.classList.contains('-translate-x-full')).toBe(true);
  });

  it('deleting the open conversation drops it from the list', async () => {
    const el = fixture.nativeElement as HTMLElement;
    const rail = el.querySelector('.md\\:block')!;
    rail.querySelectorAll<HTMLElement>('nav ul > li > div')[0].click();
    await fixture.whenStable();

    rail.querySelector<HTMLButtonElement>('button[aria-label="Delete conversation"]')!.click();
    await fixture.whenStable();
    const dialog = rail.querySelector<HTMLDialogElement>('dialog')!;
    Array.from(dialog.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Delete')!
      .click();
    await fixture.whenStable();

    expect(rail.querySelector('nav')!.textContent).not.toContain('Vector search');
    expect(rail.querySelector('nav')!.textContent).toContain('Onboarding');
  });
});

describe('ShellComponent (guest)', () => {
  let fixture: ComponentFixture<ShellComponent>;
  let signinRedirect: jasmine.Spy;
  let list: jasmine.Spy;

  beforeEach(async () => {
    localStorage.removeItem('dex.rail.collapsed');
    sessionStorage.removeItem('dex.guest.session');
    signinRedirect = jasmine.createSpy('signinRedirect');
    list = jasmine.createSpy('list').and.returnValue(of({ count: 0, items: [] }));
    const guestAuth = {
      user$: of(null),
      getCurrentUser: () => null,
      getAuthorizationHeaderValue: () => '',
      getDisplayName: () => '',
      getEmail: () => undefined,
      getSubjectId: () => undefined,
      signinRedirect,
      signoutRedirect: () => undefined,
    } as unknown as AuthService;
    await TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: AuthService, useValue: guestAuth },
        { provide: AUTH_SETTINGS, useValue: { authority: 'https://my.indice.gr' } },
        { provide: DexApiService, useValue: { list, delete: () => of(void 0) } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
  });

  it('does not fetch the conversation list without a credential', () => {
    expect(list).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No conversations yet.');
  });

  it('offers sign-in without a guest banner', () => {
    const el = fixture.nativeElement as HTMLElement;
    const main = el.querySelector('header')!.parentElement!;
    const strip = main.querySelector('header')!.nextElementSibling!;
    expect(strip.textContent).not.toContain("You're chatting as a guest.");
    expect(strip.nextElementSibling?.tagName).withContext('sits right above the page').toBe('MAIN');
    expect(strip.querySelector('app-language-switcher button')).withContext('language beside sign in').toBeTruthy();
    expect(main.querySelector('header app-language-switcher button')).withContext('mobile language selection').toBeTruthy();

    const buttons = Array.from(strip.querySelectorAll('button'));
    expect(buttons.some((b) => b.textContent?.trim() === 'Sign up'))
      .withContext('sign up removed')
      .toBeFalse();

    buttons.find((b) => b.textContent?.trim() === 'Sign in')!.click();
    expect(signinRedirect).toHaveBeenCalledWith(jasmine.objectContaining({ location: '/' }));
  });

  it('renders a "G" guest account with Sign in instead of Profile / Sign out', () => {
    const el = fixture.nativeElement as HTMLElement;
    const account = el.querySelector('[role="dialog"] app-sidebar-account')!;
    expect(el.querySelector('.md\\:block app-sidebar-account')?.textContent).toContain('Sign in');
    expect(account.querySelector('img[userpicture], img')).withContext('no picture lookup').toBeNull();
    expect(account.querySelector('[aria-hidden="true"]')!.textContent!.trim()).toBe('G');
    expect(account.textContent).toContain('Guest');
    expect(account.textContent).toContain('Not signed in');
    expect(account.querySelector('a[href="/profile"]')).toBeNull();
    expect(account.textContent).not.toContain('Sign out');
    expect(account.textContent).toContain('Sign in');
    expect(account.textContent).not.toContain('Sign up');
  });

  it('draws the guest avatar in the theme\'s neutral, light letter on dark', () => {
    const unpin = pinColourScheme('light');
    try {
      const letter = (fixture.nativeElement as HTMLElement).querySelector('.md\\:block app-sidebar-account [aria-hidden="true"]')!;
      const style = getComputedStyle(letter);
      expect(style.backgroundColor).toBe(resolveColour('var(--color-neutral)', letter));
      expect(style.color).toBe(resolveColour('var(--color-neutral-content)', letter));
      expect(style.backgroundColor).withContext('not the page\'s grey').not.toBe(resolveColour('var(--color-base-300)', letter));
      const circle = letter.parentElement!.getBoundingClientRect();
      const fill = letter.getBoundingClientRect();
      expect([fill.width, fill.height]).withContext('fills the circle').toEqual([circle.width, circle.height]);
    } finally {
      unpin();
    }
  });
});

/** Sets the theme's switches on <html> and touches `data-theme`, as a theme change does, so brand.ts re-reads them. */
async function setThemeSwitches(switches: Record<string, string | null>): Promise<void> {
  const root = document.documentElement;
  for (const [name, value] of Object.entries(switches)) {
    if (value === null) {
      root.style.removeProperty(name);
    } else {
      root.style.setProperty(name, value);
    }
  }
  root.setAttribute('data-theme', root.getAttribute('data-theme') || 'dex');
  await Promise.resolve();
}

describe('ShellComponent (theme switches)', () => {
  async function createGuestShell(): Promise<HTMLElement> {
    const guestAuth = {
      user$: of(null),
      getCurrentUser: () => null,
      getAuthorizationHeaderValue: () => '',
      getDisplayName: () => '',
      getEmail: () => undefined,
      getSubjectId: () => undefined,
      signinRedirect: () => undefined,
      signoutRedirect: () => undefined,
    } as unknown as AuthService;
    await TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: AuthService, useValue: guestAuth },
        { provide: AUTH_SETTINGS, useValue: { authority: 'https://my.indice.gr' } },
        { provide: DexApiService, useValue: { list: () => of({ count: 0, items: [] }), delete: () => of(void 0) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    localStorage.removeItem('dex.rail.collapsed');
    sessionStorage.removeItem('dex.guest.session');
  });

  afterEach(() => setThemeSwitches({ '--hide-account': null, '--hide-sidebar': null }));

  it('--hide-account drops the account anchor, the guest bar and every sign-in button', async () => {
    await setThemeSwitches({ '--hide-account': 'true' });
    const el = await createGuestShell();

    expect(el.querySelectorAll('app-sidebar').length).withContext('the rail stays').toBe(2);
    expect(el.querySelector('app-sidebar-account')).toBeNull();
    expect(el.textContent).not.toContain("You're chatting as a guest");
    expect(Array.from(el.querySelectorAll('button')).some((b) => b.textContent?.trim() === 'Sign in')).toBeFalse();
    expect(el.querySelector('header button[aria-label="New chat"]')).withContext('takes the sign-in spot').toBeTruthy();
    expect(el.querySelector('header + div app-language-switcher button')).withContext('desktop language remains available').toBeTruthy();
  });

  it('--hide-sidebar drops the rail, its drawer and the burger, and keeps the top bar at every width', async () => {
    await setThemeSwitches({ '--hide-sidebar': 'true' });
    const el = await createGuestShell();

    expect(el.querySelector('app-sidebar')).toBeNull();
    expect(el.querySelector('[role="dialog"]')).toBeNull();
    expect(el.querySelector('button[aria-label="Open conversations"]')).toBeNull();
    const header = el.querySelector('header')!;
    expect(header.classList.contains('md:hidden')).toBeFalse();
    expect(header.querySelector('button[aria-label="New chat"]')).toBeTruthy();
    expect(header.textContent).withContext('the account is a separate switch').toContain('Sign in');
    expect(header.querySelector('app-language-switcher button')).withContext('language stays in the top bar').toBeTruthy();
  });
});
