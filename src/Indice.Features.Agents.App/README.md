# IndiceDexApp

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 20.3.6.

## Chat appearance

At a chat width of 42rem or more the composer places actions beside the input. Narrower layouts keep the full-width input above the controls. The composer uses twice the theme box radius (up to 2rem) so a single line forms a capsule in Dex without over-rounding longer messages.

The composer, prompts and mode picker inherit the active daisyUI theme's colours and `--radius-box`, `--radius-field` and `--radius-selector`. Set `--hide-welcome-logo: true;` in the theme's `[data-theme]` rule to omit the welcome mark without hiding the header logo (for example, when the canvas already has a watermark).

The floating panel lives outside the chat iframe. Set `--agents-widget-radius` on the embedding page to override its default `20px` corners. Full-screen panels have square corners.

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
