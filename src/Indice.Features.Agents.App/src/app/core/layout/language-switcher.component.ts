import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { LucideLanguages } from '@lucide/angular';
import { TranslatePipe } from '@ngx-translate/core';

import { AppLanguagesService } from '../services/app-languages.service';

/** A compact UI language dropdown. Renders nothing while the host offers a single language. */
@Component({
  selector: 'app-language-switcher',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LucideLanguages, TranslatePipe],
  template: `
    @if (languages.languages().length > 1) {
      <div class="dropdown dropdown-end" [class.dropdown-top]="up()">
        <button
          type="button"
          tabindex="0"
          class="btn btn-ghost btn-xs gap-1 text-base-content/60"
          [attr.aria-label]="'nav.language' | translate"
          [title]="'nav.language' | translate"
        >
          <svg lucideLanguages class="size-4" aria-hidden="true"></svg>
          <span class="font-mono text-[0.7rem]">{{ languages.selected() }}</span>
        </button>
        <ul
          tabindex="0"
          class="dropdown-content menu z-50 w-40 rounded-box border border-base-300 bg-base-100 p-1 text-base-content shadow-lg"
          [class.mb-2]="up()"
          [class.mt-2]="!up()"
        >
          @for (language of languages.languages(); track language.code) {
            <li>
              <button
                type="button"
                [class.menu-active]="language.code === languages.selected()"
                [attr.lang]="language.code.toLowerCase()"
                (click)="pick(language.code)"
              >
                {{ language.name }}
              </button>
            </li>
          }
        </ul>
      </div>
    }
  `,
})
export class LanguageSwitcherComponent {
  protected readonly languages = inject(AppLanguagesService);

  /** Open the menu upwards (at the bottom of the rail). */
  readonly up = input(false);

  protected pick(code: string): void {
    this.languages.setSelected(code);
    (document.activeElement as HTMLElement | null)?.blur();
  }
}
