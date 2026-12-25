<script lang="ts">
  import { onMount } from 'svelte';
  import type { Component } from 'svelte';
  import {
    BarChart3,
    BookOpen,
    CalendarDays,
    Clock,
    Inbox,
    PawPrint,
    Sparkles,
    Ticket,
  } from '@lucide/svelte';
  import type { Gutschein } from '../../utils/gutschein';
  import { ausgabenSumme, einnahmenSumme, type AbrechnungEintrag } from '../../utils/abrechnung';
  import { formatCurrency, formatDate, toNumber } from '../../utils/formatters';
  import { apiRequest, type ApiResult } from '../../utils/api';
  import { beiRueckkehr } from '../../utils/pwa';
  import { normalizeMessageStats, type MessageStats } from '../../utils/messages';

  type Tile = {
    icon: Component;
    href: string;
    title: string;
    value?: string | null;
    detail?: string | null;
  };

  let alpakaCount = $state<number | null>(null);
  let ereignisse = $state<AbrechnungEintrag[] | null>(null);
  let kassenSaldo = $state<number | null>(null);
  let gutscheine = $state<Gutschein[] | null>(null);
  let stats = $state<MessageStats | null>(null);

  // Ereignisse sind die Abrechnungs-Buchungen mit Tierbezug; die Übersicht
  // holt alle Jahre in einem Rutsch und filtert auf sie.
  const latestEreignis = $derived.by(() => {
    if (!ereignisse || ereignisse.length === 0) return null;
    return ereignisse.toSorted((a, b) => b.datum.localeCompare(a.datum))[0];
  });
  const summeOffen = $derived(
    gutscheine === null
      ? null
      : gutscheine.reduce((summe, g) => (!g.eingeloestAm ? summe + toNumber(g.betrag) : summe), 0),
  );
  const spamPct = $derived(
    stats && stats.total > 0 ? Math.round((stats.spam / stats.total) * 100) : null,
  );

  const hofTiles = $derived<Tile[]>([
    {
      icon: BookOpen,
      href: '/abrechnung?tab=kassenbuch',
      title: 'Kassenbuch',
      value: kassenSaldo === null ? null : formatCurrency(kassenSaldo),
      detail: `Saldo ${new Date().getFullYear()} · Buchung erfassen`,
    },
    {
      icon: PawPrint,
      href: '/alpakas',
      title: 'Alpakas',
      value: alpakaCount === null ? null : String(alpakaCount),
      detail: alpakaCount === null ? null : 'Stammdaten und Ereignisse',
    },
    {
      icon: CalendarDays,
      href: '/alpakas',
      title: 'Ereignisse',
      value: ereignisse === null ? null : String(ereignisse.length),
      detail:
        ereignisse === null
          ? null
          : latestEreignis
            ? `Letztes: ${latestEreignis.bezeichnung || 'Ereignis'} · ${formatDate(latestEreignis.datum)}`
            : 'Noch keine Ereignisse.',
    },
    {
      icon: Ticket,
      href: '/gutscheine',
      title: 'Gutscheine',
      value: summeOffen === null ? null : formatCurrency(summeOffen),
      detail: summeOffen === null ? null : 'Noch nicht eingelöst',
    },
    {
      icon: Sparkles,
      href: '/assistent',
      title: 'Assistent',
      value: undefined,
      detail: 'Fragen zu Alpakas, Ereignissen und Gutscheinen im Chat stellen.',
    },
  ]);

  const websiteTiles = $derived<Tile[]>([
    {
      icon: Inbox,
      href: '/website/messages',
      title: 'Nachrichten',
      value: stats === null ? null : String(stats.total),
      detail:
        stats === null
          ? null
          : stats.total === 0
            ? 'Keine Nachrichten in 30 Tagen'
            : `${spamPct} % Spam`,
    },
    {
      icon: BarChart3,
      href: '/website/pageviews',
      title: 'Statistik',
      value: undefined,
      detail: 'Seitenaufrufe und Besucherquellen der Website.',
    },
    {
      icon: Clock,
      href: '/website/sitzungen',
      title: 'Sitzungen',
      value: undefined,
      detail: 'Sitzungsverläufe der Website-Besucher.',
    },
  ]);

  const clusters = $derived([
    { label: 'Hof', tiles: hofTiles },
    { label: 'Website', tiles: websiteTiles },
  ]);

  function toData<T>(outcome: ApiResult<T>): T | null {
    return outcome.ok ? outcome.data : null;
  }

  async function load() {
    const [alpakasOutcome, abrechnungOutcome, gutscheineOutcome, statsOutcome] = await Promise.all([
      apiRequest<{ id: string }[]>('/api/alpakas'),
      apiRequest<AbrechnungEintrag[]>('/api/abrechnung?jahr=alle'),
      apiRequest<Gutschein[]>('/api/gutscheine'),
      apiRequest<unknown>('/api/messages/stats?days=30'),
    ]);

    alpakaCount = toData(alpakasOutcome)?.length ?? null;
    const eintraege = toData(abrechnungOutcome);
    const diesesJahr = eintraege?.filter((eintrag) =>
      eintrag.datum.startsWith(`${new Date().getFullYear()}-`),
    );
    kassenSaldo = diesesJahr ? einnahmenSumme(diesesJahr) - ausgabenSumme(diesesJahr) : null;
    // Ereignisse sind die Abrechnungs-Buchungen mit Tierbezug (ADR 0003).
    ereignisse =
      eintraege?.filter((eintrag) => eintrag.art === 'ausgabe' && eintrag.alpakaIds.length > 0) ??
      null;
    gutscheine = toData(gutscheineOutcome);
    const statsRaw = toData(statsOutcome);
    stats = statsRaw === null ? null : normalizeMessageStats(statsRaw);
  }

  onMount(() => {
    load();
    return beiRueckkehr(load);
  });
