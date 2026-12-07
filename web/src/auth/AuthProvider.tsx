import { type ReactNode, useCallback, useEffect, useMemo, useState } from 'react';
import { api, applySession, refreshSession, type Session, setSessionLostHandler } from '../api';
import { AuthContext } from './context';

export default function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null);
  const [loading, setLoading] = useState(true);

  const signIn = useCallback((next: Session) => {
    applySession(next);
    setSession(next);
  }, []);

  const signOut = useCallback(async () => {
    await api('POST', '/api/auth/logout');
    applySession(null);
    setSession(null);
  }, []);

  useEffect(() => {
    setSessionLostHandler(() => setSession(null));
    refreshSession()
      .then(setSession)
      .catch(() => setSession(null))
      .finally(() => setLoading(false));
  }, []);

  const value = useMemo(
    () => ({ user: session?.user ?? null, signIn, signOut }),
    [session, signIn, signOut],
  );

  if (loading) return <p role="status">Wird geladen …</p>;
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
