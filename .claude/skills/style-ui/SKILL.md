---
name: style-ui
description: Use when creating or editing any Razor view, layout, or UI in Wavelengths. Defines the dark, neon-accent design system — color tokens, typography, surfaces, buttons, forms, and project components (forums, chat, song snippets). Keep views Tailwind-only and on-palette.
---

# Wavelengths UI & Style Guide

A **dark, bold, neon-accent** design system. Deep ink surfaces; orange and teal
brand colors that glow against the dark. Tailwind CSS v4, server-rendered Razor.
No Bootstrap, no inline `<style>`, no arbitrary hex in markup — use the tokens.

## Design principles

1. **Dark canvas, loud accents.** Surfaces are near-black ink. Color is rationed
   and intentional — when something is orange or teal, it matters.
2. **One primary action per view.** Orange (`flame`) is the loudest color and is
   reserved for the single most important CTA. Everything else is quieter.
3. **Glow over borders.** Emphasis comes from soft colored shadows
   (`shadow-flame`, `shadow-teal`), not heavy outlines.
4. **Generous space, big type.** Bold tracking-tight headings, roomy padding,
   high contrast. Let the dark breathe.
5. **Tokens only.** Never hardcode palette hex in a view. Use the named utilities
   below so the palette stays swappable in one place.

## Palette

Source palette: `ff9f1c ffbf69 ffffff cbf3f0 2ec4b6`. The palette has no dark
tones, so the neutrals below are derived (cool, teal-tinted near-blacks) to keep
the dark UI cohesive with the teal brand.

| Token         | Hex       | Role                                              |
|---------------|-----------|---------------------------------------------------|
| `flame-500`   | `#ff9f1c` | Primary brand / single main CTA                   |
| `flame-400`   | `#ffb347` | Flame hover (lighter)                             |
| `flame-600`   | `#e8890a` | Flame active/pressed                              |
| `amber-300`   | `#ffbf69` | Secondary highlight, badges, hover glints         |
| `teal-500`    | `#2ec4b6` | Secondary brand, links, focus rings, success      |
| `teal-400`    | `#46cdc1` | Teal hover                                         |
| `teal-600`    | `#25a99d` | Teal active/pressed                               |
| `mint-200`    | `#cbf3f0` | Soft accent text, subtle borders, quiet badges    |
| `paper`       | `#ffffff` | Pure white — headings, max-contrast text          |
| `ink-950`     | `#07110f` | Page background                                    |
| `ink-900`     | `#0e1a18` | Card / surface                                     |
| `ink-800`     | `#142421` | Raised surface, inputs                            |
| `ink-700`     | `#1e332e` | Hairline borders                                   |
| `ink-600`     | `#2a453f` | Strong borders, hover borders                     |
| `ink-400`     | `#8aa8a2` | Muted / secondary text                            |
| `fog`         | `#e8f4f2` | Default body text (off-white, lower glare)        |

### One-time setup — add tokens to `frontend/src/input.css`

Tailwind v4 is CSS-first. Define the palette once in `@theme` so utilities like
`bg-flame-500`, `text-teal-500`, `shadow-flame` exist. Add after the `@source`
lines:

```css
@theme {
  --color-flame-400: #ffb347;
  --color-flame-500: #ff9f1c;
  --color-flame-600: #e8890a;
  --color-amber-300: #ffbf69;
  --color-teal-400:  #46cdc1;
  --color-teal-500:  #2ec4b6;
  --color-teal-600:  #25a99d;
  --color-mint-200:  #cbf3f0;
  --color-paper:     #ffffff;
  --color-fog:       #e8f4f2;
  --color-ink-400:   #8aa8a2;
  --color-ink-600:   #2a453f;
  --color-ink-700:   #1e332e;
  --color-ink-800:   #142421;
  --color-ink-900:   #0e1a18;
  --color-ink-950:   #07110f;

  /* Neon glow shadows */
  --shadow-flame: 0 10px 30px -8px rgba(255, 159, 28, 0.45);
  --shadow-teal:  0 10px 30px -8px rgba(46, 196, 182, 0.40);
}
```

Then rebuild: `cd frontend && npm run build:css`. The existing scaffold uses
`slate`/`indigo` — migrate those to these tokens as views are touched.

## Typography

- Font: keep the system/Tailwind default sans stack unless a brand font is added.
- Headings: `font-bold tracking-tight text-paper`. Hero: `text-5xl sm:text-6xl`.
  Section: `text-3xl`. Card title: `text-lg font-semibold`.
- Body: `text-fog`. Secondary/meta: `text-ink-400`.
- Eyebrow/kicker labels: `text-sm font-semibold uppercase tracking-widest text-teal-500`.
- Accent a key word in a heading with `text-teal-500` (teal glow look) — sparingly.

## Surfaces & elevation

