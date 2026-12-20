# Website API

- Endpoints are `AuthorizationLevel.Anonymous` because the public site calls them; `dashboard-api` is the reverse, so keep each side as it is.
- Put each endpoint in one vertical slice under `features/<area>/` (`[Function]` class, `Command`/`Query`/`Result` records, store interface, `Handler`), with shared table entities in `shared/entities`.
- Partition keys: `messages` → `ContactPartition`, `pageviews` → `Pv|{yyyy-MM-dd}`, `pushabos` → `PushPartition`.
- `features/messages/SpamClassifier.cs` classifies through `Azure.AI.OpenAI` and fails open by design: missing config or any Azure OpenAI error classifies as legit and still emails, while spam is stored with `IsSpam = true` and never emailed.
- A contact message sends a Web Push to every `pushabos` device before the email, best-effort: a push error is logged and never fails the form, and without the `Vapid*` settings it is silently off.
