import { Component, inject, signal } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { Auth } from '../auth/auth';
import { SideNav } from './side-nav';

/** The layout around every signed-in page. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, SideNav],
  template: `
    <div class="layout" data-testid="app-shell">
      <app-side-nav />
      <div class="page">
        <header>
          <span class="user">{{ auth.user()?.name }}</span>
          <button class="button button-secondary" data-testid="logout" (click)="logOut()">
            Log out
          </button>
        </header>
        @if (logOutFailed()) {
          <p class="form-error" role="alert">We could not log you out. Try again.</p>
        }
        <main><router-outlet /></main>
      </div>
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
      main {
        padding: 1rem 1.25rem 2rem;
      }
    }
  `,
})
export class Shell {
  protected readonly auth = inject(Auth);
  private readonly router = inject(Router);

  protected readonly logOutFailed = signal(false);

  protected logOut() {
    this.auth.logOut().subscribe({
      next: () => void this.router.navigateByUrl('/login'),
      error: () => this.logOutFailed.set(true),
    });
  }
}
