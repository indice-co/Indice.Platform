import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '@indice/ng-auth';
import { TranslatePipe } from '@ngx-translate/core';

import { assistantName } from '../models/brand';

/** Landing page shown after sign-out (post_logout_redirect_uri). */
@Component({
  selector: 'app-logged-out',
  imports: [RouterLink, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex min-h-screen flex-col items-center justify-center gap-6 bg-base-200 p-6 text-center">
      <div>
        <h1 class="text-2xl font-semibold text-base-content">{{ 'auth.signedOut' | translate }}</h1>
        <p class="mt-2 text-base-content/60">{{ 'auth.signInAgain' | translate: { name: assistantName } }}</p>
      </div>
      <div class="flex flex-col items-center gap-3 sm:flex-row sm:justify-center">
        <button type="button" class="btn btn-primary rounded-full" (click)="signIn()">{{ 'auth.signIn' | translate }}</button>
        <a routerLink="/" class="btn btn-ghost rounded-full text-base-content/60">{{ 'auth.continueAsGuest' | translate }}</a>
      </div>

    </div>
  `,
})
export class LoggedOutComponent {
  private readonly auth = inject(AuthService);
  /** Display name of the assistant. */
  protected readonly assistantName = assistantName;

  signIn(): void {
    this.auth.signinRedirect({ location: '/' });
  }
}
