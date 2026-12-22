import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideHistory, LucidePanelLeft, LucideSearch, LucideSquarePen } from '@lucide/angular';
import { TranslatePipe } from '@ngx-translate/core';

import { assistantName, hideAccount, hideAssistantTagline } from '../models/brand';
import { AppLanguagesService } from '../services/app-languages.service';
import { ConversationListItem } from '../services/dex-api.service';
import { LocalizedDatePipe } from '../services/localized-date.pipe';
import { PoweredByComponent } from './powered-by.component';
import { SidebarAccountComponent } from './sidebar-account.component';

export type RailAction = 'toggle' | 'search' | 'history';

/**
 * The application rail: brand, new chat, search, the caller's conversations and the account
 * anchor at the bottom. Presentational — the shell owns the data and the routing.
 *
 * Two shapes share one component: `collapsed` renders the desktop icon strip, and the same
 * expanded markup serves both the wide desktop rail and the mobile drawer.
 */
@Component({
  selector: 'app-sidebar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LocalizedDatePipe, RouterLink, PoweredByComponent, SidebarAccountComponent,
    LucideHistory, LucidePanelLeft, LucideSearch, LucideSquarePen, TranslatePipe],
  template: `
    <aside class="flex h-full w-full flex-col bg-[var(--sidebar-bg,var(--color-base-100))]">
      <!-- Name + collapse control -->
      <div class="flex shrink-0 items-center gap-2 px-2 pt-2">
        @if (!collapsed()) {
          <!-- The name, then a lighter "AI" that says what it is unless the theme sets --hide-assistant-tagline. -->
          <a [routerLink]="embed() ? null : '/'" class="min-w-0 truncate ps-2 text-lg font-semibold tracking-tight" (click)="navigated.emit()">
            <span>{{ assistantName }}</span>
            @if (!hideTagline()) {
              <span class="font-medium text-base-content/65">&ngsp;{{ 'sidebar.tagline' | translate }}</span>
            }
          </a>
        }
        <button type="button" class="btn btn-ghost h-11 shrink-0 rounded-field p-0"
                [class.w-full]="collapsed()" [class.w-11]="!collapsed()" [class.ms-auto]="!collapsed()"
                (click)="toggle.emit('toggle')"
                [attr.aria-expanded]="!collapsed()" [attr.aria-label]="(collapsed() ? 'sidebar.expand' : 'sidebar.collapse') | translate"
                [title]="(collapsed() ? 'sidebar.expand' : 'sidebar.collapse') | translate">
          <svg lucidePanelLeft class="size-5" aria-hidden="true"></svg>
        </button>
      </div>

      <!-- New chat -->
      <div class="shrink-0 px-2 pt-3">
        <button type="button" class="btn btn-ghost h-11 w-full gap-3 rounded-field px-2 font-medium"
                [class.justify-start]="!collapsed()" (click)="onCreate()"
                [attr.aria-label]="'sidebar.newChat' | translate" [title]="'sidebar.newChat' | translate">
          <svg lucideSquarePen class="size-5 shrink-0" aria-hidden="true"></svg>
          @if (!collapsed()) { {{ 'sidebar.newChat' | translate }} }
        </button>
      </div>

      <!-- Search -->
      <div class="shrink-0 px-2 pb-3">
        @if (collapsed()) {
          <button
            type="button"
            class="btn btn-ghost h-11 w-full rounded-field p-0"
            (click)="toggle.emit('search')"
            [attr.aria-label]="'sidebar.search' | translate"
            [title]="'sidebar.search' | translate"
          >
            <svg lucideSearch class="size-5" aria-hidden="true"></svg>
          </button>
          <button type="button" class="btn btn-ghost h-11 w-full rounded-field p-0"
                  (click)="toggle.emit('history')" [attr.aria-label]="'sidebar.history' | translate" [title]="'sidebar.history' | translate">
            <svg lucideHistory class="size-5" aria-hidden="true"></svg>
          </button>
        } @else {
          <label
            class="flex h-11 items-center gap-3 rounded-field px-2 hover:bg-base-content/5 focus-within:bg-base-100 focus-within:ring-1 focus-within:ring-base-300"
          >
            <svg lucideSearch class="size-5 shrink-0" aria-hidden="true"></svg>
            <input
              #searchBox
              type="search"
              class="min-w-0 flex-1 bg-transparent py-2 text-sm outline-none placeholder:text-base-content/75"
              [placeholder]="'sidebar.search' | translate"
              [attr.aria-label]="'sidebar.search' | translate"
              [value]="search()"
              (input)="onSearch($event)"
            />
          </label>
        }
      </div>

      <!-- Delete failures surface here; the rail is the only place the list is shown. -->
      @if (error(); as message) {
        <div class="shrink-0 px-3 pb-2">
          <div role="alert" class="alert alert-error alert-soft px-3 py-2 text-xs">
            <span class="flex-1">{{ collapsed() ? '!' : (message | translate) }}</span>
            <button
              type="button"
              class="btn btn-ghost btn-xs btn-circle"
              (click)="dismissError.emit()"
              [attr.aria-label]="'common.dismiss' | translate"
            >
              &#10005;
            </button>
          </div>
        </div>
      }

      <!-- Conversations -->
      <nav #history tabindex="-1" [attr.aria-label]="'sidebar.recentConversations' | translate" class="dex-scroll min-h-0 flex-1 overflow-x-hidden overflow-y-auto px-2 pb-3">
        @if (!collapsed()) {
          <h2 class="px-3 py-2 text-xs font-medium text-base-content/65">{{ 'sidebar.recents' | translate }}</h2>
          @if (loading()) {
            <div class="space-y-2 px-2 pt-2">
              @for (i of skeletons; track i) {
                <div class="h-12 animate-pulse rounded-field bg-base-content/5"></div>
              }
            </div>
          } @else if (filtered().length === 0) {
            <p class="px-3 pt-8 text-center text-sm text-base-content/45">
              {{ (sessions().length === 0 ? 'sidebar.empty' : 'sidebar.noMatches') | translate }}
            </p>
          } @else {
            <ul class="space-y-0.5">
              @for (s of filtered(); track s.id) {
                <li>
                  <div
                    class="group flex cursor-pointer items-center gap-2 rounded-field px-3 py-2.5
                           transition-colors"
                    [class.bg-base-content/10]="s.id === activeId()"
                    [class.hover:bg-base-content/5]="s.id !== activeId()"
                    (click)="choose(s)"
                  >
                    <button type="button" class="min-w-0 flex-1 text-start" [attr.aria-current]="s.id === activeId() ? 'page' : null">
                      <p class="truncate text-sm font-medium text-base-content">{{ s.title || ('sidebar.untitled' | translate) }}</p>
                      <p class="mt-0.5 truncate font-mono text-[0.68rem] text-base-content/45">
                        {{ s.lastActivityAt | localizedDate: locale() : 'dateTime' }}
                      </p>
                    </button>
                    <!-- Always visible on touch; hover/focus-revealed from md up. -->
                    <button
                      type="button"
                      class="btn btn-ghost btn-xs btn-circle text-base-content/40 transition
                             hover:text-error md:opacity-0 md:group-hover:opacity-100
                             md:focus-visible:opacity-100"
                      (click)="askRemove($event, s)"
                      [attr.aria-label]="'sidebar.delete' | translate"
                    >
                      <svg viewBox="0 0 24 24" fill="none" class="size-4" aria-hidden="true">
                        <path
                          d="M5 7h14M10 11v6M14 11v6M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12M9 7V4h6v3"
                          stroke="currentColor"
                          stroke-width="1.7"
                          stroke-linecap="round"
                          stroke-linejoin="round"
                        />
                      </svg>
                    </button>
                  </div>
                </li>
              }
            </ul>
          }
        }
      </nav>

      <!-- Account anchor -->
      @if (showAccount() || !collapsed()) {
        <div class="shrink-0 border-t border-base-300 px-3 py-3">
          @if (showAccount()) {
            <app-sidebar-account [collapsed]="collapsed()" (navigated)="navigated.emit()" />
          }
          @if (!collapsed()) {
            <div class="flex items-center gap-1" [class.mt-3]="showAccount()">
              <app-powered-by class="min-w-0 flex-1" />
            </div>
          }
        </div>
      }
    </aside>

    <!-- Deletion is server-side and irreversible, so it always goes through a confirmation. -->
    <dialog #confirmDialog class="modal" (close)="pending.set(null)">
      <div class="modal-box max-w-sm">
        <h3 class="text-lg font-semibold text-base-content">{{ 'sidebar.deleteTitle' | translate }}</h3>
        <p class="mt-2 text-sm text-base-content/70">
          {{ 'sidebar.deleteBody' | translate: { title: pendingTitle() || ('sidebar.untitled' | translate) } }}
        </p>
        <div class="modal-action">
          <button type="button" class="btn btn-ghost" (click)="closeDialog()">{{ 'common.cancel' | translate }}</button>
          <button type="button" class="btn btn-error" (click)="confirmRemove()">{{ 'common.delete' | translate }}</button>
        </div>
      </div>
      <form method="dialog" class="modal-backdrop">
        <button>{{ 'common.close' | translate }}</button>
      </form>
    </dialog>
  `,
})
export class AppSidebarComponent {
  /** Display name of the assistant. */
  protected readonly assistantName = assistantName;
  /** The theme's `--hide-assistant-tagline` switch. */
  protected readonly hideTagline = hideAssistantTagline;
  /** The UI language, used to format dates. */
  protected readonly locale = inject(AppLanguagesService).current;

