# Dex logo alternatives

The working folder where a new default mark, and look and feel, was chosen for the Dex assistant. The outcome: **Slashes in lime** became the default Dex mark on 21 December 2026, with its idle and thinking states (see [What was adopted](#what-was-adopted)). The folder is kept as a record and can be deleted, since everything under `public/` ships with the built app.

- Open [concepts.html](concepts.html) to see the marks and try them in a mock of the app.
- Open [preview.html](preview.html) to see the earlier recolours of the robot.

Both pages work from disk; no build or server is needed.

## Background

Dex takes its name from INDEX, as does INDICE, the company behind it. The original mark was a robot on the classic INDICE red. A first round of experiments kept the robot and changed only its palette (the `dex-*.svg` files, compared in `preview.html`), and the app moved to a graphite badge with an iris visor.

The brief for this round was wider: try different designs for the default icon altogether, and with them a different look and feel. The marks were drawn on 18 December 2026 in a working session between @cleftheris and GitHub Copilot.

## How the thinking went

### 1. Five directions from a gradient reference

The starting reference was the [AwAUI](https://github.com/AwAUI/AwAUI) logo: a glossy letter folded from a blue, violet and pink ribbon on black. Five marks came out of that, each trying a different idea so there was something to react to.

| Mark | File | Idea |
|---|---|---|
| Ribbon | `concept-ribbon.svg` | A D folded from one ribbon, with a small sphere in its counter. The closest to the reference. |
| Buddy | `concept-buddy.svg` | A lowercase d whose bowl is a face, on a gradient badge. |
| Orb | `concept-orb.svg` | No letter and no robot: a glowing sphere that keeps only the eyes. |
| Index | `concept-index.svg` | A D cut into three entries, like the lines of an index: INDEX, INDICE, DEX. |
| Visor | `concept-visor.svg` | The current robot reduced to head, ears, visor and eyes. |

One lesson from Ribbon: its first version had a pale rectangle in the top left corner, because a highlight was painted twice where two pieces overlapped. The ribbon is now one silhouette that colour and highlight are each painted through once.

### 2. What would we pick without the reference?

Looking at the marks of successful assistants changed the direction. The findings:

- **The gradient orb is the category cliché.** One review opens with "dark background, purple gradient, glowing orb" as the look to avoid ([Whales](https://whales.design/blog/ai-startup-branding-examples/)).
- **The marks that stand out work flat.** Claude is a hand-drawn starburst in one muted orange, Perplexity a symbol built from plain objects, Mistral an M made of solid blocks. None relies on glow or 3D, and none uses blue-violet on black (same source).
- **The new cliché is black and white with one accent.** A 2026 study of 109 AI brands found 74% share an abstract symbol, a plain typeface and a monochrome palette with a single accent ([The Present Pixel](https://www.thepresentpixel.com/ai-sameness-report/)). The current graphite and iris theme is close to that.
- **A face can be a glyph.** Notion AI is a few strokes that form a face and change expression with what the assistant is doing ([Fast Company](https://www.fastcompany.com/91192119/notions-new-animated-ai-assistant-looks-more-new-yorker-than-clippy), [The Brand Identity](https://the-brandidentity.com/project/how-buck-gave-notions-ai-assistant-a-hand-drawn-personality)).
- **Characters may beat logos as chat avatars.** One small study found character avatars scored higher than company-logo avatars on satisfaction and commitment ([IEEE](https://ieeexplore.ieee.org/document/10261802)). This is weak evidence on its own.

Three points specific to Dex pushed the same way:

- The mark is an avatar first. It mostly appears at 28 to 32 px beside each reply, where a face reads as "who is speaking" and a letter in a circle reads as a user's initials.
- Dex already owns something: the two slash-shaped eyes of the robot. They need no helmet or antennas around them.
- Eyes can move. A mark that blinks, and looks busy while a reply is written, becomes part of the feel of the product.

The decision: base the mark on a face made of the slash eyes, flat and in one colour.

### 3. Flat faces

| Mark | File | Idea |
|---|---|---|
| Eyes | `concept-eyes.svg` | Just the two slash eyes on one colour. |
| Smile | `concept-eyes-smile.svg` | The eyes plus the robot's smile. |
| Dee | `concept-eyes-dee.svg` | A head shaped like a D, flat on the left and round on the right, with the eyes cut into it. The colour sits on graphite. |
| Slashes | `concept-eyes-slashes.svg` | The INDICE favicon with the red taken out and its two slashes read as eyes. |

Slashes came last, from the idea of tying Dex back to the company. It uses the two white slashes of `INDICE_favicon_2022.svg` (Marketing assets, Branding - Logos) with their shape unchanged. Two things differ from the favicon: the red is gone, and the pair is moved to the centre of the badge, where the favicon has it left of centre.

### 4. Colour as a separate choice

A flat mark makes colour an independent decision, so the four files take their colour from the address (see below) and the page has a colour picker. Chalk was added with Slashes: a mark with no colour needs a light version, because an ink badge disappears on a dark page.

### 5. Making it feel alive

The first animation blinked exactly every 4.8 seconds and read as a metronome. It was replaced with an idle state that blinks at an uneven pace and now and then looks around or squints, in the manner of the Grok bot. A [write-up of the Grok bot's idle clips](https://skywt.cn/blog/grok-bot-avatar-animation-analysis) was the model for the look-around sequences.

## Using the flat marks

### Colour and state come from the address

The part after `#` selects a colour, a state or both:

| Address | Result |
|---|---|
| `concept-eyes.svg` | The file's own colour, still |
| `concept-eyes.svg#mint` | Mint, still |
| `concept-eyes.svg#mint-blink` | Mint, idle |
| `concept-eyes.svg#mint-thinking` | Mint, thinking |
| `concept-eyes.svg#blink` | The file's own colour, idle |

Eyes, Smile and Dee are lime without a colour in the address; Slashes is ink. The copy of Slashes that ships as the app's `dex-logo.svg` is lime instead. This uses the same technique as `dex-original-logo.svg#mark`, and it works wherever the file is loaded as an image, including `--app-logo`.

### Colours

| Name | Badge | Eyes | Accent on a light page | Accent on a dark page |
|---|---|---|---|---|
| `lime` | `#C8F031` | `#17171C` | `#4A6800` | `#C8F031` |
| `sun` | `#FFD23F` | `#17171C` | `#8A5A00` | `#FFD23F` |
| `coral` | `#FF6B4A` | `#17171C` | `#C03A1C` | `#FF8266` |
| `mint` | `#2DD4A7` | `#17171C` | `#0A7559` | `#2DD4A7` |
| `iris` | `#6D4AFF` | `#FFFFFF` | `#6D4AFF` | `#A48BFF` |
| `ink` | `#17171C` | `#FFFFFF` | `#29292D` | `#ECECEE` |
| `chalk` | `#FFFFFF` | `#17171C` | `#29292D` | `#ECECEE` |

The two accent columns are the same hue made dark or light enough to be used as text. They belong to the page's theme suggestions, not to the SVG files.

Dee is the exception: its badge is always graphite `#17171C` and the colour fills the head. Its iris is `#7C5CFF`, and ink and chalk both give a white head.

### States

| State | Address ending | What happens |
|---|---|---|
| Still | none | Nothing moves. This is the default, so the file is safe to use as a plain logo. |
| Idle | `-blink` | Blinks, looks around and squints, as described below. |
| Thinking | `-thinking` | The eyes jump from side to side and rest about a second on each side, as when reading. They keep blinking. |

The idle state is three loops of different lengths running together. They line up again only after 3 hours 46 minutes, so no repetition is visible.

| Loop | Length | Content |
|---|---|---|
| Blink | 19 s | Six blinks at 2.6, 6.1, 6.5, 11.3, 14.2 and 17.9 s. That is about 19 a minute, with one double blink. Each closes in 0.1 s and opens in 0.2 s. |
| Look around | 23 s | At 3 s a small glance left, then right. At 11 s up, right, upper right. At 19 s upper left, down, upper right. The pair of eyes narrows slightly at the sides, to hint at a round head. |
| Squint | 31 s | At 8 s the eyes narrow to half height for about 1.4 s. At 22 s they narrow to 60% for under a second. |

How far the eyes travel is set per file by two variables on `#Art`: `--look` for the idle state and `--scan` for thinking. All motion stops when the system asks for reduced motion.

## The playground

`concepts.html` shows every mark at 56, 44, 32, 28 and 16 px on a light and a dark surface. Below that, a mock of the app shows the chosen mark where the real one appears: the welcome screen, beside replies, the widget launcher and the browser tab. In the mock a flat mark idles on the welcome screen and the launcher, stays still beside finished replies and thinks beside the reply being written.

| Control | What it does |
|---|---|
| Mark | Any of the nine marks, or the mark the app ships with. |
| Colour | The colour of a flat mark, the shipped mark included. Hidden for the other marks. |
| Look | A theme palette (see below). |
| Brand accents | Puts the mark's colour on the send button, a headline word and the composer border. The app does the same for a theme that sets `--brand-accents: true`. |

| Look | Scheme | Notes |
|---|---|---|
| Graphite + mark colour | Light | Neutral UI whose one accent follows the flat mark's colour. Flat marks only. |
| Night + mark colour | Dark | The same idea on a dark page. Flat marks only. |
| Graphite + Iris (previous) | Light | The theme the app had before lime was adopted. |
| Aurora Day | Light | Cool neutrals with a blue, violet and pink gradient. |
| Aurora Night | Dark | The same gradient on near-black. |
| Lagoon | Light | Teal neutrals with a cyan to violet gradient. |
| Graphite Night | Dark | That previous theme, inverted. |

The page prints a `[data-theme='dex']` rule for the current selection, to add after the Dex themes in `src/styles.css`. It is a plain rule like the app's own Dex themes, so it overrides them; a daisyUI theme plugin block would not, because plugin themes are layered. The rule carries the palette, the mark with its idle and thinking images, and the brand accents switch, and it pins the look's colour scheme. Where the mock shows a gradient, the app uses the accent colour. The selection is kept in the address, so a combination can be shared, for example `concepts.html#mark=slashes&look=paper-night&colour=chalk&gradient`.

## What was checked

Copilot could not view images in the session, so every check was a measurement of a headless Chrome render. Nobody has yet signed off on how the marks look.

- Every mark was rendered and inspected as a coarse grid at full size, then at 28 and 16 px. All nine keep their shape at those sizes.
- Every colour renders correctly from its address in all four flat files.
- Each flat mark was frozen at 14 moments of the idle state and 3 of the thinking state, and the position and size of the eyes matched the design in every frame.
- With reduced motion requested, nothing moves. This was checked on Eyes; the other three files use the same rule.
- The slashes in Slashes match the INDICE favicon's once the move to the centre is accounted for.
- The page loads without console errors for every combination tried.
- Text contrast is at least 4.5:1 in all seven looks, including each colour's accent.

## Open questions

- **Eyes as a pause icon.** Two bold parallel strokes could read as a tilted pause symbol when still. Smile avoids that.
- **Pale colours.** Lime, sun and mint badges have a soft edge against a white page (under 2:1 contrast with it). Coral, iris and ink hold their edge better. This applies to the adopted lime mark.
- **Animation feel.** How often the mark looks around and squints has not been tuned by eye.
- **Idle marks in unison.** Every idle mark on `concepts.html` shares one clock, so they blink together there. In the app only one mark would idle at a time.
- **Earlier concepts.** Ribbon, Buddy, Orb, Index and Visor have no states.

## What was adopted

@cleftheris chose Slashes, in lime, with its animation. On 21 December 2026 it became the default:

- **The mark.** `public/dex-logo.svg` is now Slashes with lime as the colour it shows without one in its address. The other colours and both states are still available from the address.
- **The states.** The `dex` theme sets `--app-logo-idle: dex-logo.svg#blink` and `--app-logo-thinking: dex-logo.svg#thinking` next to `--app-logo`. The app shows the idle mark on the welcome screen, the still mark beside finished replies and the thinking mark beside the reply being written. Both variables are optional, so a theme without them shows its one logo everywhere, as before.
- **The accent.** `--color-accent` in the `dex` theme moved from iris `#6D4AFF` to `#4A6800`, the lime darkened until it works as text.
- **The favicon.** A theme's favicon is now its `{theme}-logo.svg`, where it was `{theme}-logo.png`, so Dex's is the mark itself. `public/dex-logo.png` and the 128 px sample image embedded in `Indice.Features.Agents.Core` were rendered again from the new mark.
- **The widget launcher.** It shows `dex-logo.svg#blink`, so it idles too.
- **Brand accents.** The `dex` theme sets `--brand-accents: true`, with `--brand-bg: #C8F031` and `--brand-content: #17171C`. The send arrow is lime once there is something to send; one word of the welcome heading, the border of the welcome composer and the progress dots take the accent.
- **Colour variants.** The other colours of Slashes became themes: `dex-sun`, `dex-coral`, `dex-mint`, `dex-iris`, `dex-ink` and `dex-chalk`, with `dex-lime` as another name for `dex`. Each takes its mark, send arrow and accent from the colours table above. Chalk uses ink's accent and send arrow on the light page, because a white arrow would vanish on the composer.
- **Dark mode.** The Dex themes follow the system's light or dark preference. The dark palette is the Graphite Night look, with each colour's dark-page accent and lighter info, success, warning and error colours.

The previous robot is still here as `dex-graphite-iris.svg`, and the red original as `../dex-original-logo.svg`.

Not done:

1. This folder has not been deleted. When it is, remove its mention from the app's `README.md`.

## Added on 22 December 2026

Two more things were tried in the playground first and then built into the app.

### A Christmas hat over the mark

`../adorner-santa-hat.svg` is a Santa hat that can be laid over any mark. It ships with the app, next to `dex-logo.svg`. Tick **Christmas hat** in `concepts.html` to see it on the welcome mark, beside replies and on the widget launcher.

- **It does not move the mark.** The hat is an overlay, so the mark keeps its box and its centre. The hat is drawn on a canvas twice the mark and centred on it, which lets it rest on top of the badge and hang outside it.
- **How the drawing got here.** The first version was too faint at 52 px, so the red part grew by half, the red became more vivid and every part got a dark outline. It then sat too far into the badge, so its brim became a flatter arc than the rim and the hat moved out to rest on top of the head. Last, it was lowered a little.
- **Placement.** It reaches at most 22% of the radius into the badge, and about four fifths of it sit outside. It is tilted 24° to the left, with the tail folded over and the pompom hanging at the left. It never covers the eyes.
- **Switch.** A theme turns it on with `--app-logo-adorner: adorner-santa-hat.svg;`. A page that embeds the widget turns it on for the launcher with `--agents-widget-adorner: adorner-santa-hat.svg;` in its own CSS.
- **The browser-tab icon stays as it is.** It is a single image file, so a hat there would mean shrinking the mark to make room.
- **Tuning.** The Tilt, Size and Raise knobs turn, scale and move the hat in the mock only. In the file they are fixed.

### Saying what Dex is in the sidebar header

The top-left corner of the sidebar showed the name alone. It looked empty, and it did not say what the product is. The Header picker tries five versions. The one chosen is "Dex AI" on one line, without the mark: the name in bold and a lighter, greyer "AI" beside it. The name over a line reading "AI assistant" was tried in the app first and dropped for this. A theme shows the name alone with `--hide-assistant-tagline: true;`.
