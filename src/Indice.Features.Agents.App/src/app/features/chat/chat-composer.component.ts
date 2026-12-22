import { ChangeDetectionStrategy, Component, computed, input, model, output, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

import { assistantName } from '../../core/models/brand';
import { AgentInfo } from '../../core/services/dex-api.service';

const MAX_LENGTH = 2000;

const FALLBACK_AGENT_ICON = 'M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z';

/**
 * 24×24 stroked path data keyed by the semantic icon token discovery advertises
 * (`AgentsConstants.AgentIcons` server-side). The server names what a flow *is*; which glyph that
 * becomes stays a client decision, so new agents reusing a known token need no frontend change and
 * an unrecognised one degrades to the generic glyph instead of rendering blank.
 */
const ICON_PATHS: Record<string, string> = {
  sparkles:
    'M12 3c.5 3.8 2.7 6 6.5 6.5-3.8.5-6 2.7-6.5 6.5-.5-3.8-2.7-6-6.5-6.5C9.3 9 11.5 6.8 12 3z',
  book: 'M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2zM22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z',
  chat: FALLBACK_AGENT_ICON,
  gear: 'M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z',
};

/** The message input: mode picker, auto-growing textarea, character counter, send / stop control. */
@Component({
  selector: 'app-chat-composer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslatePipe],
  template: `
    <div
      [class]="centered() ? '' : 'px-4 @lg:px-6 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))]'"
    >
      <div class="mx-auto w-full max-w-3xl">
        <div
          class="rounded-[min(2rem,calc(var(--radius-box)*2))] border border-base-300 bg-base-100 p-2 text-start shadow-sm
                 @2xl:flex @2xl:items-end @2xl:gap-2
                 transition-[border-color,box-shadow] focus-within:border-primary/55 focus-within:ring-3 focus-within:ring-primary/10"
          [class.dex-brand-border]="centered()"
        >
          <textarea
            class="dex-scroll block max-h-[min(11rem,25dvh)] min-h-11 w-full min-w-0 resize-none bg-transparent
                   px-3 py-2.5 text-base leading-6 text-base-content outline-none placeholder:text-base-content/60
                   @2xl:flex-1 @2xl:ps-4
                   [field-sizing:content] [overflow-wrap:anywhere]"
            rows="1"
            [attr.maxlength]="maxLength"
            [value]="text()"
            [disabled]="streaming() || readOnly()"
            [placeholder]="readOnly() ? ('composer.readOnlyPlaceholder' | translate) : (placeholder() ?? ('composer.placeholder' | translate: { name: assistantName }))"
            (input)="onInput($event)"
            (keydown)="onKeydown($event)"
            [attr.aria-label]="'composer.messageLabel' | translate: { name: assistantName }"
          ></textarea>
          <div class="mt-1 flex items-center gap-2 @2xl:mt-0 @2xl:max-w-[45%]">
            @if (agents().length > 0) {
              <div class="min-w-0">
                <button
                  type="button"
                  class="btn btn-ghost h-11 max-w-full gap-1.5 rounded-[calc(var(--radius-selector)*1.25)] px-3 text-base-content/75
                         [anchor-name:--mode-trigger] hover:text-base-content focus-visible:outline-primary"
                  aria-haspopup="dialog"
                  (click)="picker.showModal()"
                  [disabled]="streaming() || readOnly()"
                  [attr.aria-label]="'composer.selectMode' | translate"
                  [title]="'composer.mode' | translate"
                >
                  <svg viewBox="0 0 24 24" fill="none" class="size-4 shrink-0" aria-hidden="true">
                    <path
                      [attr.d]="iconFor(activeAgent())"
                      stroke="currentColor"
                      stroke-width="2"
                      stroke-linecap="round"
                      stroke-linejoin="round"
                    />
                  </svg>
                  <span class="truncate capitalize">{{ activeAgent()?.name }}</span>
                  <svg viewBox="0 0 24 24" fill="none" class="size-3 shrink-0" aria-hidden="true">
                    <path d="M6 15l6-6 6 6" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />
                  </svg>
                </button>
                <dialog #picker [attr.aria-label]="'composer.chooseMode' | translate" class="mode-picker bg-base-100 text-base-content shadow-xl"
                        (click)="$event.target === picker && picker.close()"
                >
                  <div class="p-2 pb-[max(0.5rem,env(safe-area-inset-bottom))]">
                    <div class="flex items-center justify-between ps-3 text-sm font-semibold">
                      {{ 'composer.chooseMode' | translate }}
                      <button type="button" class="btn btn-ghost btn-circle size-11 text-lg" [attr.aria-label]="'composer.closeModes' | translate" (click)="picker.close()">×</button>
                    </div>
                    <ul class="space-y-1">
                      @for (agent of agents(); track agent.name) {
                        <li>
                          <!-- Two rows per flow: icon + name, then the description beneath it. -->
                          <button
                            type="button"
                            class="flex w-full items-start gap-2.5 rounded-field px-3 py-2.5 text-start text-sm
                                   [overflow-wrap:anywhere] hover:bg-base-200 focus-visible:outline-primary aria-current:bg-primary/10"
                            (click)="selectedAgent.set(agent.name); picker.close()"
                            [attr.aria-current]="agent.name === activeAgent()?.name ? 'true' : null"
                          >
                            <svg
                              viewBox="0 0 24 24"
                              fill="none"
                              class="mt-0.5 size-4 shrink-0 text-primary"
                              aria-hidden="true"
                            >
                              <path
                                [attr.d]="iconFor(agent)"
                                stroke="currentColor"
                                stroke-width="1.8"
                                stroke-linecap="round"
                                stroke-linejoin="round"
                              />
                            </svg>
                            <span class="flex min-w-0 flex-1 flex-col gap-0.5">
                              <span class="flex w-full items-center gap-1.5">
                                <span class="font-medium capitalize">
                                  {{ agent.name }}
                                </span>
                                @if (agent.name === activeAgent()?.name) {
                                  <svg
                                    viewBox="0 0 24 24"
                                    fill="none"
                                    class="ml-auto size-3.5 shrink-0 text-primary"
                                    aria-hidden="true"
                                  >
                                    <path
                                      d="M5 13l4 4L19 7"
                                      stroke="currentColor"
                                      stroke-width="2"
                                      stroke-linecap="round"
                                      stroke-linejoin="round"
                                    />
                                  </svg>
                                }
                              </span>
                              <span
                                class="whitespace-normal text-[0.8125rem] leading-snug text-base-content/70"
                              >
                                {{ agent.description }}
                              </span>
                            </span>
                          </button>
                        </li>
                      }
                    </ul>
                  </div>
                </dialog>
              </div>
            }
            <div class="ms-auto flex shrink-0 items-center gap-2">
              @if (text().length) {
                <span
                  class="font-mono text-[0.7rem] tabular-nums text-base-content/60"
                  [class.text-warning]="text().length > maxLength - 100"
                >
                  {{ text().length }}/{{ maxLength }}
                </span>
              }

              @if (streaming()) {
                <button
                  type="button"
                  class="btn btn-circle btn-neutral size-11 shadow-none"
                  (click)="stop.emit()"
                  [attr.aria-label]="'composer.stopGenerating' | translate"
                  [title]="'composer.stop' | translate"
                >
                  <span class="inline-block size-3.5 rounded-[3px] bg-current"></span>
                </button>
              } @else {
                <button
                  type="button"
                  class="dex-brand-send btn btn-circle btn-primary size-11 shadow-none disabled:bg-base-200 disabled:text-base-content/35"
                  [disabled]="!canSend()"
                  (click)="emitSend()"
                  [attr.aria-label]="'composer.sendMessage' | translate"
                  [title]="'composer.send' | translate"
                >
                  <svg viewBox="0 0 24 24" fill="none" class="size-5" aria-hidden="true">
                    <path
                      d="M12 19V5M5 12l7-7 7 7"
                      stroke="currentColor"
                      stroke-width="2"
                      stroke-linecap="round"
                      stroke-linejoin="round"
                    />
                  </svg>
                </button>
              }
            </div>
          </div>
        </div>

        @if (readOnly()) {
          <p class="mt-2 text-center text-xs text-base-content/70">{{ 'composer.readOnlyHint' | translate }}</p>
        } @else {
          <p class="mt-2 hidden text-center text-xs text-base-content/60 @lg:pointer-fine:block">{{ 'composer.hint' | translate }}</p>
        }
      </div>
    </div>
  `,
  styles: `
    .mode-picker {
      position: fixed;
      inset: auto 0 0;
      margin: auto;
      width: 100%;
      max-width: none;
      max-height: 85dvh;
      overflow-y: auto;
      overscroll-behavior: contain;
      border-radius: var(--radius-box) var(--radius-box) 0 0;
    }
    .mode-picker::backdrop {
      background: color-mix(in oklch, var(--color-neutral) 25%, transparent);
    }
    @container (min-width: 32rem) {
      .mode-picker {
        inset: 0;
        width: 21rem;
        border: 1px solid var(--color-base-300);
        border-radius: var(--radius-box);
      }
      .mode-picker::backdrop { background: transparent; }
      @supports (position-area: top span-right) {
        .mode-picker {
          position-anchor: --mode-trigger;
          position-area: top span-right;
          position-try-fallbacks: flip-block;
          position-try-order: most-height;
          inset: auto;
          margin: 0.5rem 0;
          max-height: calc(100% - 1rem);
        }
        @container (min-width: 42rem) {
          .mode-picker { position-area: top span-left; }
        }
      }
    }
  `,
})
export class ChatComposerComponent {
  /** Display name of the assistant. */
  protected readonly assistantName = assistantName;

  readonly streaming = input(false);
  /** When the conversation is read-only the composer is disabled entirely — no new turns can be sent. */
  readonly readOnly = input(false);
  /** Rendered mid-canvas (new session): drop the pinned bar chrome, keep only the input box. */
  readonly centered = input(false);
  /** Overrides the input's placeholder; by default it is the translated "Ask {name} anything…". */
  readonly placeholder = input<string | null>(null);
  /** The modes (agents) the user can pick from; the picker hides when empty. */
  readonly agents = input<AgentInfo[]>([]);
  /** Two-way: the picked agent name — `null` until the user picks, meaning the first discovered agent. */
  readonly selectedAgent = model<string | null>(null);

  readonly send = output<string>();
  readonly stop = output<void>();

  protected readonly maxLength = MAX_LENGTH;
  protected readonly text = signal('');
  protected readonly canSend = computed(() => this.text().trim().length > 0 && !this.streaming() && !this.readOnly());

  /** The agent shown on the picker trigger — the explicit pick, else the first discovered one. */
  protected readonly activeAgent = computed<AgentInfo | null>(() => {
    const agents = this.agents();
    return agents.find((agent) => agent.name === this.selectedAgent()) ?? agents[0] ?? null;
  });

  /** Resolve a flow's advertised icon token to a glyph, falling back when it is absent or unknown. */
  protected iconFor(agent: AgentInfo | null | undefined): string {
    const token = agent?.icon;
    return (token ? ICON_PATHS[token.toLowerCase()] : undefined) ?? FALLBACK_AGENT_ICON;
  }

  protected onInput(event: Event): void {
    const area = event.target as HTMLTextAreaElement;
    this.text.set(area.value);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      this.emitSend();
    }
  }

  protected emitSend(): void {
    const value = this.text().trim();
    if (!value || this.streaming() || this.readOnly()) {
      return;
    }
    this.send.emit(value);
    this.text.set('');
  }
}
