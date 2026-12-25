# Jobs

- A Function App with queue triggers, not part of a Static Web App, because managed SWA functions only run HTTP triggers; it deploys through `build-and-deploy-jobs.yml` and takes its settings from `sync-swappsettings.sh`.
- Put each trigger in one vertical slice under `features/<area>/` (`[Function]` class, record, store interface, `Handler`), with shared table entities in `shared/entities`.
- The queue names in `shared/QueueNames.cs` and the JSON names of `NewMessage` and `TestPushRequest` are contracts with `website-api` and `dashboard-api`, which keep their own copy; `infrastructure/main.bicepparam` declares the queues, and `host.json` pins base64 messages.
- Delivery is at least once: the message id is the table RowKey, the classification is made once, and `PushSent`/`EmailSent` keep a retry from repeating a channel; an unreadable queue message throws so that it ends in the `-poison` queue, where `alert-poison-message` raises push, email and a log error.
- `IMessageClassifier` (Microsoft-Decision-1.1, spam, Anliegen, Dringend in one request) fails open by design: missing config, HTTP error or unreadable answer gives legit without labels; `IsSpam` rows are neither pushed nor emailed, `SpamUnsicher` rows are delivered marked.
- Push goes before the email and neither blocks the other; a device that rejects the push or a failing email makes the handler throw afterwards so that the queue retries, while missing VAPID or email settings are skipped without a retry.
- Push is `WebPushProtocol.cs` (RFC 8291 aes128gcm, RFC 8292 vapid) without a package, because Apple rejects the `aesgcm` encoding that the `WebPush` package sends; change it only against the RFC test vector in the tests.
- Push needs `VapidPublicKey`, `VapidPrivateKey` and `VapidSubject` together from the GitHub environment `production` (`infrastructure/scripts/generate-vapid-keys.sh`); a 404/410 from the push service removes the subscription.
