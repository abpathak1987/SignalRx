# SignalRx

| Part | Stack |
| --- | --- |
| `backend/` | ASP.NET Core on .NET 11, EF Core 11 (Api / Application / Domain / Infrastructure) |
| `frontend/` | Angular 22 |
| Database | SQL Server 2025 |

## Run everything in Docker

```bash
cp .env.example .env      # then set MSSQL_SA_PASSWORD
docker compose --profile app up -d --build
```

Open http://localhost:4200. The API is on http://localhost:5049.

## Develop locally

Needs the .NET 11 SDK and Node 26.

```bash
docker compose up -d      # SQL Server only

cd backend
dotnet user-secrets set "ConnectionStrings:SignalRx" \
  "Server=localhost;Database=SignalRx;User Id=sa;Password=<your password>;TrustServerCertificate=True" \
  --project src/SignalRx.Api
dotnet run --project src/SignalRx.Api --launch-profile http

cd frontend               # in a second terminal
npm ci
npm start
```

`npm start` proxies `/api` and `/health` to the API, so no CORS setup is needed.
In Development the API creates the database and applies migrations at startup.

## Test

```bash
cd backend
dotnet test --filter "Category!=Integration"   # no database needed
dotnet test                                    # needs ConnectionStrings__SignalRx set

cd frontend
npm test -- --watch=false
```

## Add a migration

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> --project src/SignalRx.Infrastructure \
  --startup-project src/SignalRx.Api --output-dir Persistence/Migrations
```

## CI/CD

`.github/workflows/ci-cd.yml` checks formatting, builds and tests both projects, then builds
the Docker images. Pushes to `main` publish them to GitHub Container Registry.
There is no deploy step yet. Outside Development, migrations must be applied as part of deployment.
