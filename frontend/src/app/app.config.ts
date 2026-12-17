import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { authInterceptor } from './core/auth.interceptor';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthStore } from './core/auth.store';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    // przed startem aplikacji odtwarzamy sesję z ciasteczka (token jest tylko w pamięci, więc po F5 go nie ma)
    provideAppInitializer(() => firstValueFrom(inject(AuthStore).refresh()))
  ]
};
