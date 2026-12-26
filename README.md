# Kunuz Store API

The production REST API behind Kunuz, an Egyptian home goods store. It serves the public catalogue, takes orders without trusting anything the client says about price, and gives the owner an admin API for products, orders and revenue. It ships with a connected Arabic storefront and dashboard.

**Stack:** .NET 10 · ASP.NET Core controllers · EF Core 10 · SQL Server 2022 · FluentValidation · JWT + bcrypt · Serilog · Cloudinary · Telegram Bot API · xUnit + Testcontainers · Docker Compose

## Architecture

```
              ┌───────────────────────────┐
              │         Kunuz.Api         │  Controllers, auth, CORS, rate limits,
              │                           │  error envelope, composition root
              └──────┬─────────────┬──────┘
                     │             │
                     │             ▼
                     │   ┌───────────────────────┐
                     │   │ Kunuz.Infrastructure  │  EF Core, migrations, JWT, bcrypt,
                     │   │                       │  Cloudinary, Telegram
                     │   └─────────┬─────────────┘
                     ▼             ▼
              ┌───────────────────────────┐
              │     Kunuz.Application     │  Use cases, validation, catalogue cache,
              │                           │  interfaces that Infrastructure implements
              └─────────────┬─────────────┘
                            ▼
              ┌───────────────────────────┐
              │       Kunuz.Domain        │  Entities, invariants, order state machine;
              │                           │  no dependencies
              └───────────────────────────┘
```

Arrows are project references. Entities have private setters and enforce their own rules. Services query EF Core through `IKunuzDbContext`; there is no repository layer or mediator, because neither would remove any complexity here.

Production startup is ordered, so the API never runs against an outdated schema:

```
sqlserver ──(healthy)──▶ migrator ──(exit 0)──▶ api
                         EF Core bundle         non-root, read-only file system
```

## Engineering decisions

### Orders

| Problem | Decision |
|---|---|
| A client can send any price | `POST /orders` accepts only product IDs, quantities and variant choices. `OrderItem.FromProduct` is the only way to build a line, so names, prices and totals always come from the database. |
| Editing a product would rewrite past orders | Each `order_items` row stores its own copy of the name, price and variant. An order and its lines commit in one transaction. |
| Concurrent orders can collide on a readable ID | The primary key comes from a SQL Server `SEQUENCE` and is shown as `KZ-1001`. Rollbacks can leave gaps, never duplicates. |
| Double-clicks and lost responses create duplicate orders | `Idempotency-Key` is backed by a filtered unique index. A repeat returns the original order. When identical requests race, the losers catch the index violation and return the winner's order. |
| A reused key could expose or drop an order | If the phone number or cart differs from the original, the API returns `409 IDEMPOTENCY_KEY_REUSED`. |
| Two admins change one order at the same time | Transitions go through a state machine in the entity, and `RowVersion` turns the second write into a `409`. |

Statuses move `new → confirmed → preparing → shipped → delivered`. An order can be `cancelled` at any point before delivery.

### Catalogue

| Problem | Decision |
|---|---|
| Deleting products loses data | Products are soft-deleted behind a global query filter. |
| Soft-deleted products would block deleting their category | `CategoryId` is nullable, and is cleared on deleted products in the same transaction. A `CHECK` constraint still requires it on every live product. |
| Category edits can orphan data or create loops | Deleting a category that has live products or subcategories returns `409`. Moving one under itself or a descendant returns `400 CATEGORY_CYCLE`. |
| Clearing a cache is not enough: a slow read can put old data back | `IMemoryCache` entries are versioned, so a result that began loading before a change is never served after it. `KunuzDbContext` invalidates on every category or product save, so no caller can forget to. |
| Client-chosen query strings could fill the cache | It is capped at 500 entries with a 5-minute lifetime. Searches are not cached, and orders never read from it. |

### Security

| Problem | Decision |
|---|---|
| Login responses can reveal which usernames exist | Unknown users and wrong passwords get the same `401`. An unknown user is still checked against a dummy bcrypt hash, so both cases do the same work. |
| Brute force and order spam | Per-client limits: 10 logins per 15 minutes and 5 orders per minute. IPv6 clients are grouped by `/64`. |
| `X-Forwarded-For` can be forged to escape those limits | The header is ignored unless it comes from a configured proxy or network. "Trust everyone" ranges are refused. |
| A renamed script can pose as an image | Magic bytes, file extension and declared MIME type must all agree. Only JPEG, PNG and WebP up to 5 MB are forwarded to Cloudinary. |
| Unsafe configuration goes unnoticed | Startup fails if `JWT_SECRET` is under 32 bytes, or if `ALLOWED_ORIGIN` is missing outside Development. Wildcard origins are always refused. |

### Notifications

| Problem | Decision |
|---|---|
| A slow Telegram would slow down checkout | Orders are written to a bounded `Channel<T>` and sent by a `BackgroundService` with a 5-second timeout. If the queue is full, the alert is dropped and logged; the order is unaffected. |
| Retries would announce an order twice | Only newly created orders are queued, never idempotent replays. |
| Telegram puts the bot token in the URL | The notifier avoids `IHttpClientFactory`, whose default logging records request URLs. |

### Known limits

- **Single instance.** Rate limits, the cache and queued alerts are held in memory.
- **Alerts are best effort.** A failed alert is logged but not retried.
- **One price per product.** Variants do not have their own prices.

## API

All routes are under `/api/v1`.

