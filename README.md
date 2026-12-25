# Alpakasoelde 🦙

The homepage of our alpaca farm.  
[Take a look](https://alpakasoelde.at)

## Color codes to use

| Hex     | Name        |
| ------- | ----------- |
| #9abfba | Auwasser    |
| #d7854b | Backstein   |
| #e1b14a | Blütenhonig |
| #8da5d3 | Himmelblau  |
| #b9bc49 | Jungtrieb   |
| #fbf7ed | Schurwolle  |
| #1f1f1d | Schwarz     |
| #4b5b73 | Taubenblau  |
| #698a6e | Weidegrün   |
| #ffffff | Weiss       |

## Infrastructure

The Azure estate is managed with Bicep under `infrastructure/` (`main.bicep` is
resource-group scoped, `main-subscription.bicep` covers the cost budget). Changes
to `infrastructure/**` deploy automatically via the `infra-deploy.yml` workflow,
which previews with `what-if` on PRs and applies on `main`. This includes an
`Microsoft-Decision-1.1` deployment (EU data zone) that classifies contact-form
submissions and suggests expense categories.

Preview a change with:

```sh
az deployment group what-if --resource-group RG-Alpakasoelde \
  --template-file infrastructure/main.bicep \
  --parameters infrastructure/main.bicepparam
```

## Contact messages, push notifications and the jobs app

```text
website  POST /api/send-message  -> validate -> queue `new-message`
jobs (Function App)    -> spam check -> table `messages` -> push to every device -> email
dashboard  Nachrichten           -> read / unread, unread count as badge on the Homescreen icon
```

The queue holds a message until the jobs app has processed it, and it retries a failed delivery five times; after that `new-message-poison` raises an alert (push, an email with the full text, and an error in the log).
Static Web Apps run HTTP functions only, so `src/jobs` is a Flex Consumption Function App
(`infrastructure/modules/function-app.bicep`) that deploys through `build-and-deploy-jobs.yml`. Order on the first
rollout: infrastructure first (it creates the queues and the Function App), then the jobs app, then the website.

Push stays off until the key pair exists:

1. `bash infrastructure/scripts/generate-vapid-keys.sh mailto:<contact address>` prints the key pair and the `gh`
   commands that store it in the GitHub environment `production` (variables `VAPID_PUBLIC_KEY` and `VAPID_SUBJECT`,
   secret `VAPID_PRIVATE_KEY`); nothing goes to Key Vault.
2. Run the _Deploy Infrastructure_ workflow (or `sync-swappsettings.sh` with the three values as environment variables):
   the jobs app gets all three, the dashboard only the public key. The website editor workflow passes them too.
3. On each iPhone, in the Homescreen app (iOS 16.4 or newer): _Einstellungen → Mitteilungen einschalten_, then
   _Testmitteilung senden_. iOS offers push only to the installed app, and the permission prompt appears on that tap.

A new key pair invalidates every subscription: switch notifications off and on again on each device.
Without the email settings the jobs app skips the email, so the Azure email service can be switched off once push works.

## Website editor (Dashboard → Website → Veranstaltungen / Seiten)

**Seiten** edits the three fixed pages `alpaka-wanderungen`, `produkte` and
`wollverarbeitung`. Their JSON files in `src/website/src/content/seiten/`
reference photos relative to the file so Astro can optimize them at build time.
The page gallery needs at least two images. **Veranstaltungen** continues to use
one Markdown file per event. Both editors use the same GitHub App and Azure
storage, with separate `Seiten` and `Veranstaltungen` draft partitions.

The editor uses the dashboard login. Each account needs the `admin` or
`collaborator` role and a mapping from its dashboard `/.auth/me` →
`clientPrincipal.userId` to a Git identity. Use the actual GitHub noreply
address from each account's **Settings → Emails**, not the SWA ID in the email.

1. Register a private GitHub App (no webhook required), grant **Contents: read and
   write** and **Actions: read**, and install only on `JakobFerdinand/alpakasoelde`.
   The app needs permission to fast-forward `main`. Check branch rules first:
   this flow does not merge PRs or sign commits.
2. Generate an app private key. Store the two JSON objects below as secrets
   `WEBSITE_GITHUB_APP` and `WEBSITE_GITHUB_USERS`, respectively, in **production** (only
   `main`), replacing the example values. Use
   the installation ID from the installation URL, the app's client ID, and the
   bot's numeric **user** ID from `https://api.github.com/users/APP-SLUG%5Bbot%5D`.
   JSON-encode the PEM with `\n` line breaks. Never commit the filled JSON or PEM.
3. Use the dedicated Entra application `sp-alpakasoelde-editor` (client ID in
   the environment variable `WEBSITE_EDITOR_CLIENT_ID`) with an OIDC federated
   credential for `repo:JakobFerdinand/alpakasoelde:environment:production`
   (issuer `https://token.actions.githubusercontent.com`, audience
   `api://AzureADTokenExchange`). Its Key Vault Secrets Officer role is scoped to
   `WebsiteGitHubApp` only. The existing main-branch identity applies settings.
4. After setup or rotation run **Actions → Configure website editor → Run workflow**
   on `main`. This copies the GitHub secret to `kv-alpakasoelde/WebsiteGitHubApp`
   for subsequent infrastructure syncs and applies the dashboard runtime settings.
   The workflow is separate from preview builds. Until configured the editor
   responds with 503.

```json
{
  "clientId": "Iv1.example",
  "installationId": 123,
  "privateKey": "-----BEGIN RSA PRIVATE KEY-----\n...\n-----END RSA PRIVATE KEY-----",
  "bot": {"name": "APP-SLUG[bot]", "email": "123+APP-SLUG[bot]@users.noreply.github.com"}
}
```

```json
{
  "SWA-ID-1": {"name": "Person A", "email": "456+account-a@users.noreply.github.com"},
  "SWA-ID-2": {"name": "Person B", "email": "789+account-b@users.noreply.github.com"}
}
```

Saving appends a private revision to `websiteentwuerfe`; JPEGs stay in
`website-entwuerfe` for restores. Publishing commits the saved version and any
new photos together. The publisher is the author, the bot is the committer and
other draft editors since the last publication get `Co-authored-by` trailers.
The history links to the commit. Refresh the overview for the website workflow
result. If an upload to Git is interrupted, reload before retrying: the API
checks the commit against `main` and reserves the version for two minutes.
