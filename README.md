# StayDesk

A small hotel property management system (PMS): availability and booking, check-in and check-out,
housekeeping, a front-desk dashboard, and an AI assistant that answers from live hotel data.

**Stack:** C# / ASP.NET Core 10 · Entity Framework Core · MySQL 8 · React 19 + Vite + TypeScript ·
Microsoft.Extensions.AI · xUnit + Testcontainers · Docker · Azure (Bicep) · GitHub Actions

## What it does

| Area | Behaviour |
|---|---|
| Availability | Free rooms per room type for a date range; priced per night |
| Booking | Books a room type (not a room) and never oversells, even under concurrent requests |
| Front desk | Check-in assigns a clean, vacant room; check-out marks it dirty and releases unused nights |
| Housekeeping | Clean / dirty / out of order; taking a room out of order is refused if it would oversell |
| Dashboard | Today's occupancy, arrivals, departures (including overdue), dirty rooms |
| Assistant | Chat that calls tools (`search_availability`, `get_today_overview`, `find_reservations`, `create_reservation`) through the same use cases as the API |

## Architecture

```
web (React)  ──/api──▶  StayDesk.Api            controllers, DTOs, problem details, startup
                           │
                           ▼
                        StayDesk.Application    use cases, IStayDeskDb port, assistant + tools
                           │
                           ▼
                        StayDesk.Domain         entities and hotel rules (no dependencies)
                           ▲
                        StayDesk.Infrastructure EF Core DbContext + MySQL, migrations, LLM provider
```

Onion architecture: dependencies point inward, and the domain references nothing. Infrastructure implements
the application's `IStayDeskDb` port; the API is the composition root.

### Design decisions

- **Inventory per night with optimistic concurrency.** A booking increments one `room_inventory` row per night.
  Each row has a `Version` concurrency token, so two requests racing for the last room cannot both win:
  the second `UPDATE … WHERE Version = v` affects no row, EF Core throws, and `ReservationService` re-reads and
  retries; the availability check then fails cleanly with `409 no_availability`. The integration test
  `Concurrent_bookings_for_the_last_rooms_never_oversell` fires 10 parallel bookings at 2 rooms against real MySQL.
- **Book a room type, assign a room at check-in.** This is how hotels sell, and it keeps inventory to a count.
- **Rules live in the domain.** `Reservation` owns its state machine (Booked → CheckedIn → CheckedOut, or Cancelled);
  methods that end a stay return the nights to release.
- **Errors are RFC 9457 problem details** with a stable `code` (`409` for state conflicts, `422` for broken rules,
  `400` for invalid input, `404` for unknown ids).
- **Time is injected** (`TimeProvider`), so tests pin "today" with `FakeTimeProvider`.
- **The assistant cannot bypass a rule.** Its tools call the same services as the REST API, and a domain error is
  returned to the model as data so it can explain it. The provider is any OpenAI-compatible endpoint
  (Azure OpenAI, OpenAI, Groq, Ollama), chosen by configuration.

## Run it

Prerequisites: .NET 10 SDK, Node 24, Docker.

**Everything in Docker:**

```bash
docker compose up --build        # web on http://localhost:5173, API on http://localhost:5080
```

**For development:**

```bash
docker compose up -d mysql                       # MySQL on localhost:3307
dotnet run --project src/StayDesk.Api            # http://localhost:5080, migrates and seeds a demo hotel
cd web && npm install && npm run dev             # http://localhost:5173
```

API reference: http://localhost:5080/scalar (OpenAPI document at `/openapi/v1.json`). Health: `/health`.

**Enable the assistant** with any OpenAI-compatible key (a free Groq key works):

```bash
dotnet user-secrets set Assistant:ApiKey <key> --project src/StayDesk.Api
# optional: Assistant:Endpoint, Assistant:Model (defaults: Groq, llama-3.3-70b-versatile)
# docker compose: ASSISTANT_API_KEY=<key> docker compose up --build
```

## Tests

```bash
dotnet test StayDesk.slnx
```

Domain tests are plain unit tests. API tests host the real app with `WebApplicationFactory` against MySQL in
Testcontainers (one container per run, one database per test class). The assistant test swaps the LLM for a
scripted `IChatClient` but keeps the real function-invocation pipeline, so tool wiring is tested without a network call.

With Colima instead of Docker Desktop, point Testcontainers at its socket:

```bash
export DOCKER_HOST=unix://$HOME/.colima/default/docker.sock
export TESTCONTAINERS_DOCKER_SOCKET_OVERRIDE=/var/run/docker.sock
```

## Database migrations

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/StayDesk.Infrastructure -s src/StayDesk.Api -o Persistence/Migrations
```

Locally and in docker-compose the API applies migrations on start (`Database:Migrate`). In Azure that flag is off;
migrations would run as a pipeline step (`dotnet ef migrations bundle`).

## Azure

`infra/azure/main.bicep` describes the target deployment: App Service (Linux, .NET 10) with a managed identity,
Azure Database for MySQL Flexible Server, Key Vault for the connection string and assistant key (read through
Key Vault references, so no secret sits in app settings), and Application Insights via OpenTelemetry. It is not
deployed; the header of the file has the commands.

## Working with AI agents

`.cursor/rules/staydesk.mdc` (also referenced from `AGENTS.md`) gives coding agents the architecture, the rules
and the verification steps, so generated changes follow the same conventions.

## Known limits

Single property, one rate per room type, no payments or folios, no authentication, and room moves are not
modelled. Two simultaneous check-ins into the same room are not prevented at the database level.
