import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { AuthService } from '@indice/ng-auth';
import { TranslatePipe } from '@ngx-translate/core';
import { filter } from 'rxjs';

import { AuthGuestService } from '../auth/auth-guest.service';
import { injectSignedIn } from '../auth/auth-state';
import { assistantName, hideAccount, hideSidebar } from '../models/brand';
import { ConversationsStore } from '../services/conversations.store';
import { AppSidebarComponent, RailAction } from './app-sidebar.component';
import { LanguageSwitcherComponent } from './language-switcher.component';

/** Where the desktop rail remembers whether it was left collapsed. */
const COLLAPSED_KEY = 'dex.rail.collapsed';

/**
 * App shell, shared by guests and signed-in users: a conversation rail on the left over a routed
 * page. Tablets use the compact rail to open the same drawer as phones. Desktop remembers its width.
 *
 * A theme can drop parts of it: `--hide-account: true` removes the account anchor and every sign-in
 * button; `--hide-sidebar: true` removes the rail (and its drawer), leaving the top bar at every width.
 */
@Component({
  selector: 'app-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterOutlet, AppSidebarComponent, LanguageSwitcherComponent, TranslatePipe],
  host: {
    '(document:keydown.escape)': 'onEscape()',
  },
  template: `
    <div class="flex h-dvh bg-base-200">
      <!-- Desktop rail. Inert behind an open drawer, so "modal" is true and Tab can't reach it. -->
      @if (!hideSidebar()) {
        <div
          class="hidden shrink-0 border-r border-base-300 transition-[width] duration-200 md:block"
          [class.w-16]="collapsed()"
          [class.w-72]="!collapsed()"
          [class.lg:w-80]="!collapsed()"
          [attr.inert]="drawerOpen() ? '' : null"
        >
          <app-sidebar #railSidebar
            [sessions]="store.sessions()"
            [activeId]="store.activeId()"
            [loading]="store.loading()"
            [error]="store.error()"
            [collapsed]="collapsed()"
            (select)="openConversation($event)"
            (removed)="removeConversation($event)"
            (create)="newChat()"
            (toggle)="toggleCollapsed($event)"
            (dismissError)="store.clearError()"
          />
        </div>
      }

      <div class="flex min-w-0 flex-1 flex-col" [attr.inert]="drawerOpen() ? '' : null">
        <!-- Mobile bar: the rail is off-canvas below md, so the burger is the only way in. Without the rail, the bar
             is the brand and new chat at every width. -->
        <header
          class="flex h-14 shrink-0 items-center gap-3 border-b border-base-300 bg-base-100 px-3"
          [class.md:hidden]="!hideSidebar()"
        >
          @if (!hideSidebar()) {
            <button
              #burger
              type="button"
              class="btn btn-ghost btn-circle size-11 shrink-0 text-base-content/75"
              (click)="openDrawer(burger)"
              [attr.aria-label]="'shell.openConversations' | translate"
              [attr.aria-expanded]="drawerOpen()"
            >
              <svg viewBox="0 0 24 24" fill="none" class="size-5" aria-hidden="true">
                <path
                  d="M4 7h16M4 12h16M4 17h16"
                  stroke="currentColor"
                  stroke-width="2"
                  stroke-linecap="round"
                />
              </svg>
            </button>
          }

          <a routerLink="/" class="min-w-0 truncate text-base font-semibold tracking-tight text-base-content first:ps-1">
            {{ assistantName }}
          </a>

          <div class="ml-auto flex shrink-0 items-center gap-2">
            <app-language-switcher />
            @if (signedIn() === false && !hideAccount()) {
              <button
                type="button"
                class="btn btn-primary h-11 rounded-[calc(var(--radius-selector)*1.25)] px-5 shadow-none"
                [class.md:hidden]="!hideSidebar()"
                (click)="signIn()"
              >
                {{ 'auth.signIn' | translate }}
              </button>
            }
            <!-- A guest starts over from the rail, unless there is none or no sign-in takes this spot. -->
            @if (signedIn() !== false || hideAccount() || hideSidebar()) {
              <button
                type="button"
                class="btn btn-ghost btn-circle size-11 text-base-content/75"
                (click)="newChat()"
                [attr.aria-label]="'sidebar.newChat' | translate"
              >
                <svg viewBox="0 0 24 24" fill="none" class="size-4" aria-hidden="true">
                  <path
                    d="M12 5v14M5 12h14"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
              </button>
            }
          </div>
        </header>

        @if (!hideSidebar()) {
          <div class="hidden h-14 shrink-0 items-center justify-end gap-2 px-5 md:flex">
            <app-language-switcher />
            @if (signedIn() === false && !hideAccount()) {
              <button
                type="button"
                class="btn btn-primary btn-sm rounded-selector px-4 shadow-none"
                (click)="signIn()"
              >
                {{ 'auth.signIn' | translate }}
              </button>
            }
          </div>
        }

        <main class="min-h-0 flex-1">
          <router-outlet />
        </main>
      </div>

      <!-- Shared phone and tablet drawer -->
      @if (!hideSidebar()) {
        @if (drawerOpen()) {
          <div
            class="fixed inset-0 z-40 bg-black/40 lg:hidden"
            (click)="closeDrawer()"
            aria-hidden="true"
          ></div>
        }
        <!--
          aria-modal is claimed only while the drawer is open — and only then is it true, because the
          rail and main column above are inert. Closed, it is inert rather than aria-hidden:
          aria-hidden over focusable content is a WCAG anti-pattern, and inert covers both trees.
        -->
        <div
          #drawer
          class="fixed inset-y-0 left-0 z-50 w-72 max-w-[85vw] border-r border-base-300 shadow-xl
                 transition-transform duration-200 lg:hidden"
          [class.-translate-x-full]="!drawerOpen()"
          [attr.inert]="drawerOpen() ? null : ''"
          [attr.aria-modal]="drawerOpen() ? 'true' : null"
          tabindex="-1"
          role="dialog"
          [attr.aria-label]="'shell.conversations' | translate"
        >
          <app-sidebar #drawerSidebar
            [sessions]="store.sessions()"
            [activeId]="store.activeId()"
            [loading]="store.loading()"
            [error]="store.error()"
            [collapsed]="false"
            (toggle)="closeDrawer()"
            (select)="openConversation($event)"
            (removed)="removeConversation($event)"
            (create)="newChat()"
            (dismissError)="store.clearError()"
            (navigated)="closeDrawer()"
          />
        </div>
      }
    </div>
  `,
})
export class ShellComponent {
  /** Display name of the assistant. */
  protected readonly assistantName = assistantName;
  /** The theme's `--hide-account` switch. */
  protected readonly hideAccount = hideAccount;
  /** The theme's `--hide-sidebar` switch. */
  protected readonly hideSidebar = hideSidebar;

  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly auth = inject(AuthService);
  private readonly guest = inject(AuthGuestService);

