<script lang="ts">
  // PROTOTYPE (wegwerfbar): Drei Varianten einer klaren Einnahmen/Ausgaben-
  // Rechnung pro Jahr, umschaltbar über ?variant= (a/b/c), Pfeiltasten oder
  // die schwebende Leiste unten. Route: /prototype/abrechnung.
  // Fragen, die der Prototyp beantworten soll: Welche Gliederung liest sich
  // am klarsten - Jahresübersicht, Kassenbuch oder Monatsraster?
  import PrototypeSwitcher, { type Variante } from './PrototypeSwitcher.svelte';
  import AbrechnungAReport from './AbrechnungAReport.svelte';
  import AbrechnungBKassenbuch from './AbrechnungBKassenbuch.svelte';
  import AbrechnungCMonatsraster from './AbrechnungCMonatsraster.svelte';

  const varianten: Variante[] = [
    { key: 'a', name: 'Jahresabschluss' },
    { key: 'b', name: 'Kassenbuch' },
    { key: 'c', name: 'Monatsraster' },
  ];

  const startVariante = () => {
    const ausUrl = new URLSearchParams(window.location.search).get('variant');
    return varianten.some((variante) => variante.key === ausUrl) ? (ausUrl as string) : 'a';
  };

  let current = $state(startVariante());

  const setzen = (key: string) => {
    current = key;
    const url = new URL(window.location.href);
    url.searchParams.set('variant', key);
    window.history.replaceState(null, '', url);
  };

  const cycle = (richtung: 1 | -1) => {
    const index = varianten.findIndex((variante) => variante.key === current);
    const naechster = varianten[(index + richtung + varianten.length) % varianten.length];
    setzen(naechster.key);
  };

  const onKeydown = (event: KeyboardEvent) => {
    const ziel = event.target as HTMLElement | null;
    if (
      ziel &&
      (ziel.tagName === 'INPUT' || ziel.tagName === 'TEXTAREA' || ziel.isContentEditable)
    ) {
      return;
    }
    if (event.key === 'ArrowLeft') cycle(-1);
    if (event.key === 'ArrowRight') cycle(1);
  };

  const leisteZeigen = !import.meta.env.PROD;
</script>

<svelte:window onkeydown={leisteZeigen ? onKeydown : undefined} />

{#if current === 'a'}
  <AbrechnungAReport />
{:else if current === 'b'}
  <AbrechnungBKassenbuch />
{:else if current === 'c'}
  <AbrechnungCMonatsraster />
{/if}

{#if leisteZeigen}
  <PrototypeSwitcher {varianten} {current} {cycle} />
{/if}
