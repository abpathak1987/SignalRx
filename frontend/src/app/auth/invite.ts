import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map, of, startWith, switchMap } from 'rxjs';
import { Auth } from './auth';
import { FormErrors, toFormErrors } from '../shared/form-errors';
import { AuthLayout } from './auth-layout';

/**
 * Where an invited person creates their account. The token is in the part of the address after "#",
 * which browsers do not send to servers, so it stays out of their logs.
 */
@Component({
  selector: 'app-invite',
  imports: [AuthLayout, ReactiveFormsModule, RouterLink],
  templateUrl: './invite.html',
  styleUrl: './auth-form.scss',
})
export class Invite {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);

  /** Undefined while loading. The invitation is null if it is not valid. */
  protected readonly state = toSignal(
    inject(ActivatedRoute).fragment.pipe(
      switchMap((token) =>
        token
          ? this.auth.invitation(token).pipe(
              map((invitation) => ({ token, invitation })),
              startWith(undefined),
            )
          : of({ token: '', invitation: null }),
      ),
    ),
  );
  protected readonly form = inject(NonNullableFormBuilder).group({ name: '', password: '' });
  protected readonly errors = signal<FormErrors>({ fields: {} });
  protected readonly busy = signal(false);

  protected submit(token: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    this.auth.signUp({ token, ...this.form.getRawValue() }).subscribe({
      next: () => void this.router.navigateByUrl('/app'),
      error: (error) => {
        this.errors.set(toFormErrors(error));
        this.busy.set(false);
      },
    });
  }
}
