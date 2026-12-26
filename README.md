# Kunuz

Kunuz is an online store for home goods in Egypt: customers browse the catalogue and place orders, and the owner manages products and orders from a dashboard.

This repository contains the production API and the connected frontend. The API is built with .NET 10, ASP.NET Core controllers, EF Core 10 and SQL Server 2022.

**Contents:** [Architecture](#architecture) · [Engineering guarantees](#engineering-guarantees) · [API](#api) · [Local development](#local-development) · [Production with Docker](#production-with-docker) · [Frontend](#frontend)

## Architecture

The code follows a pragmatic Clean Architecture. Business rules live in the entities, and dependencies point inwards. Services use the `DbContext` through a small interface; there is no repository layer or mediator.

```
├─ src/
│  ├─ Kunuz.Domain/            Entities and business rules; no dependencies
│  │  ├─ Entities/             Product, Category, Order, OrderItem, AdminUser
│  │  └─ Common/               Order number and status parsing
│  ├─ Kunuz.Application/       Use cases
│  │  ├─ Catalog/              Public catalogue and its cache
│  │  ├─ Orders/               Order placement and validation
│  │  ├─ Admin/                Catalogue, order and stats management
│  │  └─ Uploads/              Image validation
│  ├─ Kunuz.Infrastructure/    Everything external
│  │  ├─ Persistence/          DbContext, configurations, migrations
│  │  ├─ Auth/                 JWT, bcrypt, first-admin seeding
│  │  ├─ Storage/              Cloudinary
│  │  └─ Notifications/        Telegram
│  └─ Kunuz.Api/               Controllers, rate limits, CORS, headers, error responses
├─ tests/Kunuz.Tests/          Fast tests, and integration tests on a real SQL Server
├─ frontend/                   Storefront and dashboard, with an integration guide
├─ Dockerfile
└─ docker-compose.yml
```

## Engineering guarantees

### Orders

- **Server-side pricing.** An order request carries only product IDs, quantities and variant choices. Names, prices, variant labels and the total come from the database; anything else the client sends is ignored.
- **Snapshots.** Each order line keeps its own copy of the name and price, so later catalogue changes never alter past orders. The order and its lines are saved in one transaction.
- **Collision-free order numbers.** `KZ-1001`, `KZ-1002`, … come from a SQL Server `SEQUENCE`. Numbers are unique under concurrency; gaps are possible.
- **Safe retries.** Repeating an `Idempotency-Key` returns the original order with `200`. If identical requests race, a unique index lets one win and the others return its order. Reusing a key with a different phone number or cart returns `409 IDEMPOTENCY_KEY_REUSED`.
- **Controlled statuses.** `new → confirmed → preparing → shipped → delivered`, with `cancelled` possible until delivery. If two admins change the same order at once, the second gets `409`.

### Catalogue

- **Soft delete.** Deleted products disappear from the store but stay in the database.
- **Category guards.** A category with live products or subcategories cannot be deleted (`409`), and a category cannot be moved under itself or its own descendants.
- **Race-safe caching.** Category and product lists are cached in `IMemoryCache` for up to 5 minutes. Every category or product save invalidates the cache, and entries are versioned so a slow, overlapping read cannot restore old data. Orders never read from the cache.

### Security

- **Admin login.** Passwords are hashed with bcrypt and tokens last 2 hours. Unknown usernames and wrong passwords give identical responses and do the same hashing work, so neither reveals which usernames exist.
- **Safe startup.** The API refuses to start with a missing or short `JWT_SECRET`, or, outside Development, a missing `ALLOWED_ORIGIN`. Wildcard origins are never accepted.
- **Validated uploads.** An image's content (magic bytes), file extension and declared type must all agree. Only JPEG, PNG and WebP up to 5 MB reach Cloudinary.
- **Rate limits per real client.** `X-Forwarded-For` is honoured only when it comes from a configured proxy, so clients cannot forge an address to escape a limit.

### Resilience

- **Alerts never delay orders.** New orders go into a bounded in-memory `Channel`, and a background service sends them to Telegram. If Telegram is slow or down, the failure is logged and the order is unaffected. Failed alerts are not retried.
- **Optional services stay optional.** Without Cloudinary, uploads return `503`; without Telegram, no alerts are sent. Everything else works.

## API

All routes are under `/api/v1`.

### Public storefront

| Method | Route | Description |
|---|---|---|
| `GET` | `/categories` | All categories |
| `GET` | `/products` | Filter with `categoryId`, `search`, `featured`; page with `page`, `limit` (max 50) |
| `GET` | `/products/:id` | One product |
| `POST` | `/orders` | Place an order. Optional `Idempotency-Key` header. 5 requests per minute per client |
| `GET` | `/health` | `200`, or `503` if the database is unreachable |

### Admin

Every route except login needs `Authorization: Bearer <token>`.

| Method | Route | Description |
|---|---|---|
| `POST` | `/admin/login` | Returns a token. 10 attempts per 15 minutes per client |
| `POST` | `/admin/categories` | Create a category |
| `PATCH`, `DELETE` | `/admin/categories/:id` | Edit or delete a category |
| `POST` | `/admin/products` | Create a product |
| `PATCH`, `DELETE` | `/admin/products/:id` | Edit or soft-delete a product |
| `POST` | `/admin/uploads` | Upload an image as multipart field `file`; returns its URL |
| `GET` | `/admin/orders` | Filter with `status`, `from`, `to`; page with `page`, `limit` |
| `GET` | `/admin/orders/:id` | One order, e.g. `KZ-1001` |
| `PATCH` | `/admin/orders/:id/status` | Change an order's status |
| `GET` | `/admin/stats` | Product and order counts, and revenue without cancelled orders |

### Conventions

```json
{ "success": true, "data": {} }
{ "success": false, "error": { "code": "NOT_FOUND", "message": "..." } }
```

- Paged lists put `{ data, total, page, pageSize }` inside `data`.
- In `PATCH` requests, an omitted field keeps its value. `null` clears `oldPrice` or `parentCategoryId`.
- A date-only `from` or `to` means a whole UTC day. For Cairo days, send full timestamps such as `2026-12-25T00:00:00+02:00`, URL-encoded.

## Local development

### Prerequisites

- .NET 10 SDK
- SQL Server 2022
- Docker, for the integration tests

### Configure

Secrets live in .NET User Secrets, never in the repository.

```powershell
$p = "src/Kunuz.Api"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection string>" --project $p
dotnet user-secrets set "JWT_SECRET" "<at least 32 random bytes>" --project $p
dotnet user-secrets set "ADMIN_USERNAME" "<username>" --project $p
dotnet user-secrets set "ADMIN_PASSWORD" "<at least 12 characters>" --project $p
```

The `CLOUDINARY_*` and `TELEGRAM_*` values in the [configuration table](#configuration) are optional and are set the same way.

### Create the database and run

```powershell
dotnet tool restore
dotnet ef database update -p src/Kunuz.Infrastructure -s src/Kunuz.Api
dotnet run --project src/Kunuz.Api --launch-profile http
```

The API runs at `http://localhost:5113`, with interactive documentation at `/scalar` (Development only).

To add a migration after changing the model:

```powershell
dotnet ef migrations add <Name> -p src/Kunuz.Infrastructure -s src/Kunuz.Api -o Persistence/Migrations
```

### Test

```powershell
# Fast tests: no database or Docker
dotnet test tests/Kunuz.Tests --filter "FullyQualifiedName!~Integration"

# Everything: Testcontainers starts a temporary SQL Server 2022 (about 2 GB of memory)
dotnet test tests/Kunuz.Tests
```

## Production with Docker

```bash
cp .env.example .env     # then fill it in
docker compose up -d --build
docker compose ps
```

### Startup order

1. **`sqlserver`** starts and must pass its health check. It is not reachable from outside Docker.
2. **`migrator`** applies pending migrations and exits.
3. **`api`** starts only if the migrator succeeded. It runs as a non-root user on a read-only file system.

If the API does not start, run `docker compose logs migrator api`. To deploy an update, pull the new code and run `docker compose up -d --build` again.

### Configuration

Copy [`.env.example`](.env.example), which explains each value in detail.

| Variable | Required | Purpose |
|---|---|---|
| `MSSQL_SA_PASSWORD` | Yes | SQL Server password |
| `JWT_SECRET` | Yes | Signs admin tokens; at least 32 bytes |
| `ALLOWED_ORIGIN` | Yes | Exact storefront origins, comma-separated |
| `ADMIN_USERNAME`, `ADMIN_PASSWORD` | First run | Creates the first admin. Never changes an existing one |
| `Proxy__KnownProxies`, `Proxy__KnownNetworks` | Behind a proxy | Proxies whose forwarded addresses are trusted |
| `CLOUDINARY_CLOUD_NAME`, `CLOUDINARY_API_KEY`, `CLOUDINARY_API_SECRET` | No | Image uploads |
| `TELEGRAM_BOT_TOKEN`, `TELEGRAM_CHAT_ID` | No | New-order alerts |
| `MSSQL_PID` | No | SQL Server edition; default `Express` |
| `DB_NAME` | No | Database name; default `Kunuz` |
| `API_BIND`, `API_PORT` | No | Published address; default `127.0.0.1:8080` |

To host the API without Docker, set `ConnectionStrings__DefaultConnection` as well.

### Reverse proxy

The API listens on `127.0.0.1:8080` and expects a proxy to provide HTTPS. For Nginx on the same machine:

```nginx
location /api/ {
    proxy_pass http://127.0.0.1:8080;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
    client_max_body_size 6m;
}
```

Then tell the API to trust it:

| Setup | Setting |
|---|---|
| Nginx on the Docker host | `Proxy__KnownProxies=172.28.0.1` |
| Cloudflare in front of Nginx | Also `Proxy__KnownNetworks=<Cloudflare's published IP ranges>` |

**Without this, all customers share one rate limit** of 5 orders per minute.

### Operations

- **Backups.** All data is in the `sqlserver-data` volume, and `docker compose down -v` deletes it. This creates a backup and copies it out; store it on another machine:

  ```bash
  docker compose exec sqlserver bash -c '/opt/mssql-tools18/bin/sqlcmd -C -b -U sa -P "$MSSQL_SA_PASSWORD" -Q "BACKUP DATABASE [Kunuz] TO DISK = '"'/var/opt/mssql/data/kunuz.bak'"' WITH INIT"'
  docker compose cp sqlserver:/var/opt/mssql/data/kunuz.bak ./kunuz.bak
  ```

- **One instance only.** Rate limits, the cache and queued alerts are held in memory, so run a single copy of the API.
- **Database account.** Compose connects as `sa` for simplicity. For stricter isolation, create a limited SQL login for the API.

## Frontend

[`frontend/kunuz-store.jsx`](frontend/kunuz-store.jsx) contains the storefront and the admin dashboard, already connected to this API. The [integration guide](frontend/README.md) covers setup, the API address and what to change before launch.
