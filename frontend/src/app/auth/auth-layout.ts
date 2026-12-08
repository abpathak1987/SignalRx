import { Component, input } from '@angular/core';
import { Client } from './auth';
import { Logo } from '../shared/logo';

/** The page around the login and sign-up forms: artwork on the left, the form on the right. */
@Component({
  selector: 'app-auth-layout',
  imports: [Logo],
  templateUrl: './auth-layout.html',
  styleUrl: './auth-layout.scss',
})
export class AuthLayout {
  readonly heading = input.required<string>();
  readonly tagline = input.required<string>();
  /** Shown beside our own logo. */
  readonly client = input<Client | null>(null);
}