  /** The shared conversation list — the rail reads it, the chat page renders the active thread. */
  protected readonly store = inject(ConversationsStore);
  /** `false` for guests and anonymous visitors; `undefined` until the OIDC user has been read. */
  protected readonly signedIn = injectSignedIn();
  /** Desktop icon-rail state, remembered across reloads. */
  private readonly desktopCollapsed = signal(readCollapsed());
  private readonly desktop = window.matchMedia('(min-width: 64rem)');
  private readonly wide = signal(this.desktop.matches);
  protected readonly collapsed = computed(() => !this.wide() || this.desktopCollapsed());
  private readonly railSidebar = viewChild<AppSidebarComponent>('railSidebar');
  private readonly drawerSidebar = viewChild<AppSidebarComponent>('drawerSidebar');
  private readonly pendingAction = signal<RailAction>('toggle');
  /** Whether the mobile off-canvas rail is showing. */
  protected readonly drawerOpen = signal(false);

  // Absent while the theme hides the rail.
  private readonly drawer = viewChild<ElementRef<HTMLElement>>('drawer');
  private returnFocus: HTMLElement | null = null;
  /** Guards the restore so the first render doesn't yank focus to the burger. */
  private drawerWasOpen = false;

  constructor() {
    const resize = () => {
      this.wide.set(this.desktop.matches);
      this.closeDrawer();
    };
    this.desktop.addEventListener('change', resize);
    this.destroyRef.onDestroy(() => this.desktop.removeEventListener('change', resize));
    // afterRender, not effect: the `inert` attribute must be off the drawer before we focus into
    // it — focusing inside a still-inert subtree is a no-op.
    afterRenderEffect(() => {
      if (this.hideSidebar()) {
        this.drawerOpen.set(false);
      }
      const open = this.drawerOpen();
      if (open && !this.drawerWasOpen) {
        this.drawer()?.nativeElement.focus();
      } else if (!open && this.drawerWasOpen) {
        this.returnFocus?.focus();
        this.returnFocus = null;
      }
      this.drawerWasOpen = open;
      const action = this.pendingAction();
      if (action !== 'toggle') {
        (open ? this.drawerSidebar() : this.railSidebar())?.focusAction(action);
        this.pendingAction.set('toggle');
      }
    });

    // Anonymous visitors have nothing to list — and no credential to list it with. The chat page
    // refreshes the rail once their first turn has minted a guest session.
    if (this.auth.getAuthorizationHeaderValue() || this.guest.isActive) {
      this.store.refresh();
    }
    // A back gesture must not leave the drawer covering the page it navigated to.
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => this.drawerOpen.set(false));
  }

  protected signIn(): void {
    this.auth.signinRedirect({ location: this.router.url });
  }

  protected openDrawer(trigger: HTMLElement | null): void {
    this.returnFocus = trigger;
    this.drawerOpen.set(true);
  }

  protected toggleCollapsed(action: RailAction): void {
    this.pendingAction.set(action);
    if (!this.wide()) {
      this.openDrawer(document.activeElement instanceof HTMLElement ? document.activeElement : null);
      return;
    }
    const next = !this.collapsed();
    this.desktopCollapsed.set(next);
    try {
      localStorage.setItem(COLLAPSED_KEY, String(next));
    } catch {
      // Private browsing can refuse storage — the preference just won't survive the reload.
    }
  }

  protected closeDrawer(): void {
    this.pendingAction.set('toggle');
    this.drawerOpen.set(false);
  }

  protected openConversation(id: string): void {
    this.store.select(id);
    this.router.navigate(['/']);
  }

  protected newChat(): void {
    this.store.startNew();
    this.router.navigate(['/']);
    this.closeDrawer();
  }

  protected removeConversation(id: string): void {
    this.store.remove(id);
  }

  /** Escape closes the drawer — unless a modal (the delete confirmation) is claiming the key. */
  protected onEscape(): void {
    if (!document.querySelector('dialog[open]')) {
      this.closeDrawer();
    }
  }
}

/** Read the remembered rail state; defaults to expanded when storage is unavailable or unset. */
function readCollapsed(): boolean {
  try {
    return localStorage.getItem(COLLAPSED_KEY) === 'true';
  } catch {
    return false;
  }
}
