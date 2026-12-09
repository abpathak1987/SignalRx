import { Component, inject } from '@angular/core';
import { Auth } from '../auth/auth';

@Component({
  selector: 'app-dashboard',
  template: `
    <h1>Dashboard</h1>
    <p>You are logged in to {{ auth.user()?.workspaceName }} as {{ auth.user()?.email }}.</p>
  `,
})
export class Dashboard {
  protected readonly auth = inject(Auth);
}
