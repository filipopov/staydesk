# From Spring Boot to ASP.NET Core, through this codebase

A map for a Java/Spring engineer: each concept you know, its .NET name, and where it is used here.

| Spring / Java | ASP.NET Core / C# | In this repo |
|---|---|---|
| `@SpringBootApplication` + `main` | `Program.cs` top-level statements, `WebApplication.CreateBuilder` | `src/StayDesk.Api/Program.cs` |
| `@Configuration` / `@Bean` | `IServiceCollection` extension methods | `AddApplication()`, `AddInfrastructure()` |
| Singleton / request / prototype scope | `AddSingleton` / `AddScoped` / `AddTransient` | services and DbContext are scoped (one per HTTP request) |
| Constructor injection | Primary constructors | `ReservationService(IStayDeskDb db, TimeProvider clock, ...)` |
| `@RestController`, `@GetMapping` | `[ApiController]`, `[HttpGet]` | `Controllers/` |
| Bean Validation `@NotNull`, `@Email` | DataAnnotations `[Required]`, `[EmailAddress]` | `Contracts/Dtos.cs`; `[ApiController]` returns 400 automatically |
| `@ControllerAdvice` | `IExceptionHandler` + `AddProblemDetails()` | `Startup/ProblemDetailsExceptionHandler.cs` |
| `application.yml`, profiles | `appsettings.json`, `appsettings.{Environment}.json`, env vars (`Section__Key`) | `appsettings.Development.json` |
| `@ConfigurationProperties` | Options pattern (`IOptions<T>`) | `AssistantOptions` (read manually here) |
| Spring Data JPA / Hibernate | Entity Framework Core | `StayDeskDbContext` |
| `@Entity` annotations / `orm.xml` | Fluent `IEntityTypeConfiguration<T>` | `Persistence/Configurations/` |
| `@Version` | `IsConcurrencyToken()` / `[Timestamp]` | `RoomInventory.Version` |
| `OptimisticLockException` | `DbUpdateConcurrencyException` | `ReservationService.WithInventoryRetry` |
| JPQL / Criteria / Streams | LINQ (translated to SQL by EF) | `AvailabilityService`, `DashboardService` |
| Lazy loading | Explicit `.Include()` (lazy loading is off by default) | `ReservationService.LoadAsync` |
| Flyway / Liquibase | EF Core migrations | `dotnet ef migrations add` |
| `CompletableFuture` / reactive | `async`/`await` + `Task` | every service method |
| `Clock` | `TimeProvider` / `FakeTimeProvider` | `HotelClock.Today()` |
| Maven `pom.xml`, BOM | `.csproj` + `Directory.Packages.props` (central versions) | repo root |
| JUnit 5 / AssertJ | xUnit `[Fact]`, `[Theory]`, `Assert` | `tests/` |
| `@SpringBootTest` + MockMvc | `WebApplicationFactory<Program>` + `HttpClient` | `tests/StayDesk.Api.Tests/Infrastructure.cs` |
| Testcontainers (Java) | Testcontainers for .NET | `MySqlFixture` |
| Spring AI `ChatClient` + tools | `Microsoft.Extensions.AI` `IChatClient` + `AIFunctionFactory` | `Application/Assistant/` |

## C# features to get comfortable with

- **Nullable reference types** — `string?` is nullable, `string` is not; the compiler warns (here: fails the build).
- **Records** — immutable data types with value equality (`record`, `record struct`). DTOs and `StayDates` use them.
- **Properties** — `public int Id { get; private set; }` instead of getters/setters.
- **`async`/`await`** — never block with `.Result` or `.Wait()`; pass `CancellationToken` down.
- **LINQ** — queries run when enumerated (`ToListAsync`), not when written.
- **Pattern matching** — `switch` expressions in `ProblemDetailsExceptionHandler`, `is { } x` checks.
- **Generics are not erased** — `typeof(T)` works at runtime.
- **`using` / `await using`** — deterministic disposal, like try-with-resources.

## Talking points

1. *How do you stop overbooking?* — inventory row per room type per night, optimistic concurrency token, retry on conflict, re-check availability. Show the concurrency test.
2. *Why not a pessimistic lock?* — contention is low except for the last rooms; optimistic keeps reads cheap and avoids lock waits. `SELECT … FOR UPDATE` is the alternative if conflicts get frequent.
3. *How does the AI stay safe?* — tools call the same use cases as the API, so the model cannot break a rule; it must confirm before booking; errors come back as data; the provider is swappable (Azure OpenAI in production).
4. *How would you deploy it?* — Bicep: App Service with a managed identity, MySQL Flexible Server, Key Vault references, App Insights; migrations as a pipeline step.
5. *How would you scale it to 2,000 properties?* — add a `PropertyId` to every aggregate (multi-tenant), per-property configuration and rates, a channel-manager integration behind a port.

## Exercises to make it yours

Build these yourself (with Cursor) to learn the stack properly:

1. **Room move** — move an in-house guest to another clean room of any type; mark the old room dirty.
2. **Rate plans** — weekend pricing or a per-date rate table instead of one `BaseRate`.
3. **Night audit** — a `BackgroundService` that marks no-shows (Booked, arrival yesterday) and releases their nights.
4. **Folio** — charges per reservation (room nights, minibar), a balance, and payment at check-out.
5. **Multi-property** — add `Property` and scope every query by it.
6. **Streaming assistant** — use `GetStreamingResponseAsync` and stream tokens to the UI.
