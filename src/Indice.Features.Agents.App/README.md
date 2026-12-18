# IndiceDexApp

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 20.3.6.

## Chat appearance

Free-text workflow questions use a compact inline field. Press Enter or select the circular Send answer arrow to reply.

Feedback controls stay visible below rateable replies. Expanding Sources shows each citation's final heading first, with the parent path below it. Rows with a source URL open in a new tab.

Phones use the conversation drawer. At 48rem the compact rail opens that drawer without shrinking chat. From 64rem the desktop rail expands inline and remembers its own collapsed preference. Search opens the field; History clears the filter and shows recents.

Dex uses graphite actions with an iris accent (`--color-accent`), which colours the logo visor, inline code, link hover and syntax highlights. The in-app mark is `dex-logo.svg`: a graphite badge with a white robot and an iris visor. Set `--app-logo` to another image to change it, for example one of the candidates in `public/logo-alternatives/` (open `preview.html` there to compare the recolours of the robot, or `concepts.html` for the new `concept-*.svg` marks, shown in a mock of the app with a choice of theme palettes; the flat `concept-eyes*.svg` marks take a colour and a state from the address, for example `concept-eyes.svg#mint-blink`), `dex-original-logo.svg` (red badge) or `dex-original-logo.svg#mark` (monochrome). Use a bare image path, not `url()`. Without it, the usual theme PNG is used. The favicon and the widget launcher use the same mark: `dex-logo.png` is rendered from `dex-logo.svg`, so re-render it whenever the SVG changes. `logo-alternatives` is a working folder for choosing a mark and can be deleted once one is picked; its own `README.md` records what was designed and why. The optional `--sidebar-bg`, `--user-message-bg` and `--user-message-content` variables fall back to daisyUI base-100, primary and primary-content respectively.

At a chat width of 42rem or more the composer places actions beside the input. Narrower layouts keep the full-width input above the controls. The composer uses twice the theme box radius (up to 2rem) so a single line forms a capsule in Dex without over-rounding longer messages.

The composer, prompts and mode picker inherit the active daisyUI theme's colours and `--radius-box`, `--radius-field` and `--radius-selector`. The sidebar and the top bar show the assistant's name without a logo; the mark appears on the welcome screen and beside each reply. Set `--hide-welcome-logo: true;` in the theme's `[data-theme]` rule to omit the welcome mark (for example, when the canvas already has a watermark).

The floating panel lives outside the chat iframe. Set `--agents-widget-radius` on the embedding page to override its default `20px` corners. Full-screen panels have square corners.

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
