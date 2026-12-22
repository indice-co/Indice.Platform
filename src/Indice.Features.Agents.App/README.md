# IndiceDexApp

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 20.3.6.

## Chat appearance

Free-text workflow questions use a compact inline field. Press Enter or select the circular Send answer arrow to reply.

Feedback controls stay visible below rateable replies. Expanding Sources shows each citation's final heading first, with the parent path below it. Rows with a source URL open in a new tab.

Phones use the conversation drawer. At 48rem the compact rail opens that drawer without shrinking chat. From 64rem the desktop rail expands inline and remembers its own collapsed preference. Search opens the field; History clears the filter and shows recents.

Dex uses graphite actions with one accent (`--color-accent`), the lime of its mark made dark or light enough to read as text, which colours inline code, link underlines and syntax highlights. The optional `--sidebar-bg`, `--user-message-bg` and `--user-message-content` variables fall back to daisyUI base-100, primary and primary-content respectively.

The UI font is Commissioner and the code font is JetBrains Mono. Both come from Google Fonts, loaded by the two `index.html` pages: this app's and the host's in `Indice.Features.Agents.UI/browser`. Both include Greek. Keep that true when changing a font: without it Greek text falls back to the system font, and every line that mixes Greek and Latin words mixes two typefaces.

Reply text is 0.95rem, the size of the visitor's own messages, with relaxed line spacing. Inline code is a small pill tinted with the accent, and a link keeps the text colour and is underlined in the accent.

The Dex themes follow the system's light or dark preference: every colour of theirs in `src/styles.css` is a `light-dark()` pair. To pin one scheme, set `color-scheme` on the theme from a host stylesheet, for example `[data-theme='dex'] { color-scheme: light; }`. Other themes have the one palette they define.

The in-app mark is `dex-logo.svg`: the two slashes of the INDICE favicon, read as eyes, on a lime badge. The part of its address after `#` picks a colour (`lime`, `sun`, `coral`, `mint`, `iris`, `ink` or `chalk`), a state (`blink` or `thinking`) or both, for example `dex-logo.svg#mint-blink`. `blink` is the idle state: the eyes blink at an uneven pace and now and then look around or squint. `thinking` moves them from side to side, as when reading. Nothing moves when the system asks for reduced motion.

A theme chooses its mark with three variables in its `[data-theme]` rule. Use a bare image path, not `url()`.

| Variable | Where it shows | Without it | Dex |
|---|---|---|---|
| `--app-logo` | Beside finished replies | `{theme}-logo.svg` | `dex-logo.svg` |
| `--app-logo-idle` | The welcome screen | The `--app-logo` image | `dex-logo.svg#blink` |
| `--app-logo-thinking` | Beside the reply being written | The `--app-logo` image | `dex-logo.svg#thinking` |

A browser keeps one copy of an image per address, the part after `#` aside, and animates none of them once a page shows the image in two states. So the app asks for each state under an address of its own, by repeating the state as a query: `dex-logo.svg?thinking#thinking`. A page of yours that shows two states of the mark needs the same.

Other marks that ship with the app are `dex-original-logo.svg` (the robot on a red badge), `dex-original-logo.svg#mark` (the robot in monochrome) and the candidates in `public/logo-alternatives/`. That folder is where the mark was chosen: its `README.md` records what was designed and why, and it can be deleted.

The favicon of a theme is its `{theme}-logo.svg`, so `dex-logo.svg` for Dex. The widget launcher shows the idle mark (`dex-logo.svg?blink#blink`, its own copy, so it keeps moving on a page that shows `dex-logo.svg` too), or `{theme}-logo.svg` when the widget is given a theme. `dex-logo.png` is a PNG copy of the mark that the app itself does not use.

A theme can lay a seasonal image over its mark with a fourth variable, `--app-logo-adorner`, again a bare image path. A Santa hat, `adorner-santa-hat.svg`, ships with the app, so a host turns it on with one rule in its own stylesheet:

```css
[data-theme^='dex'] { --app-logo-adorner: adorner-santa-hat.svg; }
```

The adorner shows over the mark on the welcome screen and beside replies. It never moves or resizes the mark: it is drawn on a canvas twice the mark and centred on it, so it can hang outside. An image made for it is a square whose middle half, in each direction, is where the mark sits. The browser-tab icon is a single image and stays without one.

The widget launcher sits on the embedding page, which cannot see the theme. That page asks for the adorner in its own CSS, with a path on the Dex host: `:root { --agents-widget-adorner: adorner-santa-hat.svg; }`. The launcher stays where it is, and the adorner is hidden while the chat is open.

Dex also turns on brand accents, with `--brand-accents: true;` in its theme. Themes without the switch look as before.

