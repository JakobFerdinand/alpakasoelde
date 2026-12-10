/**
 * Shared formatting utilities for the dashboard.
 */

/**
 * Formats a date string to German locale (dd.mm.yyyy).
 */
export const formatDate = (value: string | null | undefined): string => {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.valueOf())) return value;
  return date.toLocaleDateString('de-AT', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  });
};

/**
 * Formats a date string to a long German locale (e.g., "1. Januar 2024").
 */
export const formatDateLong = (value: string | null | undefined): string => {
  if (!value) return 'Unbekannt';
  const date = new Date(value);
  if (Number.isNaN(date.valueOf())) return 'Unbekannt';
  return date.toLocaleDateString('de-AT', {
    year: 'numeric',
    month: 'long',
    day: 'numeric',
  });
};

/**
 * Formats a date string to ISO format for input fields (yyyy-mm-dd).
 */
export const formatDateForInput = (value: string | null | undefined): string => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.valueOf())) return '';
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
};

/**
 * Schnelle Datums-Eingabe wie in Excel: "412" → 4.12. des Jahres, "101" →
 * 1.1., "1511" → 15.11.; drei Ziffern gelten als Tag + Monat (dmm), vier
 * als TTMM. Ausgeschriebene Formen ("04.12.", "4.1.25", ISO) funktionieren
 * ebenfalls. Liefert ISO oder null, wenn kein gültiges Datum entsteht.
 */
export const parseGermanDate = (wert: string, jahr: number): string | null => {
  const eingabe = wert.trim();
  const iso = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(eingabe);
  const ziffern = eingabe.replace(/\D/g, '');
  let j = jahr;
  let tag = 0;
  let monat = 0;
  if (iso) {
    j = Number(iso[1]);
    monat = Number(iso[2]);
    tag = Number(iso[3]);
  } else if (/^\d{1,2}\.\d{1,2}(\.\d{1,4})?\.?$/.test(eingabe)) {
    const teile = eingabe.split('.').filter(Boolean);
    tag = Number(teile[0]);
    monat = Number(teile[1]);
    if (teile[2]) {
      j = teile[2].length <= 2 ? 2000 + Number(teile[2]) : Number(teile[2]);
    }
  } else if (ziffern.length === 3) {
    tag = Number(ziffern.slice(0, 1));
    monat = Number(ziffern.slice(1));
  } else if (ziffern.length === 4) {
    tag = Number(ziffern.slice(0, 2));
    monat = Number(ziffern.slice(2));
  } else if (ziffern.length === 6) {
    tag = Number(ziffern.slice(0, 2));
    monat = Number(ziffern.slice(2, 4));
    j = 2000 + Number(ziffern.slice(4));
  } else if (ziffern.length === 8) {
    tag = Number(ziffern.slice(0, 2));
    monat = Number(ziffern.slice(2, 4));
    j = Number(ziffern.slice(4));
  } else {
    return null;
  }
  if (monat < 1 || monat > 12 || tag < 1) return null;
  const datum = new Date(Date.UTC(j, monat - 1, tag));
  if (datum.getUTCMonth() !== monat - 1 || datum.getUTCDate() !== tag) return null;
  return `${j}-${String(monat).padStart(2, '0')}-${String(tag).padStart(2, '0')}`;
};

/**
 * Formats a number as EUR currency.
 */
export const formatCurrency = (value: number | string | null | undefined): string => {
  if (value === null || value === undefined || Number.isNaN(Number(value))) return '—';
  return new Intl.NumberFormat('de-AT', {
    style: 'currency',
    currency: 'EUR',
  }).format(Number(value));
};

/**
 * Safely converts a value to a number, returning 0 for invalid values.
 */
export const toNumber = (value: number | string | null | undefined): number => {
  const num = Number(value);
  return Number.isFinite(num) ? num : 0;
};

/**
 * Parses a number typed with a German decimal comma ("3,50"); returns 0 for invalid values.
 */
export const parseGermanNumber = (wert: string): number => toNumber(String(wert).replace(',', '.'));

/**
 * Calculates age in years from a birth date string.
 */
export const calculateAge = (dateString: string | null | undefined): string => {
  if (!dateString) return 'Unbekannt';
  const birthDate = new Date(dateString);
  if (Number.isNaN(birthDate.valueOf())) return 'Unbekannt';

  const today = new Date();
  let age = today.getFullYear() - birthDate.getFullYear();
  const monthDiff = today.getMonth() - birthDate.getMonth();

  if (monthDiff < 0 || (monthDiff === 0 && today.getDate() < birthDate.getDate())) {
    age--;
  }

  if (age < 0) return 'Unbekannt';
  return `${age} Jahr${age === 1 ? '' : 'e'}`;
};

/**
 * Formats a duration in seconds as a compact German string.
 */
export const formatDuration = (seconds?: number | null): string => {
  if (seconds === null || seconds === undefined || Number.isNaN(seconds) || seconds < 0) return '—';
  if (seconds < 60) return `${Math.round(seconds)} s`;
  if (seconds < 3600) {
    const minutes = Math.floor(seconds / 60);
    const restSeconds = Math.floor(seconds % 60);
    return restSeconds > 0 ? `${minutes} min ${restSeconds} s` : `${minutes} min`;
  }
  if (seconds < 86400) {
    const hours = Math.floor(seconds / 3600);
    const restMinutes = Math.floor((seconds % 3600) / 60);
    return restMinutes > 0 ? `${hours} h ${restMinutes} min` : `${hours} h`;
  }
  return '> 24 h';
};

/**
 * Formats a timestamp to German locale with time zone.
 */
export const formatTimestamp = (value: string | null | undefined): string => {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.valueOf())) return value;
  return date.toLocaleString('de-AT', { timeZone: 'Europe/Vienna' });
};
