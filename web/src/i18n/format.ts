import i18n from './index';

/** The server sends UTC times without a marker for the zone; this reads them as UTC. */
const asUtc = (value: string) => new Date(`${value.replace(/Z$/, '')}Z`);

export const formatNumber = (value: number, options?: Intl.NumberFormatOptions) =>
  value.toLocaleString(i18n.language, options);

export const formatDateTime = (value: string) => asUtc(value).toLocaleString(i18n.language);
