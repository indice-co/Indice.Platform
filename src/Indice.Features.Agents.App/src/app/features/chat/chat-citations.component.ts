import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

import { ICitation } from '../../core/services/dex-api.service';

/**
 * Feedback and sources sit beneath the answer, with usage at the far end. Sources expand below.
 */
@Component({
  selector: 'app-chat-citations',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div class="mt-1">
      <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
        <ng-content select="[feedback]" />
        @if (citations().length > 0) {
          <button
            type="button"
            class="inline-flex min-h-8 max-w-full flex-wrap items-center gap-1 rounded-field text-xs font-medium
                   text-base-content/70 transition hover:text-base-content pointer-coarse:min-h-11"
            (click)="expanded.set(!expanded())"
            [attr.aria-expanded]="expanded()"
            [attr.aria-label]="'citations.toggle' | translate"
          >
            <svg
              viewBox="0 0 24 24"
              fill="none"
              class="size-3 transition-transform"
              [class.rotate-180]="expanded()"
              aria-hidden="true"
            >
              <path d="M6 9l6 6 6-6" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
            {{ (citations().length === 1 ? 'citations.countOne' : 'citations.countMany') | translate: { count: citations().length } }}
            @for (favicon of sourceFavicons(); track favicon) {
              <img [src]="favicon" alt="" width="16" height="16" class="rounded-sm" />
            }
          </button>
        }
        <ng-content />
      </div>
      @if (expanded()) {
        <ul [attr.aria-label]="'citations.sources' | translate" class="mt-2 divide-y divide-base-300 overflow-hidden rounded-box border border-base-300 bg-base-100">
          @for (source of sources(); track $index) {
            <li class="relative flex items-start gap-2.5 px-3 py-2.5 text-start has-[a]:hover:bg-base-200">
              <span class="inline-grid min-h-5 min-w-5 shrink-0 place-items-center rounded-full bg-base-200 px-1 text-xs font-medium whitespace-nowrap tabular-nums text-base-content/75">
                {{ source.number }}
              </span>
              <div class="min-w-0 flex-1 text-sm font-medium text-base-content [overflow-wrap:anywhere]">
                @if (source.url) {
                  <a [href]="source.url" target="_blank" rel="noopener noreferrer"
                     class="after:absolute after:inset-0 focus-visible:outline-none focus-visible:after:ring-2 focus-visible:after:ring-primary focus-visible:after:ring-inset">
                    <span class="sr-only">{{ 'citations.openNumbered' | translate: { number: source.number } }}: </span>{{ source.heading || ('citations.source' | translate) }}
                  </a>
                } @else {
                  {{ source.heading || ('citations.source' | translate) }}
                }
                @if (source.context) {
                  <p class="mt-0.5 text-xs font-normal text-base-content/65">{{ source.context }}</p>
                }
              </div>
              @if (source.url) {
                <svg viewBox="0 0 24 24" fill="none" class="mt-0.5 size-4 shrink-0 text-base-content/60" aria-hidden="true">
                  <path
                    d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6M15 3h6v6M10 14L21 3"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                    stroke-linejoin="round"
                  />
                </svg>
              }
            </li>
          }
        </ul>
      }
    </div>
  `,
})
export class ChatCitationsComponent {
  readonly citations = input<ICitation[]>([]);

  protected readonly sources = computed(() => this.citations().map((citation, index) => {
    const path = citation.headingPath?.split(/\s+>\s+/).map(segment => segment.trim()).filter(Boolean) ?? [];
    const heading = path.pop() || citation.title?.trim();
    const context = path.join(' › ') || citation.title?.trim();
    return {
      number: citation.number ?? index + 1,
      heading,
      context: context === heading ? undefined : context,
      url: citation.sourceUrl,
    };
  }));

  /** Favicons of the distinct source origins, for the collapsed row; citations without a parseable URL are skipped. */
  protected readonly sourceFavicons = computed(() => {
    const origins = new Set<string>();
    for (const citation of this.citations()) {
      if (!citation.sourceUrl) {
        continue;
      }
      try {
        origins.add(new URL(citation.sourceUrl).origin);
      } catch {
        // Relative or malformed source URLs carry no origin to resolve a favicon from.
      }
    }
    return Array.from(origins, (origin) => this.getFaviconUrl(origin) || `${origin}/favicon.ico`);
  });

  /**
   * Get favicon URL from a domain using Google's favicon service
   * @param {string} domain - The domain name or full URL
   * @returns {string} - Direct favicon URL
   */
  getFaviconUrl(domain: string) : string | null {
    try {
      // Extract hostname if a full URL is provided
      const hostname = new URL(domain).hostname;
      return `https://www.google.com/s2/favicons?sz=64&domain=${hostname}`;
    } catch (error) {
      return null;
    }
  }

  /** Collapsed by default; the list renders only on demand. */
  protected readonly expanded = signal(false);
}
