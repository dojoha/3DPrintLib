import { createContext, useContext } from 'react';
import type { Session, User } from '../api';

export interface AuthState {
  user: User | null;
  signIn: (session: Session) => void;
  signOut: () => Promise<void>;
}

export const AuthContext = createContext<AuthState | null>(null);

export function useAuth() {
  const state = useContext(AuthContext);
  if (!state) throw new Error('AuthProvider is missing.');
  return state;
}
