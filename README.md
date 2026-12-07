# TourPlanner (Angular)

[![Tests and Coverage](https://github.com/ANcpLua/TourPlanner-Angular/actions/workflows/coverage.yml/badge.svg?branch=main)](https://github.com/ANcpLua/TourPlanner-Angular/actions/workflows/coverage.yml)
[![codecov](https://codecov.io/gh/ANcpLua/TourPlanner-Angular/branch/main/graph/badge.svg?token=WT105R5OX4)](https://codecov.io/gh/ANcpLua/TourPlanner-Angular)

SWEN2 2026 -- Tour planning application with .NET 10 backend and Angular 21 frontend.

## Repository Layout

```
.
├── backend/    C# solution (API, BL, DAL, Contracts, XML generator, Tests) + sln + props + openapi output
├── frontend/   Angular 21 workspace (src, public, angular.json, package.json, tsconfig*)
├── deploy/     Docker, compose, nginx
└── docs/       Architecture notes, grading checklist, AI policy, UI screenshots, course spec (PDF)
```

## Routing needs an openrouteservice key

Saving a tour first resolves its route through [openrouteservice](https://openrouteservice.org),
which needs an API key (free with a HeiGIT account, https://account.heigit.org). The API calls
`https://api.heigit.org/openrouteservice` (the old `api.openrouteservice.org` answers 410 since
2026-11-24). Without a key, registering, logging in and browsing work, but saving a tour fails and
`POST /api/routes/resolve` answers 503 with a message that names the setting.

The key is the setting `AppSettings:OpenRouteServiceApiKey`, as an environment variable
`AppSettings__OpenRouteServiceApiKey`. The Docker and local steps below show where to put it.

## Quick Start (Docker)

Requires Docker or OrbStack. Compose file lives in `deploy/`. Put your openrouteservice key into
`deploy/.env` first:

```bash
cp .env.example deploy/.env
# edit deploy/.env: OPENROUTESERVICE_API_KEY=<your key>
docker compose -f deploy/compose.yaml up -d
```

The API creates the database schema itself on first start (EF Core migrations), so a fresh
database needs no manual step.

| Service  | URL                          |
|----------|------------------------------|
| Frontend | http://localhost:7226         |
| API      | http://localhost:7102         |
| pgAdmin  | http://localhost:5050         |
| Health   | http://localhost:7102/health  |

pgAdmin login: `admin@admin.com` / `admin`

To stop:

```bash
docker compose -f deploy/compose.yaml down
```

### Port conflicts

If any port is already in use, uncomment its line in `deploy/.env` (copied from `.env.example`),
change the port and run `docker compose -f deploy/compose.yaml up -d` again.

## Local Development

### Prerequisites

- Bun 1.4 (`package.json` names bun@1.4.5): it installs, builds, tests and runs the frontend, so Node is not needed.
  `ng` warns that Node 26.3.0 is unsupported; that is the Node version Bun reports, and build and tests are unaffected.
  Without Bun, Node 24 and npm 11 run the same scripts (`npm install`, then `npm start`), resolving without `bun.lock`.
- .NET SDK 10.0.301 or a later 10.0 feature band (`backend/global.json`)
- Docker or OrbStack (for PostgreSQL, and for the PostgreSQL integration tests)
- An openrouteservice API key (see above)

### Steps

1. Start the database:

```bash
docker compose -f deploy/compose.yaml up -d postgres
```

2. Start the API (from `backend/`) with your openrouteservice key. On first start it applies the
   migrations to the empty database, retrying for about 30 seconds while PostgreSQL starts:

```bash
export AppSettings__OpenRouteServiceApiKey=<your key>
cd backend && dotnet watch --project API
```

3. Install frontend dependencies, regenerate the OpenAPI client types, and start the frontend in a separate terminal (from `frontend/`):

```bash
cd frontend
bun install --frozen-lockfile
bun run generate
bun run start
```

Open http://localhost:7226.

## Build

```bash
(cd frontend && bun run generate)
(cd backend && dotnet build API/API.csproj)
(cd frontend && bun run build)
```

## Tests

**462 tests total -- 194 backend (NUnit) + 268 frontend (Vitest), all passing in CI.**

Backend (from `backend/`):

```bash
cd backend && dotnet test
```

Three backend tests (`PostgresIntegrationTests`) start PostgreSQL in Docker with Testcontainers and
run migrations, register, login and the health check against it. Without Docker they are skipped
and the other 191 still run; in CI (`CI=true`) a missing Docker fails them instead.

Frontend (from `frontend/`):

```bash
cd frontend && bun run test
```

Run the full local verification pipeline (from `frontend/`):

```bash
cd frontend && bun run verify
```

## Architecture

Same backend as the Blazor variant. The Angular frontend demonstrates that the UI layer is interchangeable when the API contract is stable.

| Layer      | Responsibility                        | Location              |
|------------|---------------------------------------|-----------------------|
| Angular    | Components, ViewModels, routing       | `frontend/src/app`    |
| API        | HTTP endpoints, transport validation  | `backend/API`         |
| BL         | Business rules, orchestration         | `backend/BL`          |
| DAL        | Persistence, external service access  | `backend/DAL`         |
| Contracts  | Shared DTOs                           | `backend/Contracts`   |

See `docs/GRADING-CHECKLIST.md` for the full spec-vs-implementation matrix and `docs/ARCHITECTURE.md` for the projects and the folder split.
