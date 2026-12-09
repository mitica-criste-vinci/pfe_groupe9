import { bootstrapApplication } from '@angular/platform-browser';
import { inject, provideAppInitializer } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { RouteReuseStrategy, provideRouter } from '@angular/router';
import { AppComponent } from './app/app.component';
import { ActivityRouteReuseStrategy, routes } from './app/app.routes';
import { authInterceptor } from './app/interceptors/auth.interceptor';
import { ActivitiesService } from './app/services/activities.service';

bootstrapApplication(AppComponent, {
  providers: [
    provideRouter(routes),
    { provide: RouteReuseStrategy, useClass: ActivityRouteReuseStrategy },
    provideHttpClient(withInterceptors([authInterceptor])),
    // Les activités viennent de la base : on les charge avant le premier affichage.
    provideAppInitializer(() => inject(ActivitiesService).loadCatalog())
  ]
}).catch((error: unknown) => console.error(error));
