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
├── docker-compose.yml             # PostgreSQL 17 for local development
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

#### Option 2 — Local PostgreSQL (Docker fallback / offline testing)

The repository also includes a `docker-compose.yml` file with a local PostgreSQL
development database (`postgres:17-alpine`) for offline work or isolated migration tests. From the repository root, start it with:

```bash
docker compose up -d
```

The container exposes PostgreSQL using the following development values:

| Setting  | Value              |
|----------|--------------------|
| Host     | `localhost`        |
| Port     | `5432`             |
| Database | `qatu_curitas_db`  |
| Username | `test`             |
| Password | `test123`          |

These values match the fallback `DefaultConnection` configured in
`qatu_Backend/appsettings.Development.json`.

To switch from Supabase back to local Docker PostgreSQL, remove the `DefaultConnection` user secret:

```bash
cd qatu_Backend
dotnet user-secrets remove "ConnectionStrings:DefaultConnection"
```

Or run a single command against local Docker without removing your Supabase user secret:

```bash
cd qatu_Backend
ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=qatu_curitas_db;Username=test;Password=test123" dotnet ef database update
```

To confirm that the container is running:

```bash
docker compose ps
```

> **Note:** there is no manual database migration step required when starting the server. The EF Core packages are
> project dependencies installed by `dotnet restore`. When the API starts in the `Development` environment it
> automatically applies pending migrations, creates the `unaccent` extension used
> by the product search, and loads the seed data.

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

## Configuration

Everything environment-specific lives in the appsettings files:

* `ConnectionStrings:DefaultConnection` — PostgreSQL connection string.
* `Cors:AllowedOrigins` — origins allowed by the `Frontend` CORS policy.
  The default value (`http://localhost:5173`, `http://127.0.0.1:5173`) is the
  Qatu Front End dev server.
* `Logging` — log levels per namespace.

The HTTP/HTTPS ports and the `ASPNETCORE_ENVIRONMENT` variable are defined per
profile in `qatu_Backend/Properties/launchSettings.json`.

### Seller workspace access

`GET /api/v1/seller/dashboard` validates the Supabase access token (HS256) and
then resolves the caller from the database, never from a client-supplied role.

| Setting | Purpose |
|---|---|
| `Auth:Issuer` | Expected `iss` of the Supabase token. |
| `Auth:Audience` | Expected `aud` (Supabase uses `authenticated`). |
| `Auth:JwtSecret` | Project JWT secret. `appsettings.Development.json` ships a throwaway value; other environments must provide the real one through environment configuration. |

The token's `sub` claim is matched against `Users.ExternalIdentityId` and the
dashboard is only served for an `Approved` `SellerProfile`: otherwise `403`
(`SELLER_WORKSPACE_NOT_FOUND` / `SELLER_NOT_APPROVED`), with `401` for a missing
or invalid token. BE-US-04 and BE-US-08 own token validation and role policies,
so that configuration is expected to move out of `Program.cs`.

## Tests

The `qatu_Backend.UnitTests` project contains the unit tests (xUnit with the
EF Core in-memory provider, so no database is needed to run them):

```bash
dotnet test
```
