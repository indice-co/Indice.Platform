# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased] - next major
### Changed (palettes and icons, breaking)
- **New palettes per theme.** Every built-in theme has its own colours and hero artwork: `split` Aurora (violet, the
  `:root` default), `minimal` Mint (emerald), `columns` Sunset (burnt orange) and `panel` Ocean (cobalt). The hero
  artwork is SVG (`wwwroot/img/backgrounds/aurora.svg`, `mint.svg`, `sunset.svg`, `ocean.svg`); the minimal theme gets a
  soft mesh page background and the panel theme a deep blue gradient page.
- New primary tokens `--idui-color-primary`, `-primary-hover`, `-on-primary` (Sass `$color-primary`, `$color-primary-hover`,
  `$color-on-primary`) and derived `--idui-color-primary-soft`, `-primary-soft-hover`, `-primary-border` and
  `--idui-shadow-primary`. Primary buttons, links, checkboxes, focus rings, active navigation, dropdown items and badges
  now use the primary colour instead of ink. `--idui-color-focus` and `--idui-shadow-focus` follow the primary.
- MFA methods, choice lists, the service deck and security methods show their icon in a tinted chip (`m.icon-chip`).
- **Breaking:** the default hero image is no longer `img/hero.jpg` (still shipped). Hosts that replaced the file at that path
  must now set `--idui-hero-image`. Theme palettes are scoped to `:root[data-theme='name']`, so host colour overrides
  on `:root` only apply to the split theme; override the other themes on the same selector.
- **Breaking:** Font Awesome is removed (stylesheet link, npm packages and `lib/font-awesome` / `lib/@fortawesome`). Icons are Lucide, rendered
  by the new `<icon name="..." />` tag helper from a build-time sprite (`lib/lucide/sprite.svg`). `IdentityUIIcons`
  maps MFA methods to icons (Viber uses `message-circle`, Lucide has no brand icons). Pages that override views and use
  `fa-*` classes must switch to `<icon>` or ship Font Awesome themselves. Component CSS now targets `.icon` instead of `i`.
- **Breaking:** removed the unused legacy images `img/mfa/*`, `img/icons/*`, `img/reveal.svg`, `img/reveal-hide.svg`,
  `img/eye.svg`, `img/view-on.svg` and `img/view-off.svg`. The password reveal and password rules use Lucide glyphs as CSS masks.
- The MFA onboarding view model binds `iconHref` (sprite URL) instead of `iconClass`.
- **Breaking:** the header shows the IAM logo, `img/identity-logo.svg` (and `img/identity-logo-dark-bg.svg` on image or dark
  headers), for every language instead of `img/logo[.el].svg` / `img/logo-dark-bg[.el].svg`. Hosts that rebranded the
  header by replacing the old files must ship theirs at the new paths. The old files are still shipped and the page heading
  image still uses `img/logo[.el].svg`.
### Added (profile edit pages)
- New **Edit profile details** page `/ChangeProfileDetails` (`/manage/profile/details`, `BaseChangeProfileDetailsModel`,
  input `ProfileDetailsInputModel` with `ProfileDetailsInputModelValidator`, view model `ProfileDetailsViewModel`). Besides
  the existing profile fields it lists every claim type marked `UserEditable` (not auto generated and not managed by
  another page) with an input that matches its value type. `Required` and `Rule` are validated on the server and only
  changed values are saved. It uses the `manage/profile` rate limiter policy.
- New **Edit preferences** page `/ChangePreferences` (`/manage/preferences`, `BaseChangePreferencesModel`) for the
  preferred language. Only cultures in `RequestLocalizationOptions.SupportedCultures` are accepted; the page is not
  available when none are configured.
- `ProfileViewModel.Claims` (`ProfileClaimViewModel`) with the user editable claims shown on `/Profile`.
- New labels `ChangeProfileDetails_*`, `ChangePreferences_*`, `Profile_NotSet`, `Profile_Yes`, `Profile_No`,
  `Profile_ConsentCommercial`, `Profile_InvalidValue` and `Profile_RequiredValue` (English and Greek) and Bootstrap5
  styles `data-card__action` and `account-row__empty`.
