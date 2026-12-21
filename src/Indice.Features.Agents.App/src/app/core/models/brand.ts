import { computed, signal } from '@angular/core';

import { parseCssFlag, settings } from './settings';

const root = document.documentElement;
const readTheme = () => root.dataset['theme'] || 'dex';
const theme = signal(settings.theme);
// On/off switches a theme sets next to its colours, e.g. `--hide-sidebar: true;` in its `[data-theme]` block.
const readFlag = (name: string) => parseCssFlag(getComputedStyle(root).getPropertyValue(name));
const accountHidden = signal(readFlag('--hide-account'));
const sidebarHidden = signal(readFlag('--hide-sidebar'));
const welcomeLogoHidden = signal(readFlag('--hide-welcome-logo'));
export const hideWelcomeLogo = welcomeLogoHidden.asReadonly();

/** The active daisyUI theme — `<html data-theme>`, set by the host (`AgentsUIOptions.Theme`) and followed when it changes at runtime. */
export const brandTheme = theme.asReadonly();

/** Display name of the assistant — `AgentsUIOptions.AssistantName` on the host, `Dex` by default. */
export const assistantName = settings.assistant_name;

// `--app-logo` is the still mark; `--app-logo-idle` and `--app-logo-thinking` are optional animated versions of it.
const readAppLogo = (state = '') => getComputedStyle(root).getPropertyValue(`--app-logo${state}`).trim();
const appLogo = signal(readAppLogo());
const appLogoIdle = signal(readAppLogo('-idle'));
const appLogoThinking = signal(readAppLogo('-thinking'));
const themeLogo = computed(() => `${theme()}-logo.svg`);

/** The mark at rest, shown beside finished replies: `--app-logo` in the theme, else its `{theme}-logo.svg`. */
export const brandLogo = computed(() => appLogo() || themeLogo());

/** The mark while the assistant waits for a question (the welcome screen): `--app-logo-idle`, else the mark at rest. */
export const brandLogoIdle = computed(() => appLogoIdle() || brandLogo());

/** The mark while a reply is being written: `--app-logo-thinking`, else the mark at rest. */
export const brandLogoThinking = computed(() => appLogoThinking() || brandLogo());

/** `--hide-account: true` in the theme: no account anchor in the rail, and no guest bar or sign-in button. */
export const hideAccount = accountHidden.asReadonly();

/** `--hide-sidebar: true` in the theme: no conversation rail (nor its drawer and burger); the top bar then shows at every width. */
export const hideSidebar = sidebarHidden.asReadonly();

const syncFavicon = () => document.querySelector('link[rel="icon"]')?.setAttribute('href', themeLogo());

// `--brand-accents: true` in the theme: mirrored onto <html>, where the accent rules in styles.css are keyed on it.
const syncBrandAccents = () => root.toggleAttribute('data-brand-accents', readFlag('--brand-accents'));

// The startup theme may differ from the one the host rendered the favicon for (session storage / `?uitheme=`).
syncFavicon();
syncBrandAccents();

// A theme switch is a brand switch: follow the attribute and keep the favicon on the same mark.
new MutationObserver(() => {
  theme.set(readTheme());
  appLogo.set(readAppLogo());
  appLogoIdle.set(readAppLogo('-idle'));
  appLogoThinking.set(readAppLogo('-thinking'));
  accountHidden.set(readFlag('--hide-account'));
  sidebarHidden.set(readFlag('--hide-sidebar'));
  welcomeLogoHidden.set(readFlag('--hide-welcome-logo'));
  syncFavicon();
  syncBrandAccents();
}).observe(root, { attributes: true, attributeFilter: ['data-theme'] });