### Public

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/categories` | List categories |
| `GET` | `/products` | List products: `categoryId`, `search`, `featured`, `page`, `limit` (max 50) |
| `GET` | `/products/:id` | Get a product |
| `POST` | `/orders` | Place an order; optional `Idempotency-Key` header |
| `GET` | `/health` | `200`, or `503` when the database is unreachable |

### Admin

All routes except login require `Authorization: Bearer <token>`. Tokens last 2 hours.

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/admin/login` | Get a token |
| `POST` | `/admin/categories` | Create a category |
| `PATCH` | `/admin/categories/:id` | Edit or move a category |
| `DELETE` | `/admin/categories/:id` | Delete a category |
| `POST` | `/admin/products` | Create a product |
| `PATCH` | `/admin/products/:id` | Edit a product |
| `DELETE` | `/admin/products/:id` | Soft-delete a product |
| `POST` | `/admin/uploads` | Upload an image (multipart field `file`) |
| `GET` | `/admin/orders` | List orders: `status`, `from`, `to`, `page`, `limit` |
| `GET` | `/admin/orders/:id` | Get an order, e.g. `KZ-1001` |
| `PATCH` | `/admin/orders/:id/status` | Change an order's status |
| `GET` | `/admin/stats` | Counts, and revenue excluding cancelled orders |

### Response envelope

```json
{ "success": true, "data": { "status": "healthy" } }
```

```json
{ "success": false, "error": { "code": "OUT_OF_STOCK", "message": "..." } }
```

- Paged lists return `{ data, total, page, pageSize }` inside `data`.
- `PATCH` distinguishes an omitted field, which is left unchanged, from an explicit `null`, which clears `oldPrice` or `parentCategoryId`.
- Date-only `from` and `to` values cover whole UTC days. Full ISO 8601 timestamps with an offset are also accepted.

## Testing

179 test cases, in two groups:

| Group | Cases | Covers |
|---|---|---|
| Fast, no database | 127 | Domain rules (37), application logic (33), HTTP pipeline: auth, CORS, proxies, limits, uploads (50), Telegram notifier (7) |
| Integration, SQL Server 2022 | 52 | Real migrations, constraints, concurrency, idempotency races, cache invalidation, every endpoint group |

Integration tests run the real API against a temporary `Testcontainers.MsSql` container. There is no in-memory database provider. Cloudinary and Telegram are replaced with fakes.

```bash
# Fast tests only
dotnet test tests/Kunuz.Tests --filter "FullyQualifiedName!~Integration"

# Everything; needs Docker with about 2 GB of free memory
dotnet test tests/Kunuz.Tests
```

## Quick start

### Local development

Requires the .NET 10 SDK and a SQL Server instance.

```bash
dotnet tool restore

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection string>" --project src/Kunuz.Api
dotnet user-secrets set "JWT_SECRET" "<at least 32 random bytes>" --project src/Kunuz.Api
dotnet user-secrets set "ADMIN_USERNAME" "<username>" --project src/Kunuz.Api
dotnet user-secrets set "ADMIN_PASSWORD" "<at least 12 characters>" --project src/Kunuz.Api

dotnet ef database update -p src/Kunuz.Infrastructure -s src/Kunuz.Api
dotnet run --project src/Kunuz.Api --launch-profile http
```

The API listens on `http://localhost:5113`. Interactive documentation is at `/scalar`, in Development only.

### Production

```bash
cp .env.example .env     # then fill in the required values
docker compose up -d --build
docker compose ps
```

Run the same `up` command to deploy an update. If the API does not start, check `docker compose logs migrator api`.

The API is published on `127.0.0.1:8080` for a reverse proxy to serve over HTTPS. The proxy must send `X-Forwarded-For` and `X-Forwarded-Proto`, and allow 6 MB request bodies for uploads. For Nginx on the Docker host, set `Proxy__KnownProxies=172.28.0.1`. **Without a trusted proxy setting, all customers share one rate limit.**

Back up the database and copy the file off the server:

```bash
docker compose exec sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -C -b -U sa -P "$MSSQL_SA_PASSWORD" -Q "BACKUP DATABASE [Kunuz] TO DISK = '"'/var/opt/mssql/data/kunuz.bak'"' WITH INIT"'
docker compose cp sqlserver:/var/opt/mssql/data/kunuz.bak ./kunuz.bak
```

`docker compose down -v` deletes the database volume.

### Environment variables

[`.env.example`](.env.example) documents the format of each value.

| Variable | Required | Purpose |
|---|---|---|
| `MSSQL_SA_PASSWORD` | Yes | SQL Server password; Compose builds the connection string from it |
| `JWT_SECRET` | Yes | Token signing key, at least 32 bytes |
| `ALLOWED_ORIGIN` | Yes | Exact storefront origins, comma-separated |
| `ADMIN_USERNAME`, `ADMIN_PASSWORD` | First run | Creates the first admin; never changes an existing one |
| `Proxy__KnownProxies`, `Proxy__KnownNetworks` | Behind a proxy | Trusted proxy addresses and CIDR ranges |
| `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET` | Optional | Image uploads; without them, uploads return `503` |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | Optional | New-order alerts; without them, none are sent |
| `MSSQL_PID` | Optional | SQL Server edition (`Express`) |
| `DB_NAME` | Optional | Database name (`Kunuz`) |
| `API_BIND`, `API_PORT` | Optional | Published address (`127.0.0.1`, `8080`) |

Outside Docker, set `ConnectionStrings__DefaultConnection` instead of `MSSQL_SA_PASSWORD`.

## Frontend

[`frontend/kunuz-store.jsx`](frontend/kunuz-store.jsx) is the Arabic storefront and admin dashboard as a single React component, connected to this API. It reuses one idempotency key per checkout, filters orders by Cairo calendar days and maps every API error code to an Arabic message. See the [integration guide](frontend/README.md) for setup.
