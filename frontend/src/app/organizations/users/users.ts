import { DatePipe, TitleCasePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Role } from '../../auth/auth';
import { FormErrors, toFormErrors } from '../../shared/form-errors';

interface Member {
  id: string;
  name: string;
  email: string;
  role: Role;
}

interface Invitation {
  id: string;
  email: string;
  role: Role;
  expiresAt: string;
}

/** Lets an admin see who is in the workspace and invite others. */
@Component({
  selector: 'app-users',
  imports: [DatePipe, ReactiveFormsModule, TitleCasePipe],
  templateUrl: './users.html',
  styleUrl: './users.scss',
})
export class Users {
  private readonly http = inject(HttpClient);

  protected readonly people = signal<{ members: Member[]; invitations: Invitation[] } | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly revokeFailed = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: '',
    role: 'member' as Role,
  });
  protected readonly errors = signal<FormErrors>({ fields: {} });
  protected readonly busy = signal(false);
  /** The link is shown once: the server cannot produce it again. */
  protected readonly created = signal<{ id: string; email: string; link: string } | null>(null);
  protected readonly copied = signal(false);

  constructor() {
    this.load();
  }

  protected load() {
    this.loadFailed.set(false);
    this.http.get<{ members: Member[]; invitations: Invitation[] }>('/api/people').subscribe({
      next: (people) => this.people.set(people),
      error: () => this.loadFailed.set(true),
    });
  }

  protected invite() {
    if (this.busy()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    this.created.set(null);
    this.copied.set(false);
    this.http
      .post<Invitation & { token: string }>('/api/people/invitations', this.form.getRawValue())
      .subscribe({
        next: ({ id, email, token }) => {
          this.created.set({ id, email, link: `${location.origin}/invite#${token}` });
          this.form.reset();
          this.busy.set(false);
          this.load();
        },
        error: (error) => {
          this.errors.set(toFormErrors(error));
          this.busy.set(false);
        },
      });
  }

  protected async copy(input: HTMLInputElement) {
    input.select();
    try {
      await navigator.clipboard.writeText(input.value);
      this.copied.set(true);
    } catch {
      // The link stays selected, so the user can copy it themselves.
    }
  }

  protected revoke(invitation: Invitation) {
    this.revokeFailed.set(false);
    this.http.delete(`/api/people/invitations/${invitation.id}`).subscribe({
      next: () => {
        if (this.created()?.id === invitation.id) this.created.set(null);
        this.load();
      },
      error: (error) => {
        // Not found means that it was used or cancelled already, which the new list shows.
        if (error.status !== 404) this.revokeFailed.set(true);
        this.load();
      },
    });
  }
}
