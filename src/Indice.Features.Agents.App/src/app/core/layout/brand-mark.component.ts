import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';

import { brandLogo, brandLogoAdorner, brandLogoIdle, brandLogoThinking } from '../models/brand';

const LOGOS = { still: brandLogo, idle: brandLogoIdle, thinking: brandLogoThinking };

/**
 * The assistant's mark: the theme's logo in one of its three states, with the theme's adorner (`--app-logo-adorner`,
 * a Santa hat for instance) laid over it.
 *
 * The adorner is an overlay on a canvas twice the mark and centred on it, so the mark keeps its place and its size with
 * or without one, and the adorner may hang outside it. Size the host: `<app-brand-mark class="size-8" />`.
 */
@Component({
  selector: 'app-brand-mark',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'relative block shrink-0' },
  template: `
    <img [src]="logo()" [alt]="alt()" class="size-full rounded-full object-contain" />
    @if (adorner(); as image) {
      <img
        [src]="image"
        alt=""
        aria-hidden="true"
        class="pointer-events-none absolute -inset-1/2 size-[200%] max-w-none"
        (error)="failed.set(image)"
      />
    }
  `,
})
export class BrandMarkComponent {
  /** Which image of the mark to show: at rest, waiting for a question, or writing a reply. */
  readonly state = input<keyof typeof LOGOS>('still');
  /** Text alternative of the mark; empty where the mark is decoration. */
  readonly alt = input('');

  protected readonly logo = computed(() => LOGOS[this.state()]());
  /** An adorner that could not be loaded: left out, so no broken image shows over the mark. */
  protected readonly failed = signal<string | null>(null);
  protected readonly adorner = computed(() => {
    const image = brandLogoAdorner();
    return image && image !== this.failed() ? image : null;
  });
}
