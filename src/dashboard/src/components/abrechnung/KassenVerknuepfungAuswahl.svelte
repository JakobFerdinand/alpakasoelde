<script lang="ts">
  import type { AbrechnungEintrag } from '../../utils/abrechnung';
  import { formatCurrency, formatDate } from '../../utils/formatters';
  import { KASSEN_PERSONEN } from '../../utils/buchungsregeln';
  import { passendeKassenbewegungen } from '../../utils/verknuepfungen';

  let {
    art,
    betrag,
    eintraege,
    gegenbuchungId = null,
    festerBetrag = false,
    person = $bindable(''),
    auswahl = $bindable(''),
    loesen = $bindable(false),
  }: {
    art: AbrechnungEintrag['art'];
    betrag: number;
    eintraege: AbrechnungEintrag[];
    gegenbuchungId?: string | null;
    festerBetrag?: boolean;
    person?: string;
    auswahl?: string;
    loesen?: boolean;
  } = $props();
  const normal = $derived(art === 'einnahme' || art === 'ausgabe');
  const label = $derived(art === 'ausgabe' ? 'Bareinlage' : 'Barentnahme');
  const partner = $derived(eintraege.find((eintrag) => eintrag.id === gegenbuchungId));
  const passend = $derived(passendeKassenbewegungen(eintraege, art, person, betrag));

  $effect(() => {
    if (!gegenbuchungId && auswahl && auswahl !== 'neu' && !passend.some((b) => b.id === auswahl))
      auswahl = '';
  });
</script>

<div class="verknuepfung-auswahl">
  {#if gegenbuchungId}
    <p>
      Verknüpft mit <strong>{partner?.bezeichnung ?? 'Buchung'}</strong>
      {#if partner}vom {formatDate(partner.datum)} · {formatCurrency(partner.betrag)}{/if}.
    </p>
    <label class="loesen">
      <input type="checkbox" bind:checked={loesen} /> Verknüpfung lösen (beide Buchungen behalten)
    </label>
  {/if}
  {#if normal && !loesen}
    <div class="felder">
      <label>
        <span>{art === 'ausgabe' ? 'Privat bezahlt von' : 'Direkte Barentnahme durch'}</span>
        <select
          bind:value={person}
          aria-label={art === 'ausgabe' ? 'Privat bezahlt von' : 'Direkte Barentnahme durch'}
        >
          <option value="" disabled={!!gegenbuchungId}>Keine Verknüpfung</option>
          {#each KASSEN_PERSONEN as name}<option value={name}>{name}</option>{/each}
        </select>
      </label>
      {#if person && !gegenbuchungId}
        <label>
          <span>{label}</span>
          <select bind:value={auswahl} aria-label={`${label} zuordnen`}>
            <option value="" disabled>Bitte auswählen</option>
            <option value="neu">Neue {label} automatisch anlegen</option>
            {#each passend as buchung (buchung.id)}
              <option value={buchung.id}>
                Vorhanden: {formatDate(buchung.datum)} · {buchung.bezeichnung} · {formatCurrency(
                  buchung.betrag,
                )}
              </option>
            {/each}
          </select>
        </label>
      {/if}
    </div>
    {#if person}
      <p class="hinweis">
        {#if gegenbuchungId}
          {#if festerBetrag}
            Die Person der Barentnahme kann geändert werden. Der Betrag entspricht dem
            Gutscheinwert.
          {:else}
            Betrag und zugeordnete Person werden bei beiden Buchungen gemeinsam geändert.
          {/if}
        {:else if auswahl === 'neu'}
          Beim Speichern wird eine {label} über {formatCurrency(betrag)} mit derselben Person angelegt.
          {#if passend.length > 0}Es gibt bereits passende Buchungen. Wähle eine davon, wenn sie zu
            diesem Vorgang gehört.{/if}
        {:else}
          Eine vorhandene {label} mit gleichem Betrag und derselben Person wird nur verknüpft, nicht noch
          einmal angelegt.
        {/if}
      </p>
    {/if}
  {:else if gegenbuchungId && !loesen}
    <p class="hinweis">
      Betrag und Person werden über die verknüpfte Einnahme oder Ausgabe geändert.
    </p>
  {/if}
</div>

<style>
  .verknuepfung-auswahl {
    margin: 0.6rem 0;
    font-size: 0.9rem;
  }
  p {
    margin: 0.4rem 0;
  }
  .felder {
    display: flex;
    flex-wrap: wrap;
    gap: 0.6rem 1rem;
  }
  .felder label {
    display: grid;
    gap: 0.25rem;
    flex: 1 1 15rem;
    min-width: 0;
  }
  select {
    width: 100%;
    min-width: 0;
    font: inherit;
    min-height: 2.5rem;
    padding: 0.35rem 0.75rem;
    border: 1px solid rgb(var(--tinte) / 0.2);
    border-radius: 0.6rem;
    background: var(--weiss);
    color: var(--taubenblau);
  }
  .loesen {
    display: flex;
    align-items: center;
    gap: 0.4rem;
    margin-bottom: 0.5rem;
  }
  .hinweis {
    color: rgb(var(--tinte) / 0.75);
  }
</style>
