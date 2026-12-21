#!/usr/bin/env bash
set -euo pipefail

# Creates a VAPID key pair for Web Push (new messages as notifications on the installed
# dashboard app) and prints the commands that store it in the GitHub environment
# `production`. Nothing is written to Azure or GitHub; sync-swappsettings.sh (run by the
# infra-deploy and website-editor workflows) copies the values into the app settings:
# the jobs app receives all three, the dashboard only the public key.
#
# A new key pair invalidates every existing subscription: each device then has to
# switch notifications off and on again in the dashboard settings.
#
# Usage: generate-vapid-keys.sh mailto:contact@example.at
#
# Requirements: node. The output contains the private key, so do not paste it anywhere else.

SUBJECT="${1:-}"

if [[ ! "$SUBJECT" =~ ^(mailto:|https://) ]]; then
  echo "Usage: $0 <mailto:address or https://url>  (the push services use it to reach the sender)" >&2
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

cat <<EOF
Run these commands (gh logged in, inside the repository):

gh variable set VAPID_PUBLIC_KEY --env production --body '$public_key'
gh variable set VAPID_SUBJECT --env production --body '$SUBJECT'
gh secret set VAPID_PRIVATE_KEY --env production --body '$private_key'

Then run the "Deploy Infrastructure" workflow so that the settings are synced.
EOF
