import { HttpClient } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { catchError, map, of } from 'rxjs';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly apiStatus = toSignal(
    inject(HttpClient)
      .get('/health/ready', { responseType: 'text' })
      .pipe(
        map(() => 'connected'),
        catchError(() => of('unavailable')),
      ),
    { initialValue: 'checking…' },
  );
}