### Changed (profile edit pages, breaking)
- **Breaking:** the *Profile details* and *Settings* sections of `/Profile` are now read only and link to
  `/ChangeProfileDetails` and `/ChangePreferences`. `BaseProfileModel.OnPostAsync`, `OnPostUpdateLanguagePreferenceAsync`,
  `InputLanguagePreference`, `ProfileSuccessfullyChanged` and `EmailChangeRequested` are removed and `Input` is no longer
  bound on post. Profile page overrides that post these handlers must link to the new pages instead.
- `consent_commercial_date` is now updated only when the commercial consent changes (it was updated on every save).
  Given name, family name and TIN are trimmed before they are saved.
### Added (profile MFA challenge, breaking)
- **Profile MFA challenge (SCA):** users with MFA enabled must pass an MFA check before changing their email, phone
  number or username on `/ChangeEmail` (`/manage/email`), `/ChangePhone` (`/manage/phone`) and `/ChangeUserName`
  (`/manage/username`). The check is an inline modal (partial `Shared/_ProfileMfaChallenge`). It uses the user's code-based methods (SMS, Viber, email, authenticator app).
  The user can pick another method only when `AllowDowngradeAuthenticationMethod` is enabled, the same rule as `/Mfa`.
  Codes are sent only when the user clicks *Send code*. Push (trusted device), FIDO2 and recovery codes are not
  supported yet. Users with MFA but no code-based method are blocked from changing email, phone and username; users
  without MFA are not affected.
- A passed check is stored in a new short-lived cookie (`.mfachallenge`, scheme
  `ExtendedIdentityConstants.ProfileMfaChallengeScheme`). It covers email, phone and username, is bound to the user (`sub`)
  and the login session (`sid`), and lasts `IdentityUIOptions.ProfileMfaChallengeLifetime` (default 5 minutes, absolute).
  Wrong codes count towards account lockout; a locked-out user is signed out. Signing out clears the cookie.
- New service `IProfileMfaChallengeService` (default `ProfileMfaChallengeService`), registered by `AddIdentityUI` with
  `TryAddScoped` so hosts can replace it.
- New rate limiter policy `manage/mfa-challenge` (default 10 POST requests per minute). Hosts with an explicit
  `IdentityServer:RateLimiter:Rules` list can add it to tune the limit; when missing, the default is used.
- New labels `ProfileMfaChallenge_*` (English and Greek; other languages fall back to English).
- New **Change username** page `/ChangeUserName` (`/manage/username`, `BaseChangeUserNameModel`, input
  `ChangeUserNameInputModel` with `ChangeUserNameInputModelValidator`), styled like *Change email* and gated by the MFA
  challenge. It is unavailable (redirects to `/Profile`) when `DisableEmailEdit` is set or
  `IdentityOptions:User:EmailAsUserName` is enabled. New labels `ChangeUserName_PageTitle`, `ChangeUserName_Description`
  and `ChangeUserName_Succeeded`.
### Added (profile MFA management)
- New **Manage MFA** page `/ManageMfa` (`/manage/mfa`, `BaseManageMfaModel`, view models `ManageMfaViewModel`,
  `ManageMfaMethodViewModel` and `ManageMfaSetupAuthenticatorViewModel`), linked from the *Two-factor authentication*
  row of the new `/Security` page. Users can:
  - turn MFA on by choosing a method (SMS on a confirmed phone, email on a confirmed email, or authenticator app);
  - change the preferred method;
  - set up a new authenticator app. The new key is stored only after a valid code; until then the current key keeps
    working. The pending key is kept in a protected form field for 10 minutes;
  - regenerate recovery codes (authenticator app users only), shown once with a download option.
  Users cannot turn MFA off or reset it; those remain admin actions. Every change needs the profile MFA challenge
  (when MFA is already on) and uses the `manage/mfa-challenge` rate limiter policy.