</script>

<section class="overview section">
  <div class="container">
    {#each clusters as cluster (cluster.label)}
      <div class="cluster">
        <h2 class="cluster-label">{cluster.label}</h2>
        <div class="tile-grid">
          {#each cluster.tiles as tile (tile.title)}
            {@const Icon = tile.icon}
            <a class="tile" href={tile.href}>
              <span class="tile-icon" aria-hidden="true">
                <Icon />
              </span>
              <span class="tile-body">
                <span class="tile-title">{tile.title}</span>
                {#if tile.value !== undefined}
                  <span class="tile-value">{tile.value ?? '–'}</span>
                {/if}
                {#if tile.detail}
                  <span class="tile-detail">{tile.detail}</span>
                {/if}
              </span>
            </a>
          {/each}
        </div>
      </div>
    {/each}
  </div>
</section>

<style>
  .overview {
    background-color: var(--schurwolle);
    color: var(--taubenblau);
  }

  .cluster {
    margin-bottom: 2rem;
  }

  .cluster-label {
    margin: 0 0 0.75rem;
    font-size: 0.9rem;
    font-weight: 700;
    text-transform: uppercase;
    letter-spacing: 0.08em;
    color: var(--weidegruen);
    text-align: left;
  }

  .tile-grid {
    display: flex;
    flex-wrap: wrap;
    gap: 1rem;
  }

  .tile {
    /* Umbrechende Kacheln füllen ihre Zeile, keine steht allein in einer Spalte. */
    flex: 1 1 14rem;
    display: flex;
    align-items: flex-start;
    gap: 0.85rem;
    background: var(--weiss);
    border-radius: 0.75rem;
    padding: 1.25rem;
    box-shadow: 0 4px 16px rgba(0, 0, 0, 0.06);
    border: 1px solid rgb(var(--tinte) / 0.1);
    text-decoration: none;
    color: var(--taubenblau);
    transition: transform 0.15s ease;
  }

  .tile:hover,
  .tile:focus-visible {
    transform: translateY(-2px);
  }

  .tile:focus-visible {
    outline: 2px solid var(--weidegruen);
    outline-offset: 2px;
  }

  .tile-icon {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 2.5rem;
    height: 2.5rem;
    border-radius: 999px;
    background-color: var(--himmelblau);
    color: var(--schurwolle);
  }

  .tile-icon :global(svg) {
    width: 1.25rem;
    height: 1.25rem;
  }

  .tile-body {
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
    min-width: 0;
  }

  .tile-title {
    font-weight: 600;
    line-height: 1.3;
  }

  .tile-value {
    font-size: 1.5rem;
    font-weight: 700;
    line-height: 1.2;
  }

  .tile-detail {
    font-size: 0.85rem;
    color: rgb(var(--tinte) / 0.7);
    line-height: 1.4;
  }
</style>
