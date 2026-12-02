import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { SiteHeaderComponent } from './components/layout/site-header/site-header.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [SiteHeaderComponent, RouterOutlet],
  templateUrl: './app.component.html'
})
export class AppComponent {}
