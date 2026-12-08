# SignalRx

What is built and what is next: [docs/STATUS.md](docs/STATUS.md).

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
Log in with `demo@example.com` / `Demo-Passw0rd!`, an admin of the made-up client Northwind Pharma (created in Development only).

Accounts are by invitation. To try it, invite `lena@northwind.example` under Organizations > Users, open the link in a
private window and continue with the Northwind login; the password is `Northwind-Passw0rd!`. `nina@northwind.example` is there to try
without an invitation. http://contoso.localhost:4200 is a client without single sign-on; its admin is `admin@contoso.example` / `Demo-Passw0rd!`.

## Browse the API

Open http://localhost:5049/swagger (Development only). Most endpoints need a login: run `POST /api/auth/login` with
"Try it out" and the demo login. The browser keeps the session, so the other endpoints then work too.

## Develop locally

Needs the .NET 11 SDK and Node 26.

```bash
docker compose up -d      # SQL Server and the test identity provider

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

## Connect Indeo

Indeo, the assistant behind "Ask Indeo", uses the Claude API. Without a key the rest of the app works, and the panel says that it is not connected.

1. Create a key at https://platform.claude.com/settings/keys. API use is billed there, separately from a claude.ai subscription.
2. Put it in `.env` as `ANTHROPIC_API_KEY=...`. Never commit it.
3. Run `docker compose --profile app up -d` again.

Without Docker: `dotnet user-secrets set "Indeo:ApiKey" "<key>" --project src/SignalRx.Api` in `backend/`.

| Setting | Meaning |
| --- | --- |
| `Clients__Items__<slug>__HasIndeo` | Switches Indeo on for a client. Off by default; on for the two demo clients |
| `Indeo__ApiKey` | The key, from a secret store in production |
| `Indeo__Model` | The Claude model, `claude-opus-5-5` by default |
| `Indeo__RequestsPerDay` | Questions per client in 24 hours, 100 by default |

## Add a client

Each client has its own address: its slug in front of the domain in `Clients:BaseUrl`. Add it to the API's configuration and restart.
As environment variables, for a client with the slug `acme`:

```bash
Clients__BaseUrl=https://signalrx.example
Clients__Items__acme__Name="Acme Pharma"
Clients__Items__acme__LogoUrl=https://...              # optional, for the login page
Clients__Items__acme__IconUrl=https://...              # optional, square, for the navigation panel
Clients__Items__acme__Sso__Authority=https://login.microsoftonline.com/<tenant id>/v2.0
Clients__Items__acme__Sso__ClientId=...
Clients__Items__acme__Sso__ClientSecret=...            # keep it in a secret store
```

The client's IT team registers Signal Rx as a web application in their OpenID Connect provider (Entra ID, Okta and others), with the
return address `https://acme.signalrx.example/api/auth/sso/acme/callback`, and gives you the last three values.
Then invite the client's first admin, who invites everyone else. The command prints the link to send them:

```bash
docker compose exec api dotnet SignalRx.Api.dll invite-admin acme ana@acme.example
```

People with single sign-on need an invitation too. If the client's IT team already decides who may use Signal Rx, set
`Clients__Items__acme__Sso__AnyoneCanJoin=true` and they can join without one.
Leave out the `Sso` values for a client without single sign-on. Never change a slug later: it links the client to its workspace.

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

## Build a product with the app kit

This repository includes a Claude Code agent team that turns an idea or a reference product into specs and then a tested app:
`/kit-spec`, `/kit-approve`, `/kit-build`. See [.claude/kit/README.md](.claude/kit/README.md).
