import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ChatComposerComponent } from './chat-composer.component';
import { AgentInfo } from '../../core/services/dex-api.service';
import { pinColourScheme, resolveColour } from '../../../testing/colour-testing';
import { provideTranslateTesting } from '../../../testing/translate-testing';

const SPARKLES = 'M12 3c.5 3.8 2.7 6 6.5 6.5-3.8.5-6 2.7-6.5 6.5-.5-3.8-2.7-6-6.5-6.5C9.3 9 11.5 6.8 12 3z';
const BOOK = 'M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2zM22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z';
const GEAR = 'M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z';
const FALLBACK = 'M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z';

function agent(name: string, description: string, icon?: string): AgentInfo {
  return new AgentInfo({ name, description, inputContentTypes: [], outputContentTypes: [], icon });
}

const AGENTS = [
  agent('auto', 'Discovers user intent and routes it', 'sparkles'),
  agent('knowledge', 'Answers from a knowledge base', 'book'),
];

describe('ChatComposerComponent flow picker', () => {
  let fixture: ComponentFixture<ChatComposerComponent>;
  let unpinColourScheme: () => void;

  beforeEach(() => (unpinColourScheme = pinColourScheme('light')));
  afterEach(() => unpinColourScheme());

  async function mount(agents: AgentInfo[]): Promise<HTMLElement> {
    fixture.componentRef.setInput('agents', agents);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function glyphs(el: HTMLElement): (string | null)[] {
    return Array.from(el.querySelectorAll('dialog li > button > svg path')).map((p) =>
      p.getAttribute('d'),
    );
  }

  function triggerGlyph(el: HTMLElement): string | null {
    return el.querySelector('button[aria-label="Select mode"] svg path')!.getAttribute('d');
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ChatComposerComponent],
      providers: [provideZonelessChangeDetection(), provideTranslateTesting()],
    }).compileComponents();
    fixture = TestBed.createComponent(ChatComposerComponent);
  });

  it('resolves each advertised icon token to its glyph', async () => {
    expect(glyphs(await mount([...AGENTS, agent('operator', 'Handles cases', 'gear')]))).toEqual([SPARKLES, BOOK, GEAR]);
  });

  it('falls back for a token the client does not know', async () => {
    const el = await mount([agent('research', 'Deep multi-step research', 'telescope')]);
    expect(glyphs(el)).toEqual([FALLBACK]);
  });

  it('falls back for an agent advertising no icon at all', async () => {
    // Also the pre-regen state: the generated client drops `icon` off the wire.
    const el = await mount([agent('knowledge', 'Answers from a knowledge base')]);
    expect(glyphs(el)).toEqual([FALLBACK]);
  });

  it('follows the active flow on the trigger across a pick', async () => {
    const el = await mount(AGENTS);
    expect(triggerGlyph(el)).withContext('defaults to the first agent').toBe(SPARKLES);

    el.querySelector<HTMLButtonElement>('[aria-label="Select mode"]')!.click();
    expect(el.querySelector('dialog')!.open).toBeTrue();
    el.querySelectorAll<HTMLButtonElement>('dialog li > button')[1].click();
    await fixture.whenStable();
    expect(el.querySelector('dialog')!.open).toBeFalse();

    expect(triggerGlyph(el)).toBe(BOOK);
    expect(el.querySelector('button[aria-label="Select mode"]')!.textContent).toContain('knowledge');
  });

  it('keeps the two-row layout: icon beside a name row and a description row', async () => {
    const el = await mount(AGENTS);
    const items = el.querySelectorAll('dialog li > button');
    expect(items.length).toBe(2);

    items.forEach((item, i) => {
      const rows = item.querySelector('span.flex-col')!;
      const [nameRow, descRow] = Array.from(rows.children);
      expect(nameRow.textContent!.trim()).toContain(AGENTS[i].name);
      expect(descRow.textContent!.trim()).toBe(AGENTS[i].description);
      // The glyph is a sibling of the text block, so it sits beside both rows.
      expect(item.querySelector(':scope > svg')).toBeTruthy();
    });
  });

  it('marks the active flow for assistive tech', async () => {
    const el = await mount(AGENTS);
    const items = el.querySelectorAll('dialog li > button');
    expect(items[0].getAttribute('aria-current')).toBe('true');
    expect(items[1].getAttribute('aria-current')).toBeNull();
  });

  it('uses a bottom sheet in compact chat and a bounded panel in wide chat', async () => {
    const el = await mount(AGENTS);
    el.style.cssText = 'display:block;container-type:inline-size;width:360px';
    const picker = el.querySelector('dialog')!;
    el.querySelector<HTMLButtonElement>('[aria-label="Select mode"]')!.click();
    expect(picker.getBoundingClientRect().bottom).toBeCloseTo(window.innerHeight, 0);
    el.style.width = '640px';
    const panel = picker.getBoundingClientRect();
    expect(panel.width).toBeLessThan(400);
    expect(panel.height).toBeGreaterThan(44);
    expect(panel.top).toBeGreaterThanOrEqual(0);
    expect(panel.bottom).toBeLessThanOrEqual(window.innerHeight);
    picker.close();
  });

  /** The send arrow's fill and icon colour, as the button resolves them. */
  function sendColours(el: HTMLElement): string[] {
    const send = el.querySelector('button[aria-label="Send message"]')!;
    return ['var(--btn-color)', 'var(--btn-fg)'].map((colour) => resolveColour(colour, send));
  }

  async function type(el: HTMLElement, text: string): Promise<void> {
    const input = el.querySelector('textarea')!;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  /** Overrides the theme's brand accents switch on <html> and touches `data-theme`, so brand.ts re-reads it. */
  async function setBrandAccents(value: string | null): Promise<void> {
    const root = document.documentElement;
    if (value === null) {
      root.style.removeProperty('--brand-accents');
    } else {
      root.style.setProperty('--brand-accents', value);
    }
    root.setAttribute('data-theme', root.getAttribute('data-theme') || 'dex');
    await Promise.resolve();
  }

  it('fills the send arrow with the brand colour once there is something to send', async () => {
    const el = await mount(AGENTS);
    expect(sendColours(el)).withContext('nothing to send').toEqual(['rgb(41, 41, 45)', 'rgb(255, 255, 255)']);

    await type(el, 'Hello');
    expect(sendColours(el)).toEqual(['rgb(200, 240, 49)', 'rgb(23, 23, 28)']);
    // Only the welcome composer takes the accent border; the one pinned under a thread keeps the neutral one.
    expect(getComputedStyle(el.querySelector('textarea')!.parentElement!).borderTopColor).toBe('rgb(229, 229, 231)');

    pinColourScheme('dark');
    expect(sendColours(el)).withContext('on the dark page').toEqual(['rgb(200, 240, 49)', 'rgb(23, 23, 28)']);
  });

  it('keeps the send arrow in the primary colour for a theme without brand accents', async () => {
    await setBrandAccents('false');
    try {
      const el = await mount(AGENTS);
      await type(el, 'Hello');
      expect(sendColours(el)).toEqual(['rgb(41, 41, 45)', 'rgb(255, 255, 255)']);

      pinColourScheme('dark');
      expect(sendColours(el)).withContext('on the dark page').toEqual(['rgb(236, 236, 238)', 'rgb(24, 24, 27)']);
    } finally {
      await setBrandAccents(null);
    }
  });

  it('outlines the welcome composer in the accent colour', async () => {
    fixture.componentRef.setInput('centered', true);
    const el = await mount(AGENTS);
    const surface = el.querySelector('textarea')!.parentElement!;
    // The border colour eases in; read the colour it settles on.
    surface.style.transition = 'none';
    expect(getComputedStyle(surface).borderTopColor).toBe('rgb(74, 104, 0)');
  });

  it('forms a capsule for short desktop input and caps the curve as it grows', async () => {
    const el = await mount(AGENTS);
    el.style.cssText = 'display:block;container-type:inline-size;width:768px;--radius-box:1rem';
    const input = el.querySelector('textarea')!;
    const surface = input.parentElement!;
    const radius = parseFloat(getComputedStyle(surface).borderTopLeftRadius);
    expect(radius).toBeGreaterThanOrEqual(surface.offsetHeight / 2);
    el.style.width = '390px';
    expect(surface.offsetHeight).toBeGreaterThan(radius * 2);
    el.style.setProperty('--radius-box', '8px');
    expect(getComputedStyle(surface).borderTopLeftRadius).toBe('16px');
  });

  it('stacks compact controls and keeps long names inside the inline desktop toolbar', async () => {
    const el = await mount([agent('Operator'.repeat(12), 'Πώς μπορείς να με βοηθήσεις;')]);
    el.style.cssText = 'display:block;container-type:inline-size';
    const input = el.querySelector('textarea')!;
    const trigger = el.querySelector<HTMLButtonElement>('[aria-label="Select mode"]')!;
    const send = el.querySelector<HTMLButtonElement>('[aria-label="Send message"]')!;
    expect(el.textContent).not.toContain('0/2000');
    input.value = 'α'.repeat(1999);
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(el.textContent).toContain('1999/2000');
    for (const width of [320, 360, 390, 400, 430, 671, 672, 768, 1024, 1440]) {
      el.style.width = `${width}px`;
      const box = input.getBoundingClientRect();
      const mode = trigger.getBoundingClientRect();
      const action = send.getBoundingClientRect();
      if (width < 672) {
        expect(box.width).toBeGreaterThanOrEqual(width - (width < 512 ? 54 : 70));
        expect(mode.top).toBeGreaterThanOrEqual(box.bottom);
      } else {
        expect(box.width).toBeGreaterThan(300);
        expect(mode.left).toBeGreaterThanOrEqual(box.right);
        expect(action.bottom).toBeCloseTo(box.bottom, 0);
      }
      expect(action.right).toBeLessThanOrEqual(input.parentElement!.getBoundingClientRect().right);
      expect(el.scrollWidth).toBeLessThanOrEqual(width);
    }
  });
});
