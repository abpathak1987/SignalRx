import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Auth, Credentials } from './auth';
import { FormErrors, toFormErrors } from '../shared/form-errors';
import { AuthLayout } from './auth-layout';

@Component({
  selector: 'app-login',
  imports: [AuthLayout, ReactiveFormsModule, RouterLink],
  templateUrl: './login.html',
  styleUrl: './auth-form.scss',
})
export class Login {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({ email: '', password: '' });
  protected readonly demo = toSignal(this.auth.demoLogin(), { initialValue: null });
  protected readonly errors = signal<FormErrors>({ fields: {} });
  protected readonly busy = signal(false);

  protected useDemo(demo: Credentials) {
    this.form.setValue({ email: demo.email, password: demo.password });
    this.submit();
  }

  protected submit() {
    if (this.busy()) return;
    this.busy.set(true);
    this.errors.set({ fields: {} });
    this.auth.logIn(this.form.getRawValue()).subscribe({
      next: () => void this.router.navigateByUrl('/app'),
      error: (error) => {
        this.errors.set(toFormErrors(error));
        this.busy.set(false);
      },
    });
  }
}
