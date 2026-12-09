import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of, tap, throwError } from 'rxjs';

export type Role = 'member' | 'admin';

export interface User {
  id: string;
  name: string;
  email: string;
  role: Role;
  workspaceId: string;
  workspaceName: string;
  /** A square picture, or null to show an initial. */
  workspaceIconUrl: string | null;
}

export interface Credentials {
  email: string;
  password: string;
}

/** The company whose web address the user is on. */
export interface Client {
  name: string;
  logoUrl: string | null;
  hasSso: boolean;
}

export interface InvitationDetails {
  workspaceName: string;
  email: string;
  hasSso: boolean;
}

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);
  private readonly currentUser = signal<User | null>(null);

  readonly user = this.currentUser.asReadonly();

  /** The invitation for this token, or null if it is not valid. */
  invitation(token: string) {
    return this.http
      .post<InvitationDetails>('/api/auth/invitation', { token })
      .pipe(catchError(() => of(null)));
  }

  signUp(request: { token: string; name: string; password: string }) {
    return this.http.post<User>('/api/auth/signup', request).pipe(tap(this.setUser));
  }

  logIn(request: Credentials) {
    return this.http.post<User>('/api/auth/login', request).pipe(tap(this.setUser));
  }

  logOut() {
    return this.http.post<void>('/api/auth/logout', null).pipe(tap(() => this.setUser(null)));
  }

  loadUser() {
    return this.http.get<User>('/api/auth/me').pipe(tap(this.setUser));
  }

  /** The client this web address belongs to, or null if it is nobody's. */
  client() {
    return this.http.get<Client>('/api/auth/client').pipe(catchError(() => of(null)));
  }

  /** The demo login, or null where the server does not offer one. */
  demoLogin() {
    return this.http.get<Credentials>('/api/demo').pipe(catchError(() => of(null)));
  }

  private readonly setUser = (user: User | null) => this.currentUser.set(user);
}

export const signedInGuard: CanActivateFn = () => {
  const auth = inject(Auth);
  const login = inject(Router).parseUrl('/login');
  return (
    !!auth.user() ||
    auth.loadUser().pipe(
      map(() => true),
      catchError(() => of(login)),
    )
  );
};

/** For pages inside the signed-in area that only admins can use. The parent route has loaded the user. */
export const adminGuard: CanActivateFn = () =>
  inject(Auth).user()?.role === 'admin' || inject(Router).parseUrl('/app');

/** Sends the user to the login page when a request fails because the session has ended. */
export const sessionExpiredInterceptor: HttpInterceptorFn = (request, next) => {
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401 && !request.url.startsWith('/api/auth/')) {
        void router.navigateByUrl('/login');
      }
      return throwError(() => error);
    }),
  );
};
