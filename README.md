# Qatu_Backend

A modular REST API built on .NET implementing the Layered Architecture (N-Tier Architecture) pattern.
This design ensures separation of concerns, high maintainability, decoupling from the database, and seamless unit testing.

## Project structure

```
qatu_bakend/
├── qatu_Backend/                  # API project (entry point)
│   ├── Api/                       # Controllers and startup (Program.cs)
│   ├── Bussiness/                 # Services, DTOs and business rules
│   ├── DataAccess/                # DbContext, repositories, migrations, seeding
│   ├── Domain/                    # Entities, enums and repository interfaces
│   └── appsettings*.json          # Environment configuration
├── qatu_Backend.UnitTests/        # xUnit test project
├── postman/                       # Postman collection for the endpoints
├── Dockerfile                     # Backend and EF Core migration image targets
├── .dockerignore                  # Files excluded from the Docker build context
├── compose.yaml                   # Backend, migrations and PostgreSQL orchestration
├── .env.example                   # Docker Compose configuration template
├── qatu_Backend.slnx              # Solution with both projects
└── .gitlab-ci.yml                 # Pipeline (build and test stages)
```

## Dependency Rules

To preserve dependency inversion and avoid tight coupling:

* **Domain:** has zero dependencies on other projects or external libraries.
* **DataAccess:** references `Domain` to implement repositories and map entities.
* **Bussiness:** references `Domain` to access entities and repository interfaces.
* **Api:** references `Bussiness` (for application services) and `DataAccess` (strictly to register dependency injection bindings in `Program.cs`).

## Request Lifecycle

```
[ HTTP Client ]
       │
       ▼ (1) Sends JSON / DTO
[ Controllers (Api) ]
       │
       ▼ (2) Invokes use case
[ Services (Bussiness) ] ◄── Business rules, validation, DTO ↔ Entity mapping
       │
       ▼ (3) Invokes persistence operations
[ Repositories (DataAccess) ]
       │
       ▼ (4) SQL Queries / ORM execution
[ Database ]
```

## Prerequisites

Ensure you have the following tools installed on your development machine:

