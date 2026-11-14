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
├── Dockerfile                     # Multi-stage build of the backend image
├── .dockerignore                  # Files excluded from the Docker build context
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

The `Dockerfile` at the repository root uses a **multi-stage build** with two stages:

| Stage   | Base image                                | Purpose                                                    |
|---------|-------------------------------------------|------------------------------------------------------------|
| `build` | `mcr.microsoft.com/dotnet/sdk:10.0-alpine`    | Restores dependencies and compiles the API (`Release`).    |
| `final` | `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` | Runtime only. Receives just the compiled output.           |

```dockerfile
# Stage 1: build
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY qatu_Backend/qatu_Backend.csproj qatu_Backend/
RUN dotnet restore qatu_Backend/qatu_Backend.csproj

COPY qatu_Backend/ qatu_Backend/

RUN dotnet build qatu_Backend/qatu_Backend.csproj \
    --configuration Release \
    --no-restore \
    --output /app/build

# Stage 2: runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/build .
USER $APP_UID

ENTRYPOINT ["dotnet", "qatu_Backend.dll"]
```

Key points:

* **Layer caching:** the `.csproj` is copied and restored before the source code,
  so Docker reuses the restore layer when only source files change.
* **Small, clean final image:** the final stage contains only the ASP.NET runtime
  and the compiled files. It does not include the .NET SDK, the source code or any
  build tooling. The resulting image is around 160 MB.
* **Port:** the container listens on `8080` (`ASPNETCORE_HTTP_PORTS`), not on the
  `5217`/`7113` ports used by `dotnet run`.
* **Non-root:** the app runs with the unprivileged `$APP_UID` user.

Build commands, run from the repository root (the final `.` is the build context):

```bash
# Final image (both stages)
docker build -t qatu-backend:latest .

# Only the build stage (useful to check that the project compiles)
docker build --target build -t qatu-backend:build .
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

### Run the backend with Docker

The backend and its database containers must share a
**user-defined bridge network**. In this kind of network containers can reach
each other **by container name**, so no IP addresses need to be configured.

Image names used below:

| Component | Image                                                                                                              |
|-----------|--------------------------------------------------------------------------------------------------------------------|
| Back End  | `registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest`     |
| Database  | `postgres:17-alpine`                                                                                               |

#### 1. Create the network

```bash
docker network create Qatu_Network
docker network ls
```

#### 2. Pull the image

Log in first (see [Publish the image](#publish-the-image-to-the-gitlab-container-registry)) if you have not done so.

```bash
docker pull registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest
```

#### 3. Start the database

Start it directly inside the network, and **before** the backend, because the
backend applies migrations and seed data on startup:

```bash
docker run -d \
  --name Qatu_DB_Postgres \
  --network Qatu_Network \
  --restart always \
  -e POSTGRES_DB=qatu_curitas_db \
  -e POSTGRES_USER=test \
  -e POSTGRES_PASSWORD=test123 \
  -p 5432:5432 \
  postgres:17-alpine
```

> The `-p 5432:5432` mapping is only needed if you want to reach the database
> from your host (for example, with a SQL client). Containers on `Qatu_Network`
> do not need it.

#### 4. Start the backend

The backend reads its database configuration from **environment variables**
(`-e name=value`). In .NET, the `__` (double underscore) separator maps to the
`:` of the configuration keys, so `ConnectionStrings__DefaultConnection` sets
`ConnectionStrings:DefaultConnection`.

```bash
docker run -d \
  --name qatu-backend \
  --network Qatu_Network \
  -p 8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Development \
  -e "ConnectionStrings__DefaultConnection=Host=Qatu_DB_Postgres;Port=5432;Database=qatu_curitas_db;Username=test;Password=test123" \
  registry.gitlab.com/jala-university1/cohort-5/es.cssd-245.ga.t2.26.m2/sb/capstone/group-b/qatu_bakend:latest
```

| Variable                                  | Why it is needed                                                                                                                             |
|-------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------|
| `ASPNETCORE_ENVIRONMENT=Development`      | Loads `appsettings.Development.json` (auth values), enables Swagger, and applies migrations + seed data on startup.                          |
| `ConnectionStrings__DefaultConnection`    | PostgreSQL connection. The `Host` is the **database container name** (`Qatu_DB_Postgres`), not `localhost`.                                  |

> **Using Supabase instead?** The user secrets from the [database setup](#option-1--supabase-recommended-team-shared-database)
> are **not** available inside a container. Pass the Supabase connection string
> with `-e "ConnectionStrings__DefaultConnection=..."` and skip the database container.

Check that the API is up and the seed data was loaded:

```bash
docker logs qatu-backend
curl "http://localhost:8080/api/v1/products?%24top=10"
```

Swagger UI: <http://localhost:8080/swagger>

#### 5. Verify the network

```bash
docker ps
docker network inspect Qatu_Network
```

The `Containers` section must list `Qatu_DB_Postgres` and `qatu-backend`.

If a container was already created without `--network`, attach it afterwards:

```bash
docker network connect Qatu_Network Qatu_DB_Postgres
docker network connect Qatu_Network qatu-backend
```

### Useful Docker commands

```bash
docker logs -f qatu-backend              # follow backend logs
docker stop qatu-backend Qatu_DB_Postgres
docker rm   qatu-backend Qatu_DB_Postgres
docker network rm Qatu_Network
```

### Troubleshooting

| Symptom                                              | Likely cause / fix                                                                                                                  |
|------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------|
| Backend exits right after starting                   | Database not ready or wrong host. Start the DB first and check `docker logs qatu-backend`. The `Host` must be `Qatu_DB_Postgres`.   |
| `Name or service not known` for the DB host          | Containers are not on the same user-defined network. Use `--network Qatu_Network` or `docker network connect`.                      |
| Swagger / seed data missing                          | `ASPNETCORE_ENVIRONMENT=Development` was not set.                                                                                   |
| `docker login` / `docker push` fails (`denied`)      | Token expired or missing `read_registry` / `write_registry` scopes. Create a new token and log in again.                            |
| `port is already allocated`                          | Another service uses 80, 5432 or 8080 (for example the `docker-compose.yml` database). Stop it or change the left side of `-p`.     |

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

## Tests

The `qatu_Backend.UnitTests` project contains the unit tests (xUnit with the
EF Core in-memory provider, so no database is needed to run them):

```bash
dotnet test
```