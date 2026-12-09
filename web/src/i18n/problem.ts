import i18n from './index';

/** A reason from the server: a code of the language file and its values. */
export interface Localized {
  code: string;
  args?: Record<string, unknown>;
}

const isLocalized = (value: unknown): value is Localized =>
  typeof value === 'object' && value !== null && 'code' in value;

/** The text for a code, or null if this language does not know it. */
export function translateCode(code: string, args: Record<string, unknown> = {}): string | null {
  const key = `errors.${code}`;
  if (!i18n.exists(key)) return null;
  // Values that are reasons themselves (for example the cause of an invalid model) are translated first.
  const values = Object.fromEntries(
    Object.entries(args).map(([name, value]) => [
      name,
      isLocalized(value) ? (translateCode(value.code, value.args) ?? value.code) : value,
    ]),
  );
  return i18n.t(key as 'errors.unexpected', { ...values });
}

/** The text of a reason, or an empty string without one. */
export function describeReason(reason: Localized | null | undefined): string {
  return reason ? (translateCode(reason.code, reason.args) ?? reason.code) : '';
}
