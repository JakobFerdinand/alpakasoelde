#!/usr/bin/env bash
set -euo pipefail

# Re-applies the app settings of the two Static Web Apps and of the message
# worker's Function App from Key Vault. Called by the infra-deploy workflow after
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
WORKER_APP="${WORKER_APP:-func-alpakasoelde-worker}"

# The website only validates and queues contact messages; spam check, email and push belong to the worker.
WEBSITE_KEYS=(StorageConnection AZURE_STORAGE_ACCOUNT_KEY AZURE_STORAGE_ACCOUNT_NAME APPLICATIONINSIGHTS_CONNECTION_STRING)
DASHBOARD_KEYS=(StorageConnection AZURE_STORAGE_ACCOUNT_KEY AZURE_STORAGE_ACCOUNT_NAME OpenAiEndpoint OpenAiApiKey OpenAiAssistantDeployment)
WORKER_KEYS=(StorageConnection APPLICATIONINSIGHTS_CONNECTION_STRING EmailConnection EmailSenderAddress ReceiverEmailAddresses OpenAiEndpoint OpenAiApiKey OpenAiDeployment)

# The editor can be deployed before the GitHub App has been installed.
cms_key=$(az keyvault secret list --vault-name "$KEY_VAULT" --query "[?name=='WebsiteGitHubApp'].name" -o tsv)
if [[ "$cms_key" == WebsiteGitHubApp || "${1:-}" == --dashboard-only ]]; then
  DASHBOARD_KEYS+=(WebsiteGitHubApp)
fi

# Web Push stays off until generate-vapid-keys.sh has stored the whole key pair.
vapid_count=$(az keyvault secret list --vault-name "$KEY_VAULT" --query "length([?name=='VapidPublicKey' || name=='VapidPrivateKey' || name=='VapidSubject'])" -o tsv)
if [[ "$vapid_count" == 3 ]]; then
  # The dashboard hands the public key to the browser; only the worker signs and sends.
  DASHBOARD_KEYS+=(VapidPublicKey)
  WORKER_KEYS+=(VapidPublicKey VapidPrivateKey VapidSubject)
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
  local -a keys=("${@:2}")
  local -a args=()
  local key value

  for key in "${keys[@]}"; do
    value=$(fetch_secret "$key")
    args+=("$key=$value")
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
  local -a keys=("${@:2}")
  local -a args=()
  local key value

  for key in "${keys[@]}"; do
    value=$(fetch_secret "$key")
    args+=("$key=$value")
  done

  echo "Applying app settings to $app: ${keys[*]}"
  az functionapp config appsettings set \
    --resource-group "$RESOURCE_GROUP" \
    --name "$app" \
    --settings "${args[@]}" \
    --only-show-errors >/dev/null
}

if [[ "${1:-}" != --dashboard-only ]]; then
  apply_to_site "$WEBSITE_SITE" "${WEBSITE_KEYS[@]}"
  apply_to_function_app "$WORKER_APP" "${WORKER_KEYS[@]}"
fi
apply_to_site "$DASHBOARD_SITE" "${DASHBOARD_KEYS[@]}"

echo "App settings synced from Key Vault."