- Changing the method from the authenticator app to SMS or email removes the authenticator key (and so the recovery
  codes). The authenticator app would otherwise still win, because it has a higher security level. The page warns about this.
- New option `IdentityUIOptions.DisableMfaEdit` (default `false`) hides the link and makes the page unavailable.
- New labels `Profile_TwoFactor*` and `ManageMfa_*` (English and Greek) and Bootstrap5 styles `mfa-manage`,
  `mfa-methods`, `mfa-method` and `account-row__status`/`__detail`.
### Added (security page)
- New **Security** page `/Security` (`/manage/security`, `BaseSecurityModel`, view model `SecurityViewModel`) with its
  own *Security* menu item. It shows the user's avatar, name, last login and account creation date, and a *Sign-in
  methods* list with expandable rows for password, email, phone and two-factor authentication. Each row shows the
  value and status (up to date / verified / on) and, when expanded, details and a button to the existing page:
  `/ChangePassword` or `/AddPassword`, `/ChangeEmail`, `/ChangePhone` and `/ManageMfa`. The email and phone buttons
  follow `DisableEmailEdit` / `DisablePhoneEdit`, the two-factor button follows `DisableMfaEdit`. The rows use
  `<details>`, so no script is needed.
- New labels `Security_*` (English and Greek) and Bootstrap5 styles `security-summary`, `security-methods` and
  `security-method`.
- `Shared/_ProfileMfaChallenge` reads `ViewData["MfaChallengeCancelPage"]` for its close and cancel links
  (default `/Profile`).
### Changed (security page, breaking)
- **Breaking:** the *Change password* / *Add password* menu item is replaced by *Security*. Password and MFA pages
  now return to `/Security`: `/ManageMfa` redirects and its back and cancel links go to `/Security`, and
  `/ChangePassword` and `/AddPassword` have a back link to `/Security`.
- **Breaking:** the *Two-factor authentication* row moved from `/Profile` to `/Security`.
  `ProfileViewModel.TwoFactorEnabled`, `TwoFactorMethodName` and `CanManageMfa` are removed; use
  `SecurityViewModel` instead. Email and phone stay on `/Profile` as contact details.
### Changed
- **Breaking:** the inline username editor on `/Profile` is replaced by a link to `/ChangeUserName`. The
  `BaseProfileModel.OnPostUpdateUserNameAsync` handler, the `AccountFieldEmail` / `AccountFieldPhone` /
  `AccountFieldUserName` constants and `ProfileViewModel.EditingField` are removed, together with the unused
  `account-row__edit`, `account-row__actions` and `account-row--editing` styles. Profile page overrides that post the
  `UpdateUserName` handler must link to `/ChangeUserName` instead.
- `ProfileMfaChallenge_Prompt` and `ProfileMfaChallenge_Blocked` now refer to "account details" instead of email and phone.
- **Breaking:** `BaseChangeEmailModel` and `BaseChangePhoneModel` now inherit `BaseProfileMfaChallengePageModel`
  (the `UserManager` property is inherited from it). Their `OnGetAsync`, `OnPostAsync` and `OnPostVerifyAsync`
  handlers return the page with the MFA challenge modal while a check is needed. Hosts that override these pages must render
  `<partial name="_ProfileMfaChallenge" model="Model.MfaChallenge" />` and post the `MfaChallengeSend` / `MfaChallengeSelect` /
  `MfaChallengeVerify` handlers, otherwise the user cannot change email or phone.
### Removed (Tailwind UI, breaking)
- **Breaking:** the Tailwind page tree (`Pages/Tailwind`), its stylesheets (`wwwroot/css/tailwind/`), `js/site.tw.js`,
  `tailwind.config.js` and the `tailwindcss` / `flowbite` build dependencies are removed. `Bootstrap5` is the only UI
  framework shipped. A host with `<IdentityUIFrameworkVersion>Tailwind</IdentityUIFrameworkVersion>` now fails at
  startup with an invalid `IdentityUIFrameworkVersion` error; remove the property or set it to `Bootstrap5`.
  Hosts that override pages must port them to the Bootstrap5 markup.