  /** The caller's conversations, most-recently-active first. */
  readonly sessions = input<ConversationListItem[]>([]);
  /** The open conversation, highlighted in the list. */
  readonly activeId = input<string | null>(null);
  /** Renders skeleton rows while the list is being fetched. */
  readonly loading = input(false);
  /** Desktop icon-rail mode; always `false` inside the mobile drawer. */
  readonly collapsed = input(false);
  /**
   * Inside the chat widget's frame: guests only and a single route, so there is no account anchor and the brand is
   * not a link (it would navigate the frame out of `/embed`).
   */
  readonly embed = input(false);
  /** Whether the rail ends with the account anchor: not in the widget, nor when the theme sets `--hide-account`. */
  protected readonly showAccount = computed(() => !this.embed() && !hideAccount());
  /** A list-level failure to surface above the conversations. */
  readonly error = input<string | null>(null);

  /** A conversation was picked. */
  readonly select = output<string>();
  /** A conversation was confirmed for deletion. */
  readonly removed = output<string>();
  /** The new-chat action was invoked. */
  readonly create = output<void>();
  /** The collapse/expand control was used. */
  readonly toggle = output<RailAction>();
  /** The error banner was dismissed. */
  readonly dismissError = output<void>();
  /** Something navigational happened — the shell closes the mobile drawer on it. */
  readonly navigated = output<void>();

