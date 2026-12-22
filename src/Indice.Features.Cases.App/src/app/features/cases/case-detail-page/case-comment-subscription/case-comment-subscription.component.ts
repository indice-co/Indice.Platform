import { Component, inject, input, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { TranslatePipe } from '@ngx-translate/core';
import { LucideBellOff, LucideBellRing } from '@lucide/angular';
import { CasesApiService, UpdateCaseSubscriptionRequest } from 'src/app/core/services/cases-api.service';
import { ToastType, TranslatedToasterService } from 'src/app/shared/services/translated-toaster.service';

/**
 * The bell of a case: the current user subscribes to its new comments, or mutes the subscription.
 * Off when the user never subscribed or muted it. Shown once the subscription has loaded.
 */
@Component({
  selector: 'app-case-comment-subscription',
  imports: [TranslatePipe, LucideBellOff, LucideBellRing],
  template: `
    @if (subscription.hasValue()) {
      <button type="button" [attr.aria-pressed]="subscribed()" [disabled]="saving()"
        class="btn border-base-300 bg-base-100 hover:bg-base-200"
        [title]="(subscribed() ? 'caseDetails.subscription.onHint' : 'caseDetails.subscription.offHint') | translate" (click)="toggle()">
        @if (saving()) {
          <span class="loading loading-spinner loading-sm"></span>
        } @else if (subscribed()) {
          <svg lucideBellRing class="size-4"></svg>
        } @else {
          <svg lucideBellOff class="size-4 text-base-content/60"></svg>
        }
        {{ 'caseDetails.subscription.label' | translate }}
      </button>
    }
  `,
  // off is a quiet paper button; on is marked with the highlighter of the reference number, in place of daisyUI's grey look for aria-pressed="true"
  styles: `
    .btn[aria-pressed=true] {
      border-color: color-mix(in oklab, var(--app-highlight) 60%, transparent);
      background-color: color-mix(in oklab, var(--app-highlight) var(--mark, 16%), var(--color-base-100));
    }
    .btn[aria-pressed=true]:hover { --mark: 28%; }
    .btn[aria-pressed=true] svg { fill: var(--app-highlight); }
  `
})
export class CaseCommentSubscriptionComponent {
  private readonly _api = inject(CasesApiService);
  private readonly _toaster = inject(TranslatedToasterService);

  public readonly caseId = input.required<string>();

  protected readonly subscription = rxResource({
    params: () => this.caseId(),
    stream: ({ params }) => this._api.getCaseSubscription(params)
  });
  /** Whether the user gets the notifications: subscribed and not muted. Follows the loaded subscription, then the user's clicks. */
  protected readonly subscribed = linkedSignal(() => {
    const subscription = this.subscription.hasValue() ? this.subscription.value() : undefined;
    return !!subscription?.isSubscribed && !subscription.isMuted;
  });
  protected readonly saving = signal(false);

  protected toggle(): void {
    const subscribed = !this.subscribed();
    this.saving.set(true);
    this._api.updateCaseSubscription(this.caseId(), new UpdateCaseSubscriptionRequest({ isMuted: !subscribed })).subscribe({
      next: () => {
        this.saving.set(false);
        this.subscribed.set(subscribed);
        this._toaster.show(ToastType.Success, undefined, subscribed ? 'toasts.caseSubscribed.body' : 'toasts.caseUnsubscribed.body', 4000);
      },
      // the problem details interceptor reports the failure; the bell stays as it was
      error: () => this.saving.set(false)
    });
  }
}
