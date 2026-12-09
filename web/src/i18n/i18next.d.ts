import 'i18next';
import type de from './locales/de.json';

// German is the source: keys that do not exist there are a compile error.
declare module 'i18next' {
  interface CustomTypeOptions {
    defaultNS: 'translation';
    resources: { translation: typeof de };
  }
}
