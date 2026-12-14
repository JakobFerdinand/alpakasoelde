/**
 * Readers for the pageviews API. The answers arrive in camelCase; these
 * readers only fill gaps of truncated payloads with safe defaults.
 */

export type PathCount = { path: string; count: number };
export type DeviceCount = { category: string; count: number };
export type OriginCount = { domain: string; count: number };
export type Bucket = { period: string; group: string | null; count: number };
export type AudienceBucket = { period: string; visitors: number; sessions: number };
export type NavigationCount = { type: string; count: number };
export type Granularity = 'week' | 'day' | 'hour';
export type GroupBy = 'path' | 'device' | 'origin';
export type ChartType = 'bars-stacked' | 'bars-grouped' | 'line' | 'area';

export type StatsResult = {
  total: number;
  uniquePaths: number;
  topPaths: PathCount[];
  devices: DeviceCount[];
  origins: OriginCount[];
  series: Bucket[];
  sessions: number;
  visitors: number;
  navigations: NavigationCount[];
  audienceSeries: AudienceBucket[];
  granularity: Granularity;
  groupBy: GroupBy | 'total';
};

const asString = (raw: unknown): string => (typeof raw === 'string' ? raw : '');

const asCount = (raw: unknown): number => (typeof raw === 'number' ? raw : 0);

const pathCounts = (raw: unknown): PathCount[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const path = entry as PathCount | null;
        return { path: asString(path?.path), count: asCount(path?.count) };
      })
    : [];

const deviceCounts = (raw: unknown): DeviceCount[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const device = entry as DeviceCount | null;
        return { category: asString(device?.category), count: asCount(device?.count) };
      })
    : [];

const originCounts = (raw: unknown): OriginCount[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const origin = entry as OriginCount | null;
        return { domain: asString(origin?.domain), count: asCount(origin?.count) };
      })
    : [];

const buckets = (raw: unknown): Bucket[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const bucket = entry as Bucket | null;
        return {
          period: asString(bucket?.period),
          group: bucket?.group ?? null,
          count: asCount(bucket?.count),
        };
      })
    : [];

const audienceBuckets = (raw: unknown): AudienceBucket[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const bucket = entry as AudienceBucket | null;
        return {
          period: asString(bucket?.period),
          visitors: asCount(bucket?.visitors),
          sessions: asCount(bucket?.sessions),
        };
      })
    : [];

const navigationCounts = (raw: unknown): NavigationCount[] =>
  Array.isArray(raw)
    ? raw.map((entry) => {
        const navigation = entry as NavigationCount | null;
        return { type: asString(navigation?.type), count: asCount(navigation?.count) };
      })
    : [];

export const normalizePageViewStats = (raw: unknown): StatsResult => {
  const payload = raw as StatsResult | null;
  return {
    total: asCount(payload?.total),
    uniquePaths: asCount(payload?.uniquePaths),
    topPaths: pathCounts(payload?.topPaths),
    devices: deviceCounts(payload?.devices),
    origins: originCounts(payload?.origins),
    series: buckets(payload?.series),
    sessions: asCount(payload?.sessions),
    visitors: asCount(payload?.visitors),
    navigations: navigationCounts(payload?.navigations),
    audienceSeries: audienceBuckets(payload?.audienceSeries),
    granularity: payload?.granularity ?? 'day',
    groupBy: payload?.groupBy ?? 'total',
  };
};

/**
 * The one definition of the /pageviews/stats range rules, mirroring the
 * server's parsing in GetPageViewStats.Parse: max 180 days of lookback,
 * hour granularity only up to 28 days, a valid custom range overriding
 * the days window, and unknown granularities falling back to 'week'.
 */
const MAX_STATS_DAYS = 180;
export const MAX_HOUR_GRANULARITY_DAYS = 28;
const DEFAULT_STATS_DAYS = 28;

const DAY_MS = 86_400_000;

/** The lookback window (days ↔ custom from/to) before granularity rules apply. */
export type StatsWindow = {
  days: number;
  from: string | null;
  to: string | null;
};

/** The requested window; the same shape as {@link StatsWindow} before normalisation. */
type StatsWindowInput = StatsWindow;

/** The requested window together with the requested granularity. */
type StatsRangeInput = StatsWindow & {
  granularity: string;
};

