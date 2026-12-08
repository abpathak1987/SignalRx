import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { filter } from 'rxjs';
import { Auth } from '../auth/auth';
import { Logo } from '../shared/logo';
import { NavItem, adminItems, mainItems } from './nav-items';

const COLLAPSED_KEY = 'signalrx.nav-collapsed';

/** The panel on the left of every signed-in page. Collapsed, it shows only the icons. */
@Component({
  selector: 'app-side-nav',
  imports: [Logo, NgTemplateOutlet, RouterLink, RouterLinkActive],
  templateUrl: './side-nav.html',
  styleUrl: './side-nav.scss',
  host: {
    '[class.collapsed]': 'collapsed()',
    '(keydown.escape)': 'closeOverlay()',
  },
})
export class SideNav {
  private readonly router = inject(Router);

  protected readonly user = inject(Auth).user;
  protected readonly mainItems = mainItems;
  protected readonly adminItems = computed(() => (this.user()?.role === 'admin' ? adminItems : []));
  protected readonly collapsed = signal(
    this.isNarrow() || localStorage.getItem(COLLAPSED_KEY) === 'true',
  );
  /** The dropdown that holds the current page. */
  protected readonly currentGroup = signal<string | undefined>(undefined);
  private readonly openIds = signal<ReadonlySet<string>>(new Set());

  constructor() {
    this.openCurrent();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        this.openCurrent();
        this.closeOverlay();
      });
  }

  protected isOpen(item: NavItem) {
    return !this.collapsed() && this.openIds().has(item.id);
  }

  protected toggleItem(item: NavItem) {
    const open = !this.isOpen(item);
    if (this.collapsed()) this.collapsed.set(false);
    this.setOpen(item, open);
  }

  protected togglePanel() {
    this.collapsed.update((collapsed) => !collapsed);
    // On a small screen the panel covers the page, so it always starts collapsed there.
    if (!this.isNarrow()) localStorage.setItem(COLLAPSED_KEY, String(this.collapsed()));
  }

  protected closeOverlay() {
    if (this.isNarrow()) this.collapsed.set(true);
  }

  /** Opens the dropdown that holds the current page. */
  private openCurrent() {
    const path = this.router.url.split(/[?#]/)[0];
    const current = [...mainItems, ...adminItems].find((item) =>
      item.children?.some(({ link }) => path === link || path.startsWith(`${link}/`)),
    );
    this.currentGroup.set(current?.id);
    if (current) this.setOpen(current, true);
  }

  private setOpen(item: NavItem, open: boolean) {
    this.openIds.update((ids) => {
      const next = new Set(ids);
      if (open) next.add(item.id);
      else next.delete(item.id);
      return next;
    });
  }

  // Keep the width equal to the one in side-nav.scss.
  private isNarrow() {
    return window.innerWidth <= 800;
  }
}