  protected readonly skeletons = [1, 2, 3, 4];
  protected readonly search = signal('');
  /** The conversation awaiting confirmation, or `null` when the dialog is closed. */
  protected readonly pending = signal<ConversationListItem | null>(null);

  private readonly confirmDialog =
    viewChild.required<ElementRef<HTMLDialogElement>>('confirmDialog');

  protected readonly filtered = computed(() => {
    const query = this.search().trim().toLowerCase();
    const list = this.sessions();
    if (!query) {
      return list;
    }
    return list.filter((s) => (s.title ?? '').toLowerCase().includes(query));
  });

  private readonly searchBox = viewChild<ElementRef<HTMLInputElement>>('searchBox');
  private readonly history = viewChild.required<ElementRef<HTMLElement>>('history');

  focusAction(action: RailAction): void {
    if (action === 'search') {
      this.searchBox()?.nativeElement.focus();
    } else if (action === 'history') {
      this.search.set('');
      this.history().nativeElement.scrollTop = 0;
      this.history().nativeElement.focus();
    }
  }

  /** The pending conversation's title — empty while the dialog is closed or the conversation is untitled. */
  protected readonly pendingTitle = computed(() => this.pending()?.title ?? '');

  protected onSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  protected onCreate(): void {
    this.create.emit();
    this.navigated.emit();
  }

  protected choose(item: ConversationListItem): void {
    if (item.id) {
      this.select.emit(item.id);
      this.navigated.emit();
    }
  }

  protected askRemove(event: MouseEvent, item: ConversationListItem): void {
    event.stopPropagation();
    if (!item.id) {
      return;
    }
    this.pending.set(item);
    this.confirmDialog().nativeElement.showModal();
  }

  protected confirmRemove(): void {
    const item = this.pending();
    if (item?.id) {
      this.removed.emit(item.id);
    }
    this.closeDialog();
  }

  protected closeDialog(): void {
    this.confirmDialog().nativeElement.close();
  }
}