- The framework selection (`IdentityUIFrameworkVersion`, `UIFrameworkAttribute`) is kept. The view provider now
  works for any `Pages/{Framework}/` tree, so a new framework only needs an enum value and its pages.
### Changed (account menu, breaking)
- **Breaking:** the slide-out account panel is replaced by a Bootstrap dropdown that opens below the avatar
  (`Shared/_AccountMenu`, rendered by `_Header`). Like the Microsoft account menu, it has a top bar with the application
  name and a quiet *Logout* link, the identity row (avatar, name, email) with a *My account* button to `/Profile`
  (`Account_MyAccount`), and a secondary *Switch account* row. Profile, Security and Grants
  are reached from the profile page tabs (`_ProfileNav`). Keyboard arrows move
  between the items. `Shared/_AccountPanel`, the `.account-panel*` styles and `.site-header__avatar` are removed (use
  `.account-menu__*`). `_IdentityLayout` no longer renders the panel. Hosts that override `_Header` or
  `_IdentityLayout` must render `<partial name="_AccountMenu" />` instead of the offcanvas toggle and panel.
- The avatar button now has an accessible label and tooltip with the user's name and email (`Account_MenuLabel`).
  `Nav_OpenMenu` and `Nav_CloseMenu` are no longer used by the shipped pages.
- The avatar on `/Profile` and `/Security` now uses `IdentityUIOptions.AvatarColorHex`, like the header, instead of a
  fixed grey (`cecece`).
### Added (account reminder)
- New `AccountReminder` view component (`AccountReminderViewComponent`, `AccountReminderViewModel`,
  `AccountReminderKind`) shown as a quiet footnote below the account menu actions. It shows at most one reminder, in this order: password expiring
  within 14 days (`PasswordExpiringWindow`), email not verified, phone not verified, two-factor authentication off.
  Each reminder links to the page that fixes it and follows `DisableEmailEdit`, `DisablePhoneEdit` and
  `DisableMfaEdit`. Override `FindReminderAsync` to change the rules.
- A reminder can be dismissed. `js/site.js` stores the dismissal in `localStorage`
  (`idui-reminder-dismissed:<key>`), per browser. A password reminder comes back when the expiry date changes.
- New labels `Account_MenuLabel` and `Account_Reminder_*` (all shipped languages) and Bootstrap5 styles
  `account-menu` and `account-reminder`.
### Known limitations
- The `/api/my/account/email`, `/api/my/account/phone-number` and `/api/my/account/username` endpoints are not covered
  by the MFA challenge.

## [8.XX.0] - 2026-09-22
### Changed (Bootstrap5 and Tailwind — stylesheet locations, breaking for hosts that reference them)
- **Breaking:** stylesheets are split per UI framework into `wwwroot/css/bootstrap5/` and `wwwroot/css/tailwind/`,
  and nothing is shared between the two trees. The compiled CSS is unchanged; only the file locations moved:

  | Before | Now |
  |---|---|
  | `~/css/bootstrap.css` | `~/css/bootstrap5/bootstrap.bs.css` |
  | `~/css/identity.css` | `~/css/bootstrap5/identity.bs.css` |
  | `~/css/identity.tw.css` | `~/css/tailwind/identity.tw.css` |
  | `wwwroot/css/_custom.scss` | `wwwroot/css/bootstrap5/_custom.scss` |

  Hosts that **override** one of these files by shipping it at the old path must move it: the old file is still
  served but no page links it any more, so the override is silently ignored. Hosts that **link** the old URLs
  (layouts copied from the package, a custom `_Styles` partial, other apps) get a 404. Hosts that use the package
  pages and layouts as-is need no changes. See *Upgrading to 8.58* in the README.
