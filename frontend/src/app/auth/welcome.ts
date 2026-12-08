import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Auth } from './auth';
import { AuthLayout } from './auth-layout';

/** Where every login starts: with the user's company, or with Signal Rx. */
@Component({
  selector: 'app-welcome',
  imports: [AuthLayout, RouterLink],
  templateUrl: './welcome.html',
  styleUrls: ['./auth-form.scss', './welcome.scss'],
})
export class Welcome {
  /** Undefined until the server has answered. */
  protected readonly client = toSignal(inject(Auth).client());
  protected readonly error = inject(ActivatedRoute).snapshot.queryParamMap.get('error');
}
