#!/usr/bin/env bash
set -euo pipefail

# Migrates the legacy `events` table into the `abrechnung` table: an event
# becomes one expense row with Tierbezug (AlpakaIds), Bezeichnung = EventType,
# Notiz = Comment and Betrag = Cost (0 for cost-less events, Kategorie stays
# empty there). Run BEFORE deploying the dashboard API that stops reading the
# `events` table, otherwise the events vanish from the UI until this has run.
#
# Safe to re-run: a row whose RowKey (the event's SharedEventId) already exists
# in `abrechnung` is skipped, and the `events` table itself is left untouched
# as archive.
#
# Requirements: az (logged in), jq.

STORAGE_ACCOUNT="${STORAGE_ACCOUNT:-alpakasoelde}"
KEY_VAULT="${KEY_VAULT:-kv-alpakasoelde}"
KEY_VAULT_SECRET="${KEY_VAULT_SECRET:-AZURE-STORAGE-ACCOUNT-KEY}"
# events: PartitionKey = AlpakaId, eine Zeile pro Alpaka, alle teilen SharedEventId.
# abrechnung: PartitionKey = AbrechnungPartition, RowKey = die neue Buchungs-Id.
EVENTS_TABLE=events
ABRECHNUNG_TABLE=abrechnung
ABRECHNUNG_PARTITION=AbrechnungPartition

STORAGE_KEY="$(az keyvault secret show --vault-name "$KEY_VAULT" --name "$KEY_VAULT_SECRET" --query value -o tsv)"

query_all() {
  local table="$1" marker=""
  local -a args=()
  while :; do
    args=(--account-name "$STORAGE_ACCOUNT" --account-key "$STORAGE_KEY" --table-name "$table")
    [ -n "$marker" ] && args+=(--marker "$marker")
    local page
    page="$(az storage entity query "${args[@]}" --output json)"
    jq -r '.items[] | @base64' <<<"$page"
    # az gibt 'nextMarker: {}' aus, wenn keine nächste Seite folgt; nur ein
    # echter String führt zu einem weiteren Aufruf.
    marker="$(jq -r 'if (.nextMarker? | type) == "string" then .nextMarker else empty end' <<<"$page")"
    [ -z "$marker" ] && break
  done
}

# SharedEventId fehlt in sehr alten Zeilen; dann ist der RowKey der Gruppen-Key.
gruppiert="$(query_all "$EVENTS_TABLE" \
  | base64 -d \
  | jq -s '[.[] | {key: (if .SharedEventId then .SharedEventId else .RowKey end), row: .}]
      | group_by(.key)
      | map({
          sharedEventId: .[0].key,
          eventType: .[0].row.EventType,
          eventDate: .[0].row.EventDate,
          comment: (.[0].row.Comment // null),
          cost: (.[0].row.Cost // 0),
          alpakaIds: (map(.row.PartitionKey) | unique | join(";"))
        })')"

count="$(jq length <<<"$gruppiert")"
echo "Found $count event(s) in $EVENTS_TABLE."

for i in $(seq 0 $((count - 1))); do
  entity="$(jq -r ".[$i]" <<<"$gruppiert")"
  rowKey="$(jq -r .sharedEventId <<<"$entity")"
  bezeichnung="$(jq -r .eventType <<<"$entity")"
  eventDate="$(jq -r .eventDate <<<"$entity")"
  notiz="$(jq -r '.comment // ""' <<<"$entity")"
  alpakaIds="$(jq -r .alpakaIds <<<"$entity")"
  cost="$(jq -r .cost <<<"$entity")"

  # az storage entity insert erwartet 'key=value'-Paare statt JSON; Typen
  # kommen als eigene '@odata.type'-Paare mit.
  entity_args=(
    "PartitionKey=$ABRECHNUNG_PARTITION"
    "RowKey=$rowKey"
    "Art=ausgabe"
    "Datum=$eventDate"
    "Datum@odata.type=Edm.DateTime"
    "Bezeichnung=$bezeichnung"
    "Anzahl=1"
    "Einzelpreis=$cost"
    "Einzelpreis@odata.type=Edm.Double"
    "Betrag=$cost"
    "Betrag@odata.type=Edm.Double"
    "Bezahlt=true"
    "Bezahlt@odata.type=Edm.Boolean"
    "AlpakaIds=$alpakaIds"
  )
  # Betrag 0 ist ein reines Ereignis: keine Kategorie. Mit Kosten gilt der
  # Ereignistyp als Kategorie.
  [ "$cost" != "0" ] && entity_args+=("Kategorie=$bezeichnung" "Kategorie@odata.type=Edm.String")
  [ -n "$notiz" ] && entity_args+=("Notiz=$notiz" "Notiz@odata.type=Edm.String")

  if az storage entity show \
      --account-name "$STORAGE_ACCOUNT" --account-key "$STORAGE_KEY" \
      --table-name "$ABRECHNUNG_TABLE" \
      --partition-key "$ABRECHNUNG_PARTITION" --row-key "$rowKey" >/dev/null 2>&1; then
    echo "skip  $rowKey $bezeichnung — already in $ABRECHNUNG_TABLE."
    continue
  fi

  az storage entity insert \
    --account-name "$STORAGE_ACCOUNT" --account-key "$STORAGE_KEY" \
    --table-name "$ABRECHNUNG_TABLE" \
    --entity "${entity_args[@]}" >/dev/null
  echo "migr. $rowKey $bezeichnung ($alpakaIds, $eventDate, $cost EUR)"
done

echo "Done. The $EVENTS_TABLE table stays in place as archive."
