# Dex logo alternatives

A working folder for choosing a new default mark, and look and feel, for the Dex assistant. Nothing here is wired into the app: the default logo and theme are unchanged. Delete the folder once a mark is picked, since everything under `public/` ships with the built app.

- Open [concepts.html](concepts.html) to see the new marks and try them in a mock of the app.
- Open [preview.html](preview.html) to see the earlier recolours of the current robot.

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

Eyes, Smile and Dee are lime without a colour in the address; Slashes is ink. This uses the same technique as `dex-original-logo.svg#mark`, and it works wherever the file is loaded as an image, including `--app-logo`.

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
| Mark | Any of the nine marks, or today's mark as a baseline. |
| Colour | The colour of a flat mark. Hidden for the other marks. |
| Look | A theme palette (see below). |
| Brand accents | Puts the mark's colour on the send button, a headline word and the composer border. Mock only: the app has no CSS for this today. |

| Look | Scheme | Notes |
|---|---|---|
| Graphite + mark colour | Light | Neutral UI whose one accent follows the flat mark's colour. Flat marks only. |
| Night + mark colour | Dark | The same idea on a dark page. Flat marks only. |
| Graphite + Iris (current) | Light | Today's theme. |
| Aurora Day | Light | Cool neutrals with a blue, violet and pink gradient. |
| Aurora Night | Dark | The same gradient on near-black. |
| Lagoon | Light | Teal neutrals with a cyan to violet gradient. |
| Graphite Night | Dark | Today's theme, inverted. |

The page prints the `dex` theme block for the current selection, ready to paste over the matching lines in `src/styles.css`. The selection is kept in the address, so a combination can be shared, for example `concepts.html#mark=slashes&look=paper-night&colour=chalk&gradient`.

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
- **Pale colours.** Lime, sun and mint badges have a soft edge against a white page (under 2:1 contrast with it). Coral, iris and ink hold their edge better.
- **Default colour.** Lime is a guess. The research only says to avoid blue-violet and to pick a colour the category does not use.
- **Closeness to INDICE.** Without the red, Slashes is very nearly the company favicon. Whether Dex should sit that close is a brand decision. Moving the eyes back to the favicon's left-of-centre position is a one-number change in the file.
- **Animation feel.** How often the mark looks around and squints has not been tuned by eye.
- **Idle marks in unison.** Every idle mark on `concepts.html` shares one clock, so they blink together there. In the app only one mark would idle at a time.
- **Earlier concepts.** Ribbon, Buddy, Orb, Index and Visor have no states.

## Adopting a mark

1. To try a mark in the app, set `--app-logo` in the `dex` theme in `src/styles.css`, for example `--app-logo: logo-alternatives/concept-eyes.svg#mint;`. This changes the welcome screen and the mark beside replies.
2. The favicon and the widget launcher do not read `--app-logo`. The launcher loads `dex-logo.svg` and the favicon `dex-logo.png`, so adopting a mark for good means replacing those two files. A flat file copied to `dex-logo.svg` shows its own default colour; to fix another one, change `--c` and `--on` in its `#Art` rule.
3. The app shows one logo everywhere, so the idle and thinking states need a small change: the welcome image in `chat-page.component.html` and the two reply images in `chat-thread.component.ts` would have to ask for a state.
4. Brand accents need new CSS in the app.
5. The dark looks need lighter info, success, warning and error colours. The current ones are tuned for a white page.
6. Delete this folder and remove its mention from the app's `README.md`.
