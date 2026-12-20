# Website API

- Endpoints are `AuthorizationLevel.Anonymous` because the public site calls them; `dashboard-api` is the reverse, so keep each side as it is.
- Put each endpoint in one vertical slice under `features/<area>/` (`[Function]` class, `Command`/`Query`/`Result` records, store interface, `Handler`), with shared table entities in `shared/entities`.
- Partition keys: `pageviews` → `Pv|{yyyy-MM-dd}`; messages and push subscriptions belong to `message-worker` and `dashboard-api`.
- `features/messages/SendMessage.cs` only validates and puts the message on the queue `new-message` (base64, JSON names are a contract with `message-worker`); it must fail instead of redirecting when the queue is down, because spam check, storage, email and push all happen in the worker.