| Where | Colour with brand accents |
|---|---|
| The send arrow, in the composer and in the inline answer field | `--brand-bg` with `--brand-content` on it (lime and graphite in Dex), or `--color-accent` and `--color-accent-content` in a theme that sets neither |
| One word of the welcome heading | `--color-accent` |
| The border of the welcome composer | `--color-accent` |
| The progress dots while a reply starts | `--color-accent` |

The accented word of the heading comes from the `chat.heroAccent` translation, which must appear in `chat.hero` exactly as written (`help` in English). A language whose heading does not contain it has no accented word.

Dex comes in seven colours, each a theme of its own. Pick one like any other theme: `AgentsUIOptions.Theme` on the host, `?uitheme=dex-coral` in the address, or `data-theme` on the widget script.

| Theme | Mark | Accent on the light page | Accent on the dark page |
|---|---|---|---|
| `dex`, `dex-lime` | Lime `#c8f031` | `#4a6800` | `#c8f031` |
| `dex-sun` | Yellow `#ffd23f` | `#8a5a00` | `#ffd23f` |
| `dex-coral` | Coral `#ff6b4a` | `#c03a1c` | `#ff8266` |
| `dex-mint` | Mint `#2dd4a7` | `#0a7559` | `#2dd4a7` |
| `dex-iris` | Violet `#6d4aff`, white eyes | `#6d4aff` | `#a48bff` |
| `dex-ink` | Graphite `#17171c`, white eyes | `#29292d` | `#ececee` |
| `dex-chalk` | White, graphite eyes | `#29292d` | `#ececee` |

The send arrow has the mark's colour, with a graphite arrow on it (white on iris). Ink and chalk are the exceptions: their send arrow is graphite on the light page, and light grey (ink) or white (chalk) on the dark one.

The variants live in `src/styles.css`. A rule for `dex` and every theme named `dex-…` holds the shared tokens, and each variant overrides only `--color-accent`, `--brand-bg`, `--brand-content` and the three `--app-logo` variables. A host can add its own in the same way: a `[data-theme='dex-acme']` rule with those variables, plus a `dex-acme-logo.svg` for the favicon. Each built-in variant has its `{theme}-logo.svg` in `public/`: the still mark in that colour.

At a chat width of 42rem or more the composer places actions beside the input. Narrower layouts keep the full-width input above the controls. The composer uses twice the theme box radius (up to 2rem) so a single line forms a capsule in Dex without over-rounding longer messages.

The composer, prompts and mode picker inherit the active daisyUI theme's colours and `--radius-box`, `--radius-field` and `--radius-selector`. The sidebar and the top bar show the assistant's name without a logo; the mark appears on the welcome screen and beside each reply. In the sidebar the name is followed by a lighter "AI" that says what it is, as in "Dex AI" (the `sidebar.tagline` translation). Set `--hide-assistant-tagline: true;` in the theme's `[data-theme]` rule to show the name alone, and `--hide-welcome-logo: true;` to omit the welcome mark (for example, when the canvas already has a watermark).

The widget shows the chat in a frame on the embedding page, outside the chat iframe's control. From 640 px up it opens as a drawer: the full height of the page at its side, over the page and without a backdrop, so the page stays usable. The drawer takes a third of the width, between 400 and 520 px; set `--agents-widget-width` on the embedding page to change that. With `data-display="panel"` on the script tag it opens as a floating panel above the launcher instead, 400 by 640 px, whose `20px` corners `--agents-widget-radius` overrides.

A button in the chat header switches between the drawer and the panel, and the visitor's choice holds for the rest of the browser session. Below 640 px the chat fills the screen either way, with square corners and no switch button. While it is open there, the page behind it does not scroll; beside the drawer and the panel it stays scrollable.

## Localization startup

The app waits for the selected language and English fallback translations before rendering. If either request fails, startup reports an error instead of displaying translation keys; refresh to retry. A failed language switch keeps the previous language.

For an embedded widget, set its initial UI language with a two-letter code supported by the Dex host:

```html
<script src="https://your-dex-host/widget.js" data-language="el" async></script>
```

The configured language takes precedence over a previously saved full-page preference each time the widget loads. Visitors can switch languages while it is open; this does not change the full-page preference and the configured default is used again on reload. Without `data-language`, the existing language selection behavior is unchanged. Set `data-label` separately to localize the launcher tooltip and accessible label. An unsupported language may prevent translations from loading.

Run `npm run test:widget` to test the widget loader; run `npm test` for the Angular tests.

## Development server

To start a local development server, run:

```bash
ng serve
```

Once the server is running, open your browser and navigate to `http://localhost:4200/`. The application will automatically reload whenever you modify any of the source files.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Karma](https://karma-runner.github.io) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

For end-to-end (e2e) testing, run:

```bash
ng e2e
```

Angular CLI does not come with an end-to-end testing framework by default. You can choose one that suits your needs.

## Additional Resources

For more information on using the Angular CLI, including detailed command references, visit the [Angular CLI Overview and Command Reference](https://angular.dev/tools/cli) page.
