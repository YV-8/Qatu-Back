# Qatu_Bakend

A modular REST API built on .NET implementing the Layered Architecture (N-Tier Architecture) pattern.
This design ensures separation of concerns, high maintainability, decoupling from the database, and seamless unit testing.

### Dependency Rules

To preserve dependency inversion and avoid tight coupling:

* **Domain:** Has zero dependencies on other projects or external libraries.
* **DataAccess:** References `Domain` to implement repositories and map entities.
* **Business:** References `Domain` to access entities and repository interfaces.
* **Api:** References `Business` (for application services) and `DataAccess` (strictly to register dependency injection bindings in `Program.cs`).

## Request Lifecycle

```
[ HTTP Client ]
       │
       ▼ (1) Sends JSON / DTO
[ Controllers (Api) ]
       │
       ▼ (2) Invokes use case
[ Services (Business) ] ◄── Business rules, validation, DTO ↔ Entity mapping
       │
       ▼ (3) Invokes persistence operations
[ Repositories (DataAccess) ]
       │
       ▼ (4) SQL Queries / ORM execution
[ Database ]
```

## Prerequisites

Ensure you have the following tools installed on your development machine:

* [.NET SDK](https://dotnet.microsoft.com/download) (version 10.0 or later recommended).
* PostgreSQL 17 or Docker with Docker Compose.
* [Visual Studio 2022](https://visualstudio.microsoft.com/) / [Visual Studio Code](https://code.visualstudio.com/) / [JetBrains Rider](https://www.jetbrains.com/rider/).
* [Git](https://git-scm.com/).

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

## Database Setup with Entity Framework Core

The repository includes a `docker-compose.yml` file with the PostgreSQL
development database. From the repository root, start it with:

```bash
docker compose up -d
```

The container exposes PostgreSQL using the following development values:

| Setting | Value |
|---|---|
| Host | `localhost` |
| Port | `5432` |
| Database | `qatu_curitas_db` |
| Username | `test` |
| Password | `test123` |

These values match the `DefaultConnection` configured in
`qatu_Backend/appsettings.Development.json`.

To confirm that the container is running:

```bash
docker compose ps
```

If PostgreSQL is installed locally instead, create the database and user with
the same values or replace `DefaultConnection` with your local configuration.

The EF Core packages are project dependencies and are installed by
`dotnet restore`; installing the `dotnet-ef` global CLI tool is not required
for the normal startup flow. When the API starts in the `Development`
environment, it automatically applies pending migrations and loads the seed
data. Therefore, no separate `dotnet ef database update` command is needed.

## Open the project

If you have Visual Studio: 
- Open VS.
- select the "open a project or solution" field
- Select the .slnx file—in this case, named "qatu_Backend".
- VS will install everything by default; simply run the project using the HTTPS button and verify that it is working normally.

if you have VS Code:
- Open VS. code
- Select the main project folder.
- Open the terminal:
    - Restore dependencies 
    ```bash
    dotnet restore
    ```
    - Build and run the API 
    ```bash 
    dotnet run --project qatu_Backend
    ```

- Verify that it is working correctly.
