export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  email: string;
  name: string;
  password: string;
}

export interface AuthResponse {
  token: string;
  /** ISO 8601 date and time. */
  expiresAt: string;
}

export interface User {
  id: string;
  email: string;
  name: string;
}