* [.NET SDK](https://dotnet.microsoft.com/download) 10.0 or later.
* PostgreSQL 17, or Docker with Docker Compose (recommended for local development).
* [Docker Engine](https://docs.docker.com/engine/install/) (only needed to build or run the container images, see [Docker](#docker)).
* [Visual Studio 2022](https://visualstudio.microsoft.com/) / [Visual Studio Code](https://code.visualstudio.com/) / [JetBrains Rider](https://www.jetbrains.com/rider/).
* [Git](https://git-scm.com/).

To check your .NET installation, run:

```bash
dotnet --version   # must print 10.x
```

## Getting Started & Setup

### Clone the repository

```bash
git clone git@gitlab.com:jala-university1/cohort-5/ES.CSSD-245.GA.T2.26.M2/SB/capstone/group-b/qatu_bakend.git
cd qatu_bakend
```

or

```bash
git clone https://gitlab.com/jala-university1/cohort-5/ES.CSSD-245.GA.T2.26.M2/SB/capstone/group-b/qatu_bakend.git
cd qatu_bakend
```

### Database setup

For the full Spanish step-by-step team guide (Wiki), see [`docs/supabase-and-postgres-guide.md`](docs/supabase-and-postgres-guide.md).

#### Option 1 — Supabase (Recommended team shared database)

We use **Supabase** as the shared PostgreSQL database for the team so that Frontend, Backend, and QA work with the same data and Supabase Auth users.

Configure your local `.NET User Secrets` once (never commit real passwords to `appsettings*.json`):

```bash
cd qatu_Backend
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=aws-1-sa-east-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.rcjretsknidikqqwmjai;Password=<YOUR_SUPABASE_PASSWORD>;SSL Mode=Require;Trust Server Certificate=true"
```

Verify your active user secrets:

```bash
dotnet user-secrets list
```

Apply pending EF Core migrations manually if needed (or simply run the API with `dotnet run`, which runs `MigrateAsync()` automatically in `Development`):

```bash
dotnet ef database update
```

---

#### Option 2 — Local environment with Docker Compose

The repository includes `compose.yaml` to run the backend with PostgreSQL in an
isolated local environment. Copy the configuration template and replace its
placeholder values before starting the services:

```bash
cp .env.example .env
docker compose -f compose.yaml up --build
```

The Compose workflow waits for PostgreSQL to become healthy, applies pending EF
Core migrations in a temporary `migrations` service, and starts the backend only
after the migration command succeeds. PostgreSQL remains private to the Docker
network and does not require a host port.

To confirm the service states:

```bash
docker compose -f compose.yaml ps -a
```

For the complete configuration and troubleshooting guide, see
[Docker Compose environment](#docker-compose-environment).

### Run the API

Restore the dependencies:

```bash
dotnet restore
```

**Option A — Visual Studio / Rider**

1. Open the solution file `qatu_Backend.slnx`.
2. Restore happens automatically; set `qatu_Backend` as the startup project and run it with the HTTPS button.

**Option B — VS Code / command line**

```bash
dotnet run --project qatu_Backend
```

Once it is running, the API listens on:

| Profile | URL                        |
|---------|----------------------------|
| HTTP    | `http://localhost:5217`    |
| HTTPS   | `https://localhost:7113`   |

### Verify it works

In the `Development` environment the OpenAPI document is generated and Swagger UI
is available at `https://localhost:7113/swagger`. From there you can call, for
example, `GET /api/v1/products` and check that it returns a page of products
loaded from the seed data. The full set of endpoints is also available in the
Postman collection under `postman/`.

## Docker

The backend can be packaged as a container image and run together with a
PostgreSQL database on a shared Docker network. This section covers the whole
flow: build the image, publish it to the GitLab Container Registry, and run
the containers.

> If you only want to develop locally, you do not need any of this: use
> `dotnet run` (see [Run the API](#run-the-api)).

### Install Docker Engine (Ubuntu)

Follow the official guide: <https://docs.docker.com/engine/install/ubuntu/>.
Once installed, verify that the service is active and that Docker works:

```bash
sudo systemctl status docker
sudo docker run hello-world
```

Optional: add your user to the `docker` group so you do not need `sudo`
(log out and back in afterwards):

```bash
sudo usermod -aG docker $USER
```

### Build the backend image

The root `Dockerfile` uses a **multi-stage build** and exposes separate targets
for the application and database migrations:

| Stage | Base image | Purpose |
|---|---|---|
| `source` | `mcr.microsoft.com/dotnet/sdk:10.0` | Restores dependencies and copies the source code. |
| `build` | Inherits from `source` | Compiles the API in `Release` mode. |
| `migrations` | Inherits from `source` | Installs `dotnet-ef` and applies pending migrations. |
| `final` | `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled` | Runs only the compiled backend application. |

Key points:

* **Layer caching:** the `.csproj` is copied and restored before the source code,
  so Docker reuses the restore layer when only source files change.
* **Small, clean final image:** the final stage contains only the ASP.NET runtime
  and compiled files. It does not include the SDK, source code, or `dotnet-ef`.
* **Isolated migrations:** Entity Framework tooling remains in the temporary
  migration image and is not included in the production runtime image.
* **Port:** the container listens on `8080` (`ASPNETCORE_HTTP_PORTS`), not on the
  `5217`/`7113` ports used by `dotnet run`.
* **Non-root:** the app runs with the unprivileged `$APP_UID` user.

Build commands, run from the repository root (the final `.` is the build context):

```bash
# Final image (both stages)
docker build -t qatu-backend:latest .

# Only the build stage (useful for compilation verification)
docker build --target build -t qatu-backend:build .

# Migration image used by Docker Compose
docker build --target migrations -t qatu-migrations:latest .
```

List the generated images:

```bash
docker images | grep qatu
```

### Publish the image to the GitLab Container Registry

1. Create a GitLab access token (Personal Access Token) with the `read_registry`
   and `write_registry` scopes. Tokens expire, so create a new one if the login fails.
2. Log in to the registry, using the token as the password:

   ```bash
   docker login registry.gitlab.com
   # or, to avoid typing the token interactively:
   echo "<YOUR_TOKEN>" | docker login registry.gitlab.com -u <your-gitlab-username> --password-stdin
   ```

3. Tag and push the image:

   ```bash
   docker tag qatu-backend:latest \
     registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest

   docker push \
     registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest
   ```

   You can also build and tag in a single step:

   ```bash
   docker build -t registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest .
   ```

4. Verify it in GitLab under **Deploy → Container registry**. The image shows up with its `latest` tag and digest.

> Never commit tokens or passwords to the repository.

### Docker Compose environment

The `compose.yaml` file orchestrates the complete local backend environment:

| Service | Purpose | Expected state |
|---|---|---|
| `postgres-db` | PostgreSQL 17 database with persistent storage. | Running and healthy |
| `migrations` | Applies pending Entity Framework Core migrations. | Exited with code `0` |
| `backend` | Runs the Qatu ASP.NET Core API. | Running |

The startup order is enforced through health and completion conditions:

1. `postgres-db` starts and passes `pg_isready`.
2. `migrations` executes `dotnet ef database update`.
3. `backend` starts only after migrations complete successfully.

#### 1. Configure the environment

Create a local `.env` file from the committed template:

```bash
cp .env.example .env
```

Replace the placeholder values in `.env`:

```env
COMPOSE_PROJECT_NAME=qatu
DOCKER_NETWORK_NAME=back-end

APP_PORT=5217
ASPNETCORE_ENVIRONMENT=Development

POSTGRES_DB=qatu_curitas_db
POSTGRES_USER=qatu_user
POSTGRES_PASSWORD=replace-with-a-local-password

SUPABASE_URL=https://your-project.supabase.co
SUPABASE_AUDIENCE=authenticated
SUPABASE_JWT_SECRET=

CORS_ALLOWED_ORIGIN=http://localhost:5173
```

The real `.env` file is ignored by Git. Do not commit passwords, access tokens,
or private authentication settings.

#### 2. Build and start the services

```bash
docker compose -f compose.yaml up --build
```

To run the environment in the background:

```bash
docker compose -f compose.yaml up --build -d
```

The API is exposed at <http://localhost:5217>. PostgreSQL is not published to
the host; the backend and migration service access it internally through
`postgres-db:5432`.

#### 3. Verify the services

```bash
docker compose -f compose.yaml ps -a
docker compose -f compose.yaml logs migrations
docker compose -f compose.yaml logs backend
```

The `migrations` service is a one-time task. An `Exited (0)` state means the
migrations were applied successfully; it is not an application failure.

#### Network and data persistence

All services belong to the user-defined bridge network `back-end`. Docker's
internal DNS allows the containers to communicate by service name without fixed
IP addresses.

```bash
docker network inspect back-end
```

PostgreSQL stores its files in the named volume `qatu_postgres_data`, mounted at
`/var/lib/postgresql/data`. Recreating containers therefore does not remove the
database.

```bash
docker volume inspect qatu_postgres_data
```

#### Stop the environment

Stop and remove containers while preserving PostgreSQL data:

```bash
docker compose -f compose.yaml down
```

Remove containers and the persistent database volume:

```bash
docker compose -f compose.yaml down -v
```

> `down -v` permanently removes the local PostgreSQL data stored in the volume.

### Useful Docker commands

```bash
docker compose -f compose.yaml logs -f backend
docker compose -f compose.yaml logs -f migrations
docker compose -f compose.yaml restart backend
docker compose -f compose.yaml config
```

### Troubleshooting

| Symptom | Likely cause / fix |
|---|---|
| Backend does not start | Check whether `migrations` completed successfully with `docker compose -f compose.yaml logs migrations`. |
| `Auth:SupabaseUrl or Auth:Issuer must be configured` | Set `SUPABASE_URL` in `.env`; legacy HS256 projects must also provide `SUPABASE_JWT_SECRET`. |
| `Name or service not known` for `postgres-db` | Recreate the services and verify they belong to `back-end` with `docker network inspect back-end`. |
| `migrations` shows `Exited (0)` | This is expected: it is a one-time service that finishes after applying migrations. |
| Backend port is already allocated | Change `APP_PORT` in `.env` or stop the process using that host port. |
| `docker login` or `docker push` returns `denied` | Renew the GitLab token with `read_registry` and `write_registry`, then log in again. |

## Configuration

Everything environment-specific lives in the appsettings files:

* `ConnectionStrings:DefaultConnection` — PostgreSQL connection string.
* `Cors:AllowedOrigins` — origins allowed by the `Frontend` CORS policy.
  The default value (`http://localhost:5173`, `http://127.0.0.1:5173`) is the
  Qatu Front End dev server.
* `Logging` — log levels per namespace.

The HTTP/HTTPS ports and the `ASPNETCORE_ENVIRONMENT` variable are defined per
profile in `qatu_Backend/Properties/launchSettings.json`. Inside a container,
any of these settings can be overridden with environment variables using `__`
as the separator (for example `Cors__AllowedOrigins__0`).

### Token validation and role access

Protected endpoints validate the Supabase access token (ES256/RS256 via the
project JWKS, with an HS256 shared-secret fallback) and then resolve the caller
from the database, never from a client-supplied role.

| Setting | Purpose |
|---|---|
| `Auth:SupabaseUrl` | Supabase project URL. Derives the expected `iss` (`{url}/auth/v1`) and the JWKS endpoint (`{url}/auth/v1/.well-known/jwks.json`). `appsettings.Development.json` ships a placeholder, so local dev must set the real value (for example `dotnet user-secrets set "Auth:SupabaseUrl" "https://<project-ref>.supabase.co"`). |
| `Auth:SupabasePublishableKey` | Publishable (anon) API key used server-side by `POST /api/v1/auth/login` to call the Supabase password grant. |
| `Auth:Issuer` | Fallback expected `iss` when `Auth:SupabaseUrl` is not set. |
| `Auth:Audience` | Expected `aud` (Supabase uses `authenticated`). |
| `Auth:JwtSecret` | Optional HS256 fallback secret used only when the JWKS lookup returns no key. |

Every authorized request resolves the caller from the database: the token's
`sub` claim is matched against `Users.ExternalIdentityId`, and roles are derived
from that row (any active user is a `Buyer`; an `Approved` `SellerProfile` also
grants `Seller`; `Users.Role = Admin` grants `Admin`). Routes use
`[AuthorizeRoles(AppRole.Seller)]` / `[AuthorizeRoles(AppRole.Admin)]` and
respond with:

* `401` when the bearer token is missing or invalid.
* `403 FORBIDDEN_ROLE` when the caller lacks the required role.
* `403 ACCOUNT_SUSPENDED` when `Users.IsActive` is false or the seller profile
  is suspended (checked on every request).
* `404` when a seller addresses a product that belongs to another seller.

Errors use the `{ "error": { "code", "message", "requestId" } }` envelope. The
full role-endpoint matrix is published in the OpenAPI document (`/swagger` in
Development) and exposed per operation through `x-required-roles`.

## Simulated order payment

`POST /api/v1/orders` accepts an `items` array of product IDs and quantities,
creates a single order, and immediately simulates payment; this does **not**
charge money. Each product must appear once. All product prices are in USD;
the database migration verifies this without changing existing prices. Product
names, unit prices and currency are saved on each order item.

If stock is sufficient for every item, the response has status `paid` and all
stock is reduced. Otherwise, it has status `cancelled` and no stock is reduced.
Both outcomes return `201 Created` because an order was created. Reusing the
same `Idempotency-Key` and the same products and quantities returns the
existing order without another deduction, even if items are reordered.
The previous single-product `productId`/`quantity` payload remains supported.

Only the buyer can access their order; foreign orders return `404`. Only paid
or completed orders qualify for product comments.

Order creation, the stock update, and the final status occur in one transaction. See
[`Orders.http`](qatu_Backend/Orders.http) for example requests.

## Tests

The `qatu_Backend.UnitTests` project includes xUnit tests. Most use the EF Core
in-memory provider:

```bash
dotnet test
```

Payment concurrency tests require a **dedicated** PostgreSQL database named
`qatu_test`. They create tables and test data and are skipped unless the
connection string is supplied:

```bash
QATU_PAYMENT_TEST_CONNECTION='Host=localhost;Database=qatu_test;Username=...;Password=...' \
  dotnet test --filter FullyQualifiedName~SimulatedPaymentPostgresTests
```