/** The query range after normalisation; also the shape of the request params. */
export type StatsRange = StatsWindow & {
  granularity: Granularity;
};

/** Days since 1970-01-01 for a yyyy-mm-dd string, or null when unparseable. */
const dayNumberOf = (value: string): number | null => {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return null;
  const parsed = Date.parse(value);
  return Number.isNaN(parsed) ? null : Math.round(parsed / DAY_MS);
};

/**
 * Resolves the requested window: a fully valid custom range (both dates
 * parseable, to >= from) overrides the days, otherwise the days apply
 * (capped like the server, defaulting to 28 when not positive).
 */
export const normalizeStatsWindow = (input: StatsWindowInput): StatsWindow => {
  let days =
    Number.isFinite(input.days) && input.days > 0
      ? Math.min(input.days, MAX_STATS_DAYS)
      : DEFAULT_STATS_DAYS;

  let from: string | null = null;
  let to: string | null = null;
  const fromDate = input.from === null ? null : dayNumberOf(input.from);
  const toDate = input.to === null ? null : dayNumberOf(input.to);
  if (fromDate !== null && toDate !== null && toDate >= fromDate) {
    days = Math.min(toDate - fromDate + 1, MAX_STATS_DAYS);
    from = input.from;
    to = input.to;
  }

  return { days, from, to };
};

export const normalizeStatsRange = (input: StatsRangeInput): StatsRange => {
  const granularities: Granularity[] = ['week', 'day', 'hour'];
  const granularity: Granularity = granularities.includes(input.granularity as Granularity)
    ? (input.granularity as Granularity)
    : 'week';

  const { days, from, to } = normalizeStatsWindow(input);
  return {
    days: granularity === 'hour' ? Math.min(days, MAX_HOUR_GRANULARITY_DAYS) : days,
    from,
    to,
    granularity,
  };
};

/** Hour granularity is only offered up to the 28-day cap; beyond it demote to day. */
export const granularityForDays = (granularity: Granularity, days: number): Granularity =>
  granularity === 'hour' && days > MAX_HOUR_GRANULARITY_DAYS ? 'day' : granularity;

/** Query params for one /pageviews/stats call; a custom range replaces days. */
export const statsQueryParams = (range: StatsRange, groupBy: string): URLSearchParams => {
  const params = new URLSearchParams({ granularity: range.granularity, groupBy });
  if (range.from !== null && range.to !== null) {
    params.set('from', range.from);
    params.set('to', range.to);
  } else {
    params.set('days', String(range.days));
  }
  return params;
};

/** Chart row as layerchart consumes it; a null series group reads as Gesamt. */
export type SeriesRow = { period: string; group: string; count: number };

export const toSeriesRows = (stats: StatsResult | null): SeriesRow[] =>
  (stats?.series ?? []).map((row) => ({
    period: row.period,
    group: row.group ?? 'Gesamt',
    count: row.count,
  }));

export const toAudienceRows = (stats: StatsResult | null): SeriesRow[] =>
  (stats?.audienceSeries ?? []).flatMap((entry) => [
    { period: entry.period, group: 'Besucher', count: entry.visitors },
    { period: entry.period, group: 'Sitzungen', count: entry.sessions },
  ]);

/** Splits an ISO period string ('yyyy-MM-dd' or 'yyyy-MM-ddTHH:mm') into parts. */
const splitPeriod = (period: string) => {
  const [datePart = '', timePart] = period.split('T');
  const [year = '', month = '', day = ''] = datePart.split('-');
  return { timePart, day, month, year };
};

/** Tooltip and table label; week periods name the Monday they start on. */
export const formatPeriodLabel = (period: string, granularity: Granularity): string => {
  const { timePart, day, month, year } = splitPeriod(period);
  if (timePart) return `${day}.${month}. ${timePart}`;
  if (granularity === 'week') return `Woche ab ${day}.${month}.${year}`;
  return `${day}.${month}.${year}`;
};

/** Axis label; same as the tooltip label without the week prefix. */
export const formatAxisLabel = (period: string): string => {
  const { timePart, day, month, year } = splitPeriod(period);
  if (timePart) return `${day}.${month}. ${timePart}`;
  return `${day}.${month}.${year}`;
};
