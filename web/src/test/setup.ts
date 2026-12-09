import '@testing-library/jest-dom/vitest';
import i18n from '../i18n';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

// The tests read the German texts.
await i18n.changeLanguage('de');

afterEach(cleanup);
