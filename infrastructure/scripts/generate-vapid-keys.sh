#!/usr/bin/env bash
set -euo pipefail

# Creates the VAPID key pair for Web Push (new messages as notifications on the
# installed dashboard app) and stores it in kv-alpakasoelde. Run it once; run
# sync-swappsettings.sh (or the infra-deploy workflow) afterwards: the message
# jobs app receives all three values, the dashboard only the public key.
#
# A new key pair invalidates every existing subscription: each device then has to
# switch notifications off and on again in the dashboard settings.
#
# Usage: generate-vapid-keys.sh mailto:contact@example.at
#
# Requirements: az (logged in with write access to the vault), node.
# The private key is never printed.

KEY_VAULT="${KEY_VAULT:-kv-alpakasoelde}"
SUBJECT="${1:-}"

if [[ ! "$SUBJECT" =~ ^(mailto:|https://) ]]; then
  echo "Usage: $0 <mailto:address or https://url>  (the push services use it to reach the sender)" >&2
  exit 1
fi

if az keyvault secret show --vault-name "$KEY_VAULT" --name VapidPrivateKey >/dev/null 2>&1; then
  echo "A VAPID key pair already exists in $KEY_VAULT; delete the three Vapid* secrets first to replace it." >&2
  exit 1
fi

# Uncompressed P-256 point (0x04, X, Y) as the public key, the scalar D as the private key, both base64url.
keys=$(node --input-type=module -e "
import { generateKeyPairSync } from 'node:crypto';
const jwk = generateKeyPairSync('ec', { namedCurve: 'prime256v1' }).privateKey.export({ format: 'jwk' });
const pub = Buffer.concat([Buffer.from([4]), Buffer.from(jwk.x, 'base64url'), Buffer.from(jwk.y, 'base64url')]).toString('base64url');
console.log(pub + ' ' + jwk.d);
")
public_key="${keys% *}"
private_key="${keys#* }"

for pair in "VapidPublicKey=$public_key" "VapidPrivateKey=$private_key" "VapidSubject=$SUBJECT"; do
  az keyvault secret set --vault-name "$KEY_VAULT" --name "${pair%%=*}" --value "${pair#*=}" --only-show-errors >/dev/null
  echo "Stored ${pair%%=*}"
done

echo "Done. Now run infrastructure/scripts/sync-swappsettings.sh to apply the settings."
