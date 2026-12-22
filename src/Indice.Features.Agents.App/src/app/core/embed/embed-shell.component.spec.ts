import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { AuthGuestService } from '../auth/auth-guest.service';
import { ConversationsStore } from '../services/conversations.store';
import { EmbedBridgeService, WidgetDisplay } from './embed-bridge.service';
import { EmbedShellComponent } from './embed-shell.component';
import { provideTranslateTesting } from '../../../testing/translate-testing';

/** Sets a theme switch on <html> and touches `data-theme`, as a theme change does, so brand.ts re-reads it. */
async function setThemeSwitch(name: string, value: string | null): Promise<void> {
  const root = document.documentElement;
  if (value === null) {
    root.style.removeProperty(name);
  } else {
    root.style.setProperty(name, value);
  }
  root.setAttribute('data-theme', root.getAttribute('data-theme') || 'dex');
  await Promise.resolve();
}

describe('EmbedShellComponent', () => {
  let fixture: ComponentFixture<EmbedShellComponent>;
  let display: ReturnType<typeof signal<WidgetDisplay | null>>;
  let setDisplay: jasmine.Spy;

  beforeEach(async () => {
    // Without the conversation rail the header is all there is to render.
    await setThemeSwitch('--hide-sidebar', 'true');
    display = signal<WidgetDisplay | null>(null);
    setDisplay = jasmine.createSpy('setDisplay');
    await TestBed.configureTestingModule({
      imports: [EmbedShellComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideTranslateTesting(),
        { provide: EmbedBridgeService, useValue: { framed: true, display, setDisplay, close: () => undefined } },
        { provide: ConversationsStore, useValue: { startNew: () => undefined, refresh: () => undefined } },
        { provide: AuthGuestService, useValue: { isActive: false } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(EmbedShellComponent);
    await fixture.whenStable();
  });

  afterEach(() => setThemeSwitch('--hide-sidebar', null));

  /** The header's layout button, whichever way it currently points. */
  const layoutButton = () =>
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(
      'button[aria-label="Expand chat"], button[aria-label="Shrink chat"]',
    );

  async function show(value: WidgetDisplay): Promise<void> {
    display.set(value);
    await fixture.whenStable();
  }

  it('offers to shrink the drawer to the panel, and to expand the panel to the drawer', async () => {
    expect(layoutButton()).withContext('before the hosting page has said how the chat is shown').toBeNull();

    await show({ mode: 'drawer', resizable: true });
    expect(layoutButton()!.getAttribute('aria-label')).toBe('Shrink chat');
    layoutButton()!.click();
    expect(setDisplay).toHaveBeenCalledOnceWith('panel');

    await show({ mode: 'panel', resizable: true });
    expect(layoutButton()!.getAttribute('aria-label')).toBe('Expand chat');
    layoutButton()!.click();
    expect(setDisplay).toHaveBeenCalledWith('drawer');
  });

  it('offers no layout button on a phone, where both layouts fill the screen', async () => {
    await show({ mode: 'drawer', resizable: false });

    expect(layoutButton()).toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector('button[aria-label="Close chat"]')).toBeTruthy();
  });
});
