export interface RegisterRequest {
  firstName: string;
  lastName: string;
  birthDate: string;
  address: string;
  email: string;
  password: string;
  confirmPassword: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface AuthUser {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  roles: string[];
}

export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUser;
}

export interface GoogleClientConfig {
  clientId: string;
}

export interface GoogleAuthRequest {
  idToken: string;
  firstName?: string;
  lastName?: string;
  birthDate?: string;
  address?: string;
}

export interface GoogleProfileCompletion {
  email: string;
  firstName: string | null;
  lastName: string | null;
}

export interface GoogleAuthResponse {
  requiresProfileCompletion: boolean;
  authentication: AuthResponse | null;
  profile: GoogleProfileCompletion | null;
}

export interface GoogleProfileCompletionRequest {
  firstName: string;
  lastName: string;
  birthDate: string;
  address: string;
}
