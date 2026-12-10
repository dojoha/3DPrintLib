import { useTranslation } from 'react-i18next';
import { useEffect, useState } from 'react';
import { api } from '../api';

interface Roots {
  available: string[];
  granted: string[];
}

/** Which model folders a user may import from. */
export default function UserRoots({
  userId,
  email,
  onError,
}: {
  userId: string;
  email: string;
  onError: (message: string) => void;
}) {
  const { t } = useTranslation();
  const [roots, setRoots] = useState<Roots | null>(null);

  useEffect(() => {
    api<Roots>('GET', `/api/import/grants/${userId}`)
      .then(setRoots)
      .catch((e: Error) => onError(e.message));
  }, [userId, onError]);

  function toggle(current: Roots, root: string, on: boolean) {
    const granted = on ? [...current.granted, root] : current.granted.filter((r) => r !== root);
    api('PUT', `/api/import/grants/${userId}`, { roots: granted })
      .then(() => setRoots({ ...current, granted }))
      .catch((e: Error) => onError(e.message));
  }

  if (!roots) return null;
  if (roots.available.length === 0) return t('users.noRoots');
  return roots.available.map((root) => (
    <label key={root} className="check">
      <input
        type="checkbox"
        aria-label={t('users.mayImport', { email, root })}
        checked={roots.granted.includes(root)}
        onChange={(e) => toggle(roots, root, e.target.checked)}
      />{' '}
      {root}
    </label>
  ));
}
