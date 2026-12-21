import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  input,
  output,
  viewChild,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslatePipe } from '@ngx-translate/core';

import { assistantName, brandLogo, brandLogoThinking } from '../../core/models/brand';
import { ChatCitationsComponent } from './chat-citations.component';
import { ChatMessagePartComponent } from './chat-message-part.component';
import { ThreadMessage } from './chat.models';
import { isTextPart } from './parts/part-contracts';

/**
 * The scrolling conversation: message bubbles, live streaming answer, citations and empty state.
 * `step` and `error` are translation keys, or server text the `translate` pipe passes through.
 */
@Component({
  selector: 'app-chat-thread',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonModule, ChatCitationsComponent, ChatMessagePartComponent, TranslatePipe],
  template: `
    <div #scroller class="dex-scroll dex-canvas h-full overflow-y-auto">
        <div class="mx-auto w-full max-w-3xl px-4 py-5 [overflow-wrap:anywhere] @lg:px-6 @lg:py-8">
        @if (busy()) {
          <div class="flex h-64 items-center justify-center">
            <span class="loading loading-ring loading-lg text-primary/60"></span>
          </div>
        } @else if (messages().length === 0 && !streaming()) {
          <!-- Empty: the new-session hero (and centered composer) is rendered by the chat page — unless there is an error,
               such as a deep-linked conversation that could not start. -->
          @if (error()) {
            <ng-container [ngTemplateOutlet]="errorAlert" />
          }
        } @else {
          <div class="flex flex-col gap-6">
            @for (turn of turns(); track $index) {
              @if (turn.message.role === 'User') {
                <div class="dex-rise flex justify-end">
                  <div
                      class="min-w-0 max-w-[90%] whitespace-pre-wrap rounded-[calc(var(--radius-box)*1.375)] @lg:max-w-[85%]
                           bg-[var(--user-message-bg,var(--color-primary))] px-4 py-2.5 text-[0.95rem] leading-relaxed
                           text-[color:var(--user-message-content,var(--color-primary-content))]"
                  >
                    <!-- Text only: a user turn can also carry structured payload (a HITL answer), whose value is a
                         data URI that must never reach the bubble — on send or on reload from history. -->
                    @for (contentPart of turn.message.content.parts; track $index) {
                      @if (isText(contentPart.contentType)) {
                        <div class="{{contentPart.contentType}}">
                        {{ contentPart.value }}
                        </div>
                      }
                    }
                  </div>
                </div>
              } @else {
                <div class="dex-rise flex gap-3">
                  <img
                    [src]="logo()"
                    [alt]="assistantName"
                      class="size-8 shrink-0 rounded-full object-contain"
                  />
                  <div class="min-w-0 flex-1">
                    <!-- One block per part, spaced: still one answer, but an image or an options row is not welded into the prose card. -->
                    <div class="flex flex-col gap-3">
                      @for (contentPart of turn.message.content.parts; track $index) {
                        <app-chat-message-part
                          [part]="contentPart"
                          [first]="$first"
                          [interactive]="turn.isLatest && !streaming()"
                          (pick)="pick.emit($event)"
                        />
                      }
                    </div>

                            @if (turn.message.citations?.length || turn.message.messageId || turn.questionNumber !== null) {
                              <app-chat-citations [citations]="turn.message.citations ?? []">
                                @if (turn.message.messageId) {
                                  <div feedback role="group" aria-label="Rate this answer"
                                    class="-ms-2 flex shrink-0 items-center pointer-coarse:-ms-3.5"
                                  >
                                    <button
                                      type="button"
                                      class="grid size-8 place-items-center rounded-field bg-transparent text-base-content/60
                                             hover:text-base-content focus-visible:outline-2 aria-pressed:text-base-content pointer-coarse:size-11"
                                      (click)="toggleLike(turn.message, true)"
                                      [attr.aria-pressed]="turn.message.liked === true"
                                      [attr.aria-label]="'thread.goodAnswer' | translate"
                                      [title]="'thread.goodAnswer' | translate"
                                    >
                                      <svg viewBox="0 0 24 24" [attr.fill]="turn.message.liked === true ? 'currentColor' : 'none'" class="size-4" aria-hidden="true">
                                        <path
                                          d="M14 9V5a3 3 0 0 0-3-3l-4 9v11h11.28a2 2 0 0 0 2-1.7l1.38-9a2 2 0 0 0-2-2.3zM7 22H4a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2h3"
                                          stroke="currentColor"
                                          stroke-width="2"
                                          stroke-linecap="round"
                                          stroke-linejoin="round"
                                        />
                                      </svg>
                                    </button>
                                    <button
                                      type="button"
                                      class="grid size-8 place-items-center rounded-field bg-transparent text-base-content/60
                                             hover:text-base-content focus-visible:outline-2 aria-pressed:text-base-content pointer-coarse:size-11"
                                      (click)="toggleLike(turn.message, false)"
                                      [attr.aria-pressed]="turn.message.liked === false"
                                      [attr.aria-label]="'thread.badAnswer' | translate"
                                      [title]="'thread.badAnswer' | translate"
                                    >
                                      <svg viewBox="0 0 24 24" [attr.fill]="turn.message.liked === false ? 'currentColor' : 'none'" class="size-4" aria-hidden="true">
                                        <path
                                          d="M10 15v4a3 3 0 0 0 3 3l4-9V2H5.72a2 2 0 0 0-2 1.7l-1.38 9a2 2 0 0 0 2 2.3zM17 2h3a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2h-3"
                                          stroke="currentColor"
                                          stroke-width="2"
                                          stroke-linecap="round"
                                          stroke-linejoin="round"
                                        />
                                      </svg>
                                    </button>
                                  </div>
                                }
                            @if (turn.questionNumber !== null) {
                              <div
                                class="ms-auto flex shrink-0 items-center gap-1.5 font-mono text-xs
                                       tabular-nums text-base-content/45"
                                [title]="'thread.questionsUsed' | translate"
                              >
                                <span
                                  class="inline-block size-2.5 rounded-full"
                                  [style.background-color]="turn.dotColor"
                                ></span>
                                {{ turn.questionNumber }}/{{ questionsTotal() }}
                              </div>
                            }
                              </app-chat-citations>
                            }
                </div>
                </div>
              }
            }

            @if (streaming()) {
              <div class="dex-rise flex gap-3">
                <img
                  [src]="thinkingLogo()"
                  [alt]="assistantName"
                    class="size-8 shrink-0 rounded-full object-contain"
                />
                <div class="min-w-0 flex-1">
                  @if (step() && !hasStreamContent()) {
                    <div
                      class="inline-flex items-center gap-2 rounded-selector bg-base-100 px-3 py-1.5
                             text-sm text-base-content/60 ring-1 ring-base-300"
                    >
                      <span class="dex-brand-dots loading loading-dots loading-xs text-primary"></span>
                      {{ step()! | translate }}
                    </div>
                  } @else if (streamingMessage(); as live) {
                    <div class="flex flex-col gap-3">
                      <!-- Nothing on a still-streaming answer is actionable yet — interactive defaults to false. -->
                      @for (contentPart of live.content.parts; track $index) {
                        <app-chat-message-part [part]="contentPart" [first]="$first" [caret]="$last" />
                      }
                    </div>
                    @if ((live.citations ?? []).length > 0) {
                      <app-chat-citations [citations]="live.citations ?? []" />
                    }
                  }
                </div>
              </div>
            }

            @if (error()) {
              <ng-container [ngTemplateOutlet]="errorAlert" />
            }
          </div>
        }

        <ng-template #errorAlert>
          <div role="alert" class="alert alert-error border-0 text-sm shadow-sm">
            <svg viewBox="0 0 24 24" fill="none" class="size-5 shrink-0" aria-hidden="true">
              <circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="2" />
              <path d="M12 8v5M12 16h.01" stroke="currentColor" stroke-width="2" stroke-linecap="round" />
            </svg>
            <span>{{ error()! | translate }}</span>
            @if (retryable()) {
              <button type="button" class="btn btn-sm" (click)="retry.emit()">{{ 'thread.tryAgain' | translate }}</button>
            }
          </div>
        </ng-template>

        <div #anchor></div>
      </div>
    </div>
  `,
})
export class ChatThreadComponent {
  /** Brand mark of the active theme, used as the assistant avatar. */
  protected readonly logo = brandLogo;
  /** The same mark beside the reply being written, animated when the theme has a thinking version. */
  protected readonly thinkingLogo = brandLogoThinking;
  /** Display name of the assistant. */
  protected readonly assistantName = assistantName;

