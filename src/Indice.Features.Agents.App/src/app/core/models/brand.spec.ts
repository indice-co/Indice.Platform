import { pinColourScheme, resolveColour } from '../../../testing/colour-testing';
import { brandLogo, brandLogoAdorner, brandLogoIdle, brandLogoThinking, hideAssistantTagline } from './brand';

const root = document.documentElement;

/** Switches to `theme` with `variables` set on <html>, as a theme change does, so brand.ts re-reads them. */
async function useTheme(theme: string, variables: Record<string, string> = {}): Promise<void> {
  for (const name of ['--app-logo', '--app-logo-idle', '--app-logo-thinking', '--app-logo-adorner', '--brand-accents', '--hide-assistant-tagline']) {
    root.style.removeProperty(name);
  }
  for (const [name, value] of Object.entries(variables)) {
    root.style.setProperty(name, value);
  }
  root.setAttribute('data-theme', theme);
  await Promise.resolve();
}

describe('brand logo', () => {
  afterEach(() => useTheme('dex'));

  it('ships Dex with a mark that idles on the welcome screen and thinks beside the reply being written', async () => {
    await useTheme('dex');

    expect(brandLogo()).toBe('dex-logo.svg');
    expect(brandLogoIdle()).toBe('dex-logo.svg?blink#blink');
    expect(brandLogoThinking()).toBe('dex-logo.svg?thinking#thinking');
  });

  it('gives each state of one image an address of its own, so a browser animates them side by side', async () => {
    await useTheme('acme', { '--app-logo': 'acme.svg#mint', '--app-logo-idle': 'acme.svg?v=2#mint-blink', '--app-logo-thinking': 'acme-busy.gif' });

    expect(brandLogo()).toBe('acme.svg?mint#mint');
    expect(brandLogoIdle()).toBe('acme.svg?v=2&mint-blink#mint-blink');
    expect(brandLogoThinking()).withContext('nothing after # to tell apart').toBe('acme-busy.gif');
    expect(new Set([brandLogo(), brandLogoIdle()].map((logo) => new URL(logo, document.baseURI).href.split('#')[0])).size).toBe(2);
  });

  it('shows the theme SVG in every state for a theme that sets no logo', async () => {
    await useTheme('acme');

    expect(brandLogo()).toBe('acme-logo.svg');
    expect(brandLogoIdle()).toBe('acme-logo.svg');
    expect(brandLogoThinking()).toBe('acme-logo.svg');
  });

  it('shows the still logo in the states a theme leaves out', async () => {
    await useTheme('acme', { '--app-logo': 'acme.svg', '--app-logo-thinking': 'acme-busy.gif' });

    expect(brandLogo()).toBe('acme.svg');
    expect(brandLogoIdle()).toBe('acme.svg');
    expect(brandLogoThinking()).toBe('acme-busy.gif');
  });

  it('has an adorner for the mark only when a theme names one', async () => {
    await useTheme('dex');
    expect(brandLogoAdorner()).withContext('dex').toBe('');

    await useTheme('dex', { '--app-logo-adorner': 'adorner-santa-hat.svg' });
    expect(brandLogoAdorner()).toBe('adorner-santa-hat.svg');

    await useTheme('acme');
    expect(brandLogoAdorner()).withContext('another theme').toBe('');
  });

  it('takes a logo path written as a CSS string, as a theme writes its assistant name', async () => {
    await useTheme('acme', { '--app-logo': '"acme.svg"', '--app-logo-idle': "'acme.svg#blink'", '--app-logo-adorner': '"adorner-santa-hat.svg"' });

    expect(brandLogo()).toBe('acme.svg');
    expect(brandLogoIdle()).toBe('acme.svg?blink#blink');
    expect(brandLogoThinking()).toBe('acme.svg');
    expect(brandLogoAdorner()).toBe('adorner-santa-hat.svg');
  });

  it('shows the assistant tagline unless a theme hides it', async () => {
    await useTheme('dex');
    expect(hideAssistantTagline()).toBeFalse();

    await useTheme('acme', { '--hide-assistant-tagline': 'true' });
    expect(hideAssistantTagline()).toBeTrue();
  });

  it('mirrors the brand accents switch onto <html>: on for Dex, off unless a theme asks for it', async () => {
    await useTheme('dex');
    expect(root.hasAttribute('data-brand-accents')).withContext('dex').toBeTrue();

    await useTheme('acme');
    expect(root.hasAttribute('data-brand-accents')).withContext('a theme without the switch').toBeFalse();

    await useTheme('acme', { '--brand-accents': 'true' });
    expect(root.hasAttribute('data-brand-accents')).withContext('a theme with the switch').toBeTrue();
  });
});

