import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import de from './locales/de.json';
import en from './locales/en.json';

/** The languages of the interface. To add one: a file in ./locales, an entry here. */
export const languages = { de: 'Deutsch', en: 'English' } as const;
export type Language = keyof typeof languages;

const isLanguage = (value: string | null): value is Language => !!value && value in languages;

function initialLanguage(): Language {
  const stored = localStorage.getItem('language');
  if (isLanguage(stored)) return stored;
  const browser = navigator.language.slice(0, 2);
  return isLanguage(browser) ? browser : 'de';
}

const lng = initialLanguage();
document.documentElement.lang = lng;

void i18n.use(initReactI18next).init({
  resources: { de: { translation: de }, en: { translation: en } },
  lng,
  fallbackLng: 'de',
  initAsync: false,
  interpolation: { escapeValue: false },
});

/** Switches the language and remembers it in this browser. */
export async function setLanguage(language: Language) {
  localStorage.setItem('language', language);
  document.documentElement.lang = language;
  await i18n.changeLanguage(language);
}

export default i18n;
