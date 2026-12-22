import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { LucideArrowUp } from '@lucide/angular';
import { TranslatePipe } from '@ngx-translate/core';

import { HitlRequest } from './part-contracts';

/**
 * Renders a `application/vnd.indice.hitl-request+json` part: the question the workflow is blocked on, and a field to
 * answer it in. Submitting emits the typed text, which the chat page sends as the next user message — the same
 * `pick` path `ChatOptionsComponent` and `ChatConfirmComponent` already use.
 *
 * This form is an affordance, not the mechanism: the chat page attaches the structured answer to *whatever* the next
 * user turn is, so answering in the composer instead works identically. That is why nothing here knows about
 * `requestId` or the response media type.
 *
 * Locks itself on the first submit so a double-click cannot fire two turns before the user message lands;
 * `disabled` is the outer rule (only the last message in the thread stays actionable).
 */
@Component({
  selector: 'app-chat-hitl',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LucideArrowUp, TranslatePipe],
  template: `
    @if (request(); as ask) {
      <div class="flex w-full max-w-sm items-center gap-2 rounded-[min(2rem,calc(var(--radius-box)*2))]
                  border border-base-300 bg-base-100 p-1 ps-4 transition-[border-color,box-shadow]
                  focus-within:border-primary/55 focus-within:ring-3 focus-within:ring-primary/10">
        <label class="flex min-w-0 flex-1">
          <span class="sr-only">{{ ask.text || ('hitl.yourAnswer' | translate) }}</span>
          <input
            type="text"
            class="h-9 min-w-0 flex-1 bg-transparent text-base text-base-content outline-none disabled:text-base-content/60"
            [value]="answer()"
            [disabled]="locked()"
            (input)="onInput($event)"
            (keydown)="onKeydown($event)"
          />
        </label>
        <button
          type="button"
          class="dex-brand-send btn btn-circle btn-primary size-9 shrink-0 shadow-none pointer-coarse:size-11
                 disabled:bg-base-200 disabled:text-base-content/35"
          [attr.aria-label]="'hitl.sendAnswer' | translate"
          [title]="'hitl.sendAnswer' | translate"
          [disabled]="locked() || !canSubmit()"
          (click)="submit()"
        >
          <svg lucideArrowUp class="size-5" aria-hidden="true"></svg>
        </button>
      </div>
    }
  `,
})
export class ChatHitlComponent {
  /** The request to render, or null when the part carried nothing parseable. */
  readonly request = input<HitlRequest | null>(null);
  /** Whether the request is spent — set by the thread for anything that is no longer the latest message. */
  readonly disabled = input(false);

  /** Emits the typed answer, to be sent as the next user message. */
  readonly pick = output<string>();

  protected readonly answer = signal('');

  /** Guards against a second submit landing before the sent message pushes this form out of last position. */
  private readonly picked = signal(false);

  protected readonly locked = computed(() => this.disabled() || this.picked());
  protected readonly canSubmit = computed(() => this.answer().trim().length > 0);

  protected onInput(event: Event): void {
    this.answer.set((event.target as HTMLInputElement).value);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.isComposing) {
      event.preventDefault();
      this.submit();
    }
  }

  protected submit(): void {
    const value = this.answer().trim();
    if (this.locked() || !value) {
      return;
    }
    this.picked.set(true);
    this.pick.emit(value);
  }
}
