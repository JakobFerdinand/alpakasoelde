#!/usr/bin/env bash
set -euo pipefail

# Re-applies the app settings of the two Static Web Apps and of the message
# jobs app's Function App from Key Vault. Called by the infra-deploy workflow after
# every infrastructure deployment so that app settings always reflect the
# secrets stored in the vault (`az staticwebapp appsettings set` replaces the
# full settings list; so does redeploying the Function App's Bicep).
#
# Requirements:
#   - az (logged in with access to the vault, the static web apps and the Function App)
#
# Secrets are never printed; only the applied key names are shown.

RESOURCE_GROUP="${RESOURCE_GROUP:-RG-Alpakasoelde}"
KEY_VAULT="${KEY_VAULT:-kv-alpakasoelde}"
WEBSITE_SITE="${WEBSITE_SITE:-alpakasoelde}"
DASHBOARD_SITE="${DASHBOARD_SITE:-alpakasoelde-dashboard}"
JOBS_APP="${JOBS_APP:-func-alpakasoelde-jobs}"

# The website only validates and queues contact messages; spam check, email and push belong to the jobs app.
WEBSITE_KEYS=(StorageConnection AZURE_STORAGE_ACCOUNT_KEY AZURE_STORAGE_ACCOUNT_NAME APPLICATIONINSIGHTS_CONNECTION_STRING)
DASHBOARD_KEYS=(StorageConnection AZURE_STORAGE_ACCOUNT_KEY AZURE_STORAGE_ACCOUNT_NAME OpenAiEndpoint OpenAiApiKey OpenAiAssistantDeployment DecisionEndpoint DecisionApiKey DecisionDeployment)
JOBS_KEYS=(StorageConnection APPLICATIONINSIGHTS_CONNECTION_STRING EmailConnection EmailSenderAddress ReceiverEmailAddresses OpenAiEndpoint OpenAiApiKey OpenAiDeployment DecisionEndpoint DecisionApiKey DecisionDeployment)

# The editor can be deployed before the GitHub App has been installed.
cms_key=$(az keyvault secret list --vault-name "$KEY_VAULT" --query "[?name=='WebsiteGitHubApp'].name" -o tsv)
if [[ "$cms_key" == WebsiteGitHubApp || "${1:-}" == --dashboard-only ]]; then
  DASHBOARD_KEYS+=(WebsiteGitHubApp)
fi

# Web Push values come from the GitHub environment (VAPID_PUBLIC_KEY, VAPID_PRIVATE_KEY, VAPID_SUBJECT),
# not from Key Vault; see generate-vapid-keys.sh. Without any of them Web Push stays off.
# The dashboard hands the public key to the browser; only the jobs app signs and sends.
NO_EXTRA=()
DASHBOARD_EXTRA=()
JOBS_EXTRA=()
vapid_set=0
for name in VAPID_PUBLIC_KEY VAPID_PRIVATE_KEY VAPID_SUBJECT; do
  if [[ -n "${!name:-}" ]]; then vapid_set=$((vapid_set + 1)); fi
done
if [[ "$vapid_set" == 3 ]]; then
  DASHBOARD_EXTRA+=("VapidPublicKey=$VAPID_PUBLIC_KEY")
  JOBS_EXTRA+=("VapidPublicKey=$VAPID_PUBLIC_KEY" "VapidPrivateKey=$VAPID_PRIVATE_KEY" "VapidSubject=$VAPID_SUBJECT")
elif [[ "$vapid_set" != 0 ]]; then
  echo "VAPID_PUBLIC_KEY, VAPID_PRIVATE_KEY and VAPID_SUBJECT must be set together." >&2
  exit 1
fi

# Key Vault secret names only allow alphanumerics and hyphens, so app setting
# names are stored with '_' replaced by '-' (see seed-keyvault.sh).
normalize_name() {
  printf '%s' "$1" | tr '_' '-'
}

fetch_secret() {
  az keyvault secret show \
    --vault-name "$KEY_VAULT" \
    --name "$(normalize_name "$1")" \
    --query value \
    -o tsv
}

apply_to_site() {
  local site="$1"
  local -n extra="$2"
  local -a keys=("${@:3}")
  local -a args=()
  local key value

  for key in "${keys[@]}"; do
    value=$(fetch_secret "$key")
    args+=("$key=$value")
  done
  for key in "${extra[@]}"; do
    args+=("$key")
    keys+=("${key%%=*}")
  done

  echo "Applying app settings to $site: ${keys[*]}"
  az staticwebapp appsettings set \
    --resource-group "$RESOURCE_GROUP" \
    --name "$site" \
    --setting-names "${args[@]}" \
    --only-show-errors >/dev/null
}

# Unlike the Static Web Apps, `az functionapp config appsettings set` only adds or
# overwrites the given settings, so the platform settings from Bicep stay.
apply_to_function_app() {
  local app="$1"
  local -n extra="$2"
  local -a keys=("${@:3}")
  local -a args=()
  local key value

  for key in "${keys[@]}"; do
    value=$(fetch_secret "$key")
    args+=("$key=$value")
  done
  for key in "${extra[@]}"; do
    args+=("$key")
    keys+=("${key%%=*}")
  done

  echo "Applying app settings to $app: ${keys[*]}"
  az functionapp config appsettings set \
    --resource-group "$RESOURCE_GROUP" \
    --name "$app" \
    --settings "${args[@]}" \
    --only-show-errors >/dev/null
}

if [[ "${1:-}" != --dashboard-only ]]; then
  apply_to_site "$WEBSITE_SITE" NO_EXTRA "${WEBSITE_KEYS[@]}"
  apply_to_function_app "$JOBS_APP" JOBS_EXTRA "${JOBS_KEYS[@]}"
fi
apply_to_site "$DASHBOARD_SITE" DASHBOARD_EXTRA "${DASHBOARD_KEYS[@]}"

echo "App settings synced from Key Vault and the GitHub environment."