- SCSS sources moved with them (`bootstrap.scss` → `bootstrap5/bootstrap.bs.scss`, `identity.scss` →
  `bootstrap5/identity.bs.scss`, `identity.tw.scss` / `_reveal.scss` → `tailwind/`), and the package's Sass build no
  longer puts `wwwroot/css` on the load path. The Tailwind build no longer scans the Bootstrap5 sources.
### Changed (Bootstrap5 variant — visual redesign, breaking for CSS overrides)
- Every Bootstrap5 Razor page was rewritten against a new design system: Sass design tokens
  (`wwwroot/css/bootstrap5/abstracts/_tokens.scss`) mapped onto Bootstrap 5.3 variables (`bootstrap.bs.scss`), BEM-named
  components (`components/*`), one master layout with four "shells" (`auth`, `card`, `profile`, `article`)
  and four themes switched by a `data-theme` attribute on `<html>`. Page models, routes, form fields, handlers and
  validation are unchanged; only the markup and styles changed.
- Bootstrap5 pages are grouped in `Pages/Bootstrap5/Auth/`, `Profile/`, `Home/` and `Article/`, each with a layout
  (`_AuthLayout`, `_ProfileLayout`, `_HomeLayout`, `_ArticleLayout`) nested in `_IdentityLayout`. The group folder is
  removed from the view path like the framework folder, so routes, page names (`/Login`), `RedirectToPage` calls and
  host override paths (`Pages/Login.cshtml`) are unchanged.
- **Breaking:** Bootstrap5 pages set their group layout themselves, so a layout chosen in the host's `_ViewStart` no
  longer applies to them; override `Pages/Shared/_IdentityLayout.cshtml` or a group layout instead. The profile
  sub-navigation moved from `_IdentityLayout` to `_ProfileLayout`, so a host `_IdentityLayout` override no longer needs
  to render it.
- **Breaking:** the legacy Sass partials (`_colors`, `_variables`, `_panel`, `_forms`, `_menu`, `_dropcard`, …)
  and their CSS classes (`.sign-in`, `.sign-up`, `.identity-panel`, `.hr-sect`, `.idp`, `.password-control`,
  `.reveal-icon`, `.drop-card`, `.wrapper`, `.footer`, …) are gone. Hosts that override
  `wwwroot/css/identity.css` or ship a `_custom.scss` written against the old class names must update them.
  The `_custom.scss` escape hatch is still imported last (now `wwwroot/css/bootstrap5/_custom.scss`).
- **Breaking:** `IdentityUIOptions.HtmlBodyBackgroundCssClass` now defaults to an empty string (the selected
  template owns the page background); the `gradient-bg` / `image-bg` classes no longer exist.
- The header renders the brand and, for signed-in users, an avatar button that opens a slide-out account panel
  (profile, change/add password, grants, switch account, logout) on every viewport. The old inline navbar and
  dropdown card are gone.
- The footer now always shows the language switcher, copyright, legal links and a "made by" credit.
- `_StylesHead` preloads the two Gotham Greek faces the UI uses and keeps the `storage.googleapis.com` preconnect;
  the Open Sans Google Fonts declarations were removed (fonts are self-hosted).
- The header shows only the logo (the application name is its accessible label, not visible text).
- Themes apply the hero background to every non-profile page whether or not the user is signed in (Home, Consent,
  Logout and Error keep the image after sign-in).
- Register and Profile show the timezone select (`Input.ZoneInfo`); Register pre-selects the browser's zone through
  `js/zone-info-select.js`, as on Tailwind.
- Disabled and read-only controls render muted; `$link-hover-decoration` is `null`, so navigation links are not
  underlined on hover.
- Stylesheet `<link>`s moved from `<body>` to `<head>`.
- `wwwroot/img/hero.jpg` (optimised, 1920 px) is the default hero/background image; override it by shipping
  your own file at the same path or by setting `--idui-hero-image` in a custom stylesheet.
