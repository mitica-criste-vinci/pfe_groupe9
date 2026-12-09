import { Component, ElementRef, EventEmitter, Input, OnInit, Output, ViewChild, inject, signal } from '@angular/core';
import { AuthService } from '../../../services/auth.service';

interface GoogleCredentialResponse {
  credential: string;
}

interface GoogleIdentityApi {
  accounts: {
    id: {
      initialize(options: {
        client_id: string;
        callback: (response: GoogleCredentialResponse) => void;
        auto_select: boolean;
    }): void;
      renderButton(parent: HTMLElement, options: {
        type: 'standard';
        theme: 'outline';
        size: 'large';
        text: 'continue_with';
        shape: 'rectangular';
        width: number;
        locale: 'fr';
      }): void;
    };
  };
}

declare global {
  interface Window {
    google?: GoogleIdentityApi;
  }
}

@Component({
  selector: 'app-google-sign-in-button',
  standalone: true,
  templateUrl: './google-sign-in-button.component.html',
  styleUrl: './google-sign-in-button.component.css'
})
export class GoogleSignInButtonComponent implements OnInit {
  private readonly auth = inject(AuthService);

  @Input() busy = false;
  @Output() readonly credential = new EventEmitter<string>();
  @ViewChild('buttonHost', { static: true }) private readonly buttonHost!: ElementRef<HTMLDivElement>;

  readonly loading = signal(true);
  readonly errorMessage = signal('');

  ngOnInit(): void {
    this.auth.getGoogleClientConfig().subscribe({
      next: (config) => {
        void this.loadIdentityApi()
          .then(() => this.renderButton(config.clientId))
          .catch(() => {
            this.loading.set(false);
            this.errorMessage.set('Le service de connexion Google est temporairement indisponible.');
          });
      },
      error: () => {
        this.loading.set(false);
        this.errorMessage.set('La connexion Google n’est pas encore configurée.');
      }
    });
  }

  private loadIdentityApi(): Promise<void> {
    if (window.google?.accounts.id) return Promise.resolve();

    return new Promise<void>((resolve, reject) => {
      const existingScript = document.querySelector<HTMLScriptElement>('script[data-google-identity]');
      const script = existingScript ?? document.createElement('script');
      script.addEventListener('load', () => window.google ? resolve() : reject(), { once: true });
      script.addEventListener('error', () => reject(), { once: true });

      if (!existingScript) {
        script.src = 'https://accounts.google.com/gsi/client';
        script.async = true;
        script.defer = true;
        script.dataset['googleIdentity'] = 'true';
        document.head.appendChild(script);
      }
    });
  }

  private renderButton(clientId: string): void {
    const host = this.buttonHost.nativeElement;
    window.google?.accounts.id.initialize({
      client_id: clientId,
      callback: (response) => {
        if (response.credential) this.credential.emit(response.credential);
      },
      auto_select: false
    });
    window.google?.accounts.id.renderButton(host, {
      type: 'standard',
      theme: 'outline',
      size: 'large',
      text: 'continue_with',
      shape: 'rectangular',
      width: Math.min(Math.max(Math.floor(host.parentElement?.clientWidth ?? host.clientWidth), 200), 400),
      locale: 'fr'
    });
    this.loading.set(false);
  }
}