describe('Dex colour variants', () => {
  /** A token of the active theme, as written in the stylesheet. */
  const token = (name: string) => getComputedStyle(root).getPropertyValue(name).trim().toLowerCase();

  type Pair = [light: string, dark: string];
  const GRAPHITE: Pair = ['#17171c', '#17171c'];
  const WHITE: Pair = ['#ffffff', '#ffffff'];
  const same = (colour: string): Pair => [colour, colour];

  // [theme, the fragment its mark is addressed with, accent, send arrow fill, send arrow icon]
  const variants: [string, string, Pair, Pair, Pair][] = [
    ['dex', '', ['#4a6800', '#c8f031'], same('#c8f031'), GRAPHITE],
    ['dex-lime', '', ['#4a6800', '#c8f031'], same('#c8f031'), GRAPHITE],
    ['dex-sun', 'sun', ['#8a5a00', '#ffd23f'], same('#ffd23f'), GRAPHITE],
    ['dex-coral', 'coral', ['#c03a1c', '#ff8266'], same('#ff6b4a'), GRAPHITE],
    ['dex-mint', 'mint', ['#0a7559', '#2dd4a7'], same('#2dd4a7'), GRAPHITE],
    ['dex-iris', 'iris', ['#6d4aff', '#a48bff'], same('#6d4aff'), WHITE],
    ['dex-ink', 'ink', ['#29292d', '#ececee'], ['#17171c', '#ececee'], ['#ffffff', '#17171c']],
    ['dex-chalk', 'chalk', ['#29292d', '#ececee'], ['#17171c', '#ffffff'], ['#ffffff', '#17171c']],
  ];
  const colours = (...values: string[]) => values.map((value) => resolveColour(value));

  afterEach(() => useTheme('dex'));

  for (const [theme, colour, accent, fill, icon] of variants) {
    it(`${theme} keeps the Dex tokens and brings its own accent, send arrow, mark and favicon`, async () => {
      await useTheme(theme);

      for (const [index, scheme] of (['light', 'dark'] as const).entries()) {
        const unpin = pinColourScheme(scheme);
        try {
          expect(colours('var(--color-primary)', 'var(--color-base-200)'))
            .withContext(`${scheme}: shared with dex`)
            .toEqual(colours(['#29292d', '#ececee'][index], ['#fafafb', '#18181b'][index]));
          expect(colours('var(--color-accent)', 'var(--brand-bg)', 'var(--brand-content)'))
            .withContext(scheme)
            .toEqual(colours(accent[index], fill[index], icon[index]));
        } finally {
          unpin();
        }
      }
      expect(token('--radius-box')).toBe('1rem');
      expect(getComputedStyle(root).colorScheme).withContext('follows the system unless pinned').toBe('light dark');
      expect(root.hasAttribute('data-brand-accents')).toBeTrue();
      const state = (name: string) => (colour ? `dex-logo.svg?${colour}-${name}#${colour}-${name}` : `dex-logo.svg?${name}#${name}`);
      expect(brandLogo()).toBe(colour ? `dex-logo.svg?${colour}#${colour}` : 'dex-logo.svg');
      expect(brandLogoIdle()).toBe(state('blink'));
      expect(brandLogoThinking()).toBe(state('thinking'));
      const favicon = await fetch(`${theme}-logo.svg`);
      expect(favicon.ok && (await favicon.blob()).type).withContext(`${theme}-logo.svg`).toBe('image/svg+xml');
    });
  }
});
