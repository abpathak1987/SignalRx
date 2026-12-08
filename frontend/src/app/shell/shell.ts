import {
  Component,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { Auth } from '../auth/auth';
import { Indeo } from '../indeo/indeo';
import { IndeoPanel } from '../indeo/indeo-panel';
import { SideNav } from './side-nav';

/** The layout around every signed-in page. */
@Component({
  selector: 'app-shell',
  imports: [IndeoPanel, RouterOutlet, SideNav],
  template: `
    <div class="layout" data-testid="app-shell">
      <app-side-nav />
      <div class="page">
        <header>
          <span class="user">{{ auth.user()?.name }}</span>
          @if (indeo.isEnabled()) {
            <button
              #indeoButton
              class="button"
              type="button"
              aria-controls="indeo-panel"
              data-testid="indeo-toggle"
              [attr.aria-expanded]="indeo.isOpen()"
              (click)="indeo.isOpen.set(!indeo.isOpen())"
            >
              Ask Indeo
            </button>
          }
          <button class="button button-secondary" data-testid="logout" (click)="logOut()">
            Log out
          </button>
        </header>
        @if (logOutFailed()) {
          <p class="form-error" role="alert">We could not log you out. Try again.</p>
        }
        <main><router-outlet /></main>
      </div>
      @if (indeo.isEnabled() && indeo.isOpen()) {
        <app-indeo-panel />
      }
    </div>
  `,
  styles: `
    .layout {
      display: flex;
      min-height: 100vh;
    }
    .page {
      flex: 1;
      min-width: 0;
    }
    header {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 1rem;
      padding: 0.75rem 1.5rem;
      background: var(--color-surface);
      border-bottom: var(--border-width) solid var(--color-border);
    }
    .user {
      color: var(--color-text-muted);
    }
    main {
      padding: 1rem 2rem 2rem;
    }
    @media (max-width: 480px) {
      .user {
        display: none; /* no room beside the buttons */
      }
      main {
        padding: 1rem 1.25rem 2rem;
      }
    }
  `,
})
export class Shell {
  protected readonly auth = inject(Auth);
  protected readonly indeo = inject(Indeo);
  private readonly router = inject(Router);

  protected readonly logOutFailed = signal(false);

  private readonly indeoButton = viewChild<ElementRef<HTMLButtonElement>>('indeoButton');

  constructor() {
    if (this.auth.user()?.role === 'admin') this.indeo.loadStatus();
    inject(DestroyRef).onDestroy(() => this.indeo.reset());

    let wasOpen = false;
    effect(() => {
      const isOpen = this.indeo.isOpen();
      if (wasOpen && !isOpen) this.indeoButton()?.nativeElement.focus();
      wasOpen = isOpen;
    });
  }

  protected logOut() {
    this.auth.logOut().subscribe({
      next: () => void this.router.navigateByUrl('/login'),
      error: () => this.logOutFailed.set(true),
    });
  }
}