### Added
- `IdentityUIOptions.Theme` (string, default `IdentityUIThemes.Split`) and the `IdentityUIThemes` constants `minimal`,
  `split`, `columns`, `panel`. Emitted as `data-theme` on `<html>`. The markup is identical for every theme: a theme is a
  block of `--idui-*` CSS custom property values under `[data-theme="name"]` (`wwwroot/css/bootstrap5/themes/`), read by the
  layout engine in `wwwroot/css/bootstrap5/layouts/_anonymous-shell.scss` and by every component. Hosts add a theme by choosing
  another name and shipping a stylesheet with those values; no recompilation needed. Bootstrap runtime variables
  (`--bs-*`) are bridged to the same properties in `bootstrap.bs.scss`.
- `IdentityUIOptions.ShowMadeByCredit` (default `true`).
- `PageHeading` view component accepts an optional `subtitle`.
- `wwwroot/js/otp-field.js`: progressive enhancement that renders one-time codes as digit cells
  (`input.otp-field__input[data-otp-length]`); the original input stays in the form.
- New `IdentityUILocalizer` members / resource keys: `Hero_Title`, `Hero_Subtitle`, `Footer_MadeBy`,
  `Footer_LinksLabel`, `Register_Subtitle`, `Nav_OpenMenu`, `Nav_CloseMenu`,
  `Account_SwitchAccount`, `Account_NavLabel`, `SkipToContent`, `Password_Show`, `Password_Hide`,
  `Mfa_ResendAvailableIn`, `Profile_Photo`, `Profile_PhotoUpload`, `Profile_PhotoHelp`,
  `Profile_PhotoConstraints`, `Profile_AccountDetails`, `Profile_DetailsSection` (all shipped languages: en, el, de, es, fr, it, ja, pt).
- Accessibility: skip link, `role="alert"` on validation summaries, `aria-describedby` from every control to its
  error message, real `<button aria-pressed>` for the password reveal, labelled offcanvas and navigation
  landmarks, visible focus ring on every interactive element.
### Fixed
- Two `Register_Phone_number]` typos in `Register.cshtml`.
- The dead `consent.js` reference on the consent page.
## [Unreleased]
### Security
- `/forgot-password` sends at most `IdentityOptions:ActionRateLimiter:MaxAttempts` reset emails per user within
  `IdentityOptions:ActionRateLimiter:Window` (default 5 per 24 hours). Requests over the limit show the usual "request sent" message
  and log a warning, but no email is sent.

## [8.59.0]
### Added
- Added support for selecting the captcha provider through `appsettings.json` via `Recaptcha:Provider`.

  Configure captcha under the `Recaptcha` section:

  ```json
  {
    "Recaptcha": {
      "Provider": "Recaptcha",
      "SiteKey": "your-v3-site-key",
      "SecretKey": "your-v3-secret-key",
      "SiteKeyV2": "your-v2-site-key",
      "SecretKeyV2": "your-v2-secret-key",
      "ScoreThreshold": 0.5,
      "EnabledInLoginPage": true
    }
  }
  ```

  Supported values for `Provider` are:
  - `None`
  - `Recaptcha`
  - `HCaptcha`


## [8.50.0] - 2026-06-22
### Added
- Added, enhanced and refined the layout of the transactional emails. The shared `_LayoutEmail` (both the
  Bootstrap5 and Tailwind variants) now renders a consistent, responsive footer with copyright, organization
  legal name & address, commercial registry number, support contact details and privacy/terms links.

  The organization details shown in the footer are **not populated by default**. To display the organization
  legal name, address, registry number and support contact, either add the relevant keys under the `General`
  section of your `appsettings.json`:

  ```json
  {
    "General": {
      "OrganizationLegalName": "Acme Ltd",
      "OrganizationAddress": "1 Example Street, City 12345",
      "OrganizationRegistryNumber": "123456789",
      "OrganizationSupportPhone": "+30 21 0000 0000",
      "OrganizationSupportEmail": "support@acme.example"
    }
  }
  ```

  or you can override the corresponding methods on `IdentityUILocalizer` (e.g. `OrganizationLegalName`,
  `OrganizationAddress`) to source the values from anywhere you like.