| Layer            | Classes                                                            |
|------------------|-------------------------------------------------------------------|
| Page body        | `bg-ink-950 text-fog antialiased`                                 |
| Card / panel     | `rounded-2xl bg-ink-900 border border-ink-700 p-6`                |
| Raised / input   | `bg-ink-800 border border-ink-700`                                |
| Hover lift       | `transition hover:border-ink-600 hover:bg-ink-800`                |
| Featured panel   | add `shadow-teal` or `shadow-flame` for a glow halo               |

Use `rounded-xl`/`rounded-2xl` consistently — this UI is rounded, not sharp.

## Buttons

```html
<!-- Primary CTA (one per view) — orange with glow -->
<a class="rounded-xl bg-flame-500 px-6 py-3 font-semibold text-ink-950
          shadow-flame transition hover:bg-flame-400 active:bg-flame-600
          focus:outline-none focus-visible:ring-2 focus-visible:ring-flame-400
          focus-visible:ring-offset-2 focus-visible:ring-offset-ink-950">
  Sign in with Spotify
</a>

<!-- Secondary — teal outline -->
<a class="rounded-xl border border-teal-500 px-6 py-3 font-semibold text-teal-500
          transition hover:bg-teal-500 hover:text-ink-950
          focus-visible:ring-2 focus-visible:ring-teal-400">
  Browse forums
</a>

<!-- Ghost / tertiary -->
<a class="rounded-xl px-4 py-2 font-medium text-ink-400 transition hover:text-paper">
  Cancel
</a>
```

Note: text on `flame-500` is dark (`text-ink-950`) for contrast, not white.

## Links & navigation

- Inline link: `text-teal-500 underline-offset-4 hover:text-teal-400 hover:underline`.
- Nav item: `text-ink-400 transition hover:text-paper`; active item `text-paper`.
- Header/footer: `border-ink-800` hairlines on `bg-ink-950`.

## Forms & inputs

```html
<input class="w-full rounded-xl bg-ink-800 border border-ink-700 px-4 py-2.5
              text-fog placeholder:text-ink-400 transition
              focus:border-teal-500 focus:outline-none
              focus-visible:ring-2 focus-visible:ring-teal-500/40" />
```

- Labels: `text-sm font-medium text-fog`.
- Validation errors (ASP.NET `asp-validation-*`): style as `text-flame-400`
  (orange reads as warning here; teal is success). Success: `text-teal-500`.
- Always give interactive elements a visible focus ring (`focus-visible:ring-*`).

## Project components

**Forum card (list item)**
```html
<a class="block rounded-2xl bg-ink-900 border border-ink-700 p-5 transition
          hover:border-ink-600 hover:shadow-teal">
  <h3 class="text-lg font-semibold text-paper">Forum name</h3>
  <p class="mt-1 text-sm text-ink-400">Short description · 12 members</p>
</a>
```

**Chat message bubble**
```html
<!-- Incoming -->
<div class="max-w-md rounded-2xl rounded-bl-sm bg-ink-800 px-4 py-2 text-fog">…</div>
<!-- Own message -->
<div class="ml-auto max-w-md rounded-2xl rounded-br-sm bg-teal-500 px-4 py-2 text-ink-950">…</div>
```

**Song snippet card** — the signature element; give it a flame glow.
```html
<div class="rounded-2xl bg-ink-900 border border-ink-700 p-4 shadow-flame">
  <p class="text-xs uppercase tracking-widest text-amber-300">Now playing</p>
  <p class="mt-1 font-semibold text-paper">Track — Artist</p>
  <!-- play control uses flame-500 -->
</div>
```

**Badges/pills**: `rounded-full bg-ink-800 px-3 py-1 text-xs text-mint-200`.

## Effects

- Glow shadows (`shadow-flame`, `shadow-teal`) on hero CTAs, the active/featured
  card, and song snippets only — not on every element.
- Optional hero background: subtle radial teal→ink gradient
  (`bg-[radial-gradient(ellipse_at_top,theme(colors.ink-900),theme(colors.ink-950))]`).
- Transitions: `transition` (default ~150ms) on all hover/focus state changes.

## Accessibility & contrast

- Body text on ink: use `fog`/`paper`, never `ink-400` for long copy
  (`ink-400` is for meta/secondary only).
- On `flame-500` and `teal-500` fills, use dark text (`text-ink-950`) — white on
  these bright colors fails contrast.
- Every focusable element gets a `focus-visible` ring offset against `ink-950`.
- Don't signal state with color alone (pair with icon/text).

## Do / don't

- ✅ Tailwind utility classes only; tokens from `@theme`.
- ✅ One orange primary CTA per view; teal for everything secondary.
- ✅ Rounded corners (`rounded-xl`/`2xl`) and glow shadows for emphasis.
- ❌ No raw hex in markup, no `slate-*`/`indigo-*` (legacy scaffold colors).
- ❌ No white text on bright flame/teal fills.
- ❌ No Bootstrap, inline `<style>`, or `style="…"` attributes.

After editing views, rebuild CSS: `cd frontend && npm run build:css`.
