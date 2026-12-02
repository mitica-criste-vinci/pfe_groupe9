import { HttpErrorResponse } from '@angular/common/http';

const friendlyMessages: Record<string, string> = {
  DuplicateEmail: 'Un compte existe déjà pour cette adresse e-mail.',
  DuplicateUserName: 'Un compte existe déjà pour cette adresse e-mail.',
  PasswordTooShort: 'Le mot de passe doit contenir au moins 12 caractères.',
  PasswordRequiresDigit: 'Le mot de passe doit contenir au moins un chiffre.',
  PasswordRequiresLower: 'Le mot de passe doit contenir une minuscule.',
  PasswordRequiresUpper: 'Le mot de passe doit contenir une majuscule.',
  InvalidEmail: 'L’adresse e-mail n’est pas valide.',
  confirmPassword: 'La confirmation du mot de passe ne correspond pas.',
  birthDate: 'La date de naissance ne peut pas être dans le futur.'
};

export function getAuthErrorMessage(error: unknown, fallback: string): string {
  if (!(error instanceof HttpErrorResponse)) return fallback;

  const body: unknown = error.error;
  if (typeof body === 'object' && body !== null && 'message' in body && typeof body.message === 'string') {
    return body.message;
  }

  if (typeof body === 'object' && body !== null && 'errors' in body) {
    const errors = body.errors;
    if (typeof errors === 'object' && errors !== null) {
      const messages = Object.entries(errors).flatMap(([key, value]) => {
        const values = Array.isArray(value) ? value : [value];
        return values.map((message) => friendlyMessages[key] ??
          (typeof message === 'string' ? message : 'Une donnée fournie est invalide.'));
      });
      if (messages.length > 0) return [...new Set(messages)].join(' ');
    }
  }

  if (error.status === 401) return 'Adresse e-mail ou mot de passe incorrect.';
  if (error.status === 0) return 'Impossible de joindre le serveur. Vérifiez que l’API est démarrée.';
  return fallback;
}