  readonly messages = input<ThreadMessage[]>([]);
  readonly streaming = input(false);
  readonly streamingMessage = input<ThreadMessage | null>(null);
  readonly step = input<string | null>(null);
  readonly error = input<string | null>(null);
  /** Whether the error offers to try again (a deep-linked conversation that could not start). */
  readonly retryable = input(false);
  readonly retry = output<void>();
  readonly busy = input(false);
  readonly questionsTotal = input<number | null>(null);

  /** Emits text the user picked from an interactive part (an option, a confirmation button), to be sent as the next user message. */
  readonly pick = output<string>();
  /** Emits when the user rates an assistant answer: `like` true/false, or null to clear the rating. */
  readonly likeChanged = output<{ messageId: string; like: boolean | null }>();

  /** Which parts of a user turn its bubble prints; see the template. */
  protected readonly isText = isTextPart;

  /** Like/dislike toggle — clicking the active thumb again clears the rating. */
  protected toggleLike(message: ThreadMessage, like: boolean): void {
    if (!message.messageId) {
      return;
    }
    this.likeChanged.emit({ messageId: message.messageId, like: message.liked === like ? null : like });
  }

  /** Whether the streaming answer has any visible content yet — until then the step chip shows. */
  protected readonly hasStreamContent = computed(
    () => this.streamingMessage()?.content.parts?.some((part) => part.value) ?? false,
  );

