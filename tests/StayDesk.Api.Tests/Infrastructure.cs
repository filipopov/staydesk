using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using StayDesk.Domain.Rooms;
using StayDesk.Infrastructure.Persistence;
using Testcontainers.MySql;

namespace StayDesk.Api.Tests;

/// <summary>One MySQL container for the whole test run; each test class gets its own database in it.</summary>
public sealed class MySqlFixture : IAsyncLifetime
{
    private readonly MySqlContainer container = new MySqlBuilder("mysql:8.4")
        .WithUsername("root")
        .WithPassword("root")
        .Build();

    public string ConnectionStringFor(string database) =>
        $"server={container.Hostname};port={container.GetMappedPublicPort(3306)};database={database};user=root;password=root";

    public Task InitializeAsync() => container.StartAsync();

    public Task DisposeAsync() => container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class MySqlCollection : ICollectionFixture<MySqlFixture>
{
    public const string Name = "mysql";
}

/// <summary>Hosts the real app in memory against a fresh database, with the clock pinned to <see cref="Now"/>.</summary>
public sealed class StayDeskFactory(MySqlFixture mysql, Action<IServiceCollection>? configureServices = null, string? assistantKey = null)
    : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Now = new(2027, 3, 10, 9, 0, 0, TimeSpan.Zero);

    public static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly string database = "staydesk_" + Guid.NewGuid().ToString("N")[..12];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:StayDesk", mysql.ConnectionStringFor(database));
        builder.UseSetting("Database:Migrate", "true");
        builder.UseSetting("Database:Seed", "false");
        builder.UseSetting("Assistant:ApiKey", assistantKey ?? string.Empty);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
            configureServices?.Invoke(services);
        });
    }

    /// <summary>Adds a room type with the given number of clean rooms and returns its id.</summary>
    public async Task<int> AddRoomTypeAsync(string code, int rooms, int capacity = 2, decimal rate = 100m)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StayDeskDbContext>();
        var type = new RoomType(code, $"{code} room", capacity, rate);
        db.RoomTypes.Add(type);
        db.Rooms.AddRange(Enumerable.Range(1, rooms).Select(i => new Room($"{code}{i}", type)));
        await db.SaveChangesAsync();
        return type.Id;
    }

    public async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;
}