  /**
   * Messages annotated with usage: only the latest assistant answer carries the counter — the
   * questions used so far, clamped to the total so the non-persisted limit-reached reply reads as
   * the cap (5/5, not 6/5). The dot hue runs green (fresh) → red (at the cap): 120 → 0 by used/total.
   *
   * `isLatest` marks the last message in the thread, which is what keeps an interactive part (a
   * multiple-choice list) actionable: picking an option appends a user message, so the list stops
   * being last and disables itself — no per-part "spent" flag to track or persist.
   */
  protected readonly turns = computed(() => {
    const total = this.questionsTotal();
    const messages = this.messages();
    let lastAssistantIndex = -1;
    let answered = 0;
    messages.forEach((message, index) => {
      if (message.role === 'Assistant') {
        lastAssistantIndex = index;
        answered++;
      }
    });
    return messages.map((message, index) => {
      const isLatest = index === messages.length - 1;
      if (index !== lastAssistantIndex || total === null || total === 0) {
        return { message, isLatest, questionNumber: null, dotColor: null };
      }
      const questionNumber = Math.min(answered, total);
      const hue = Math.round(120 * (1 - questionNumber / total));
      return { message, isLatest, questionNumber, dotColor: `hsl(${hue} 70% 45%)` };
    });
  });

  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');

  constructor() {
    // Keep the view pinned to the latest content as messages stream in.
    afterRenderEffect(() => {
      // Track the signals that grow the thread.
      this.messages().length;
      this.streamingMessage();
      this.step();
      this.streaming();
      const element = this.scroller()?.nativeElement;
      if (element) {
        element.scrollTop = element.scrollHeight;
      }
    });
  }
}
