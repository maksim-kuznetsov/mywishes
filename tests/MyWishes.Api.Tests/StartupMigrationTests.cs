using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWishes.Api.Data;
using Testcontainers.PostgreSql;

namespace MyWishes.Api.Tests;

public class StartupMigrationTests
{
    [Fact]
    public async Task Migrations_apply_on_startup_when_enabled()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync();

        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseEnvironment("Development")
                .UseSetting("ConnectionStrings:Default", postgres.GetConnectionString())
                .UseSetting("Database:MigrateOnStartup", "true"));

        using var client = factory.CreateClient();   // старт приложения → миграции
        await client.GetAsync("/health");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotEmpty(db.Database.GetAppliedMigrations());
    }

    [Fact]
    public async Task Migrations_do_not_apply_on_startup_when_disabled()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync();

        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b
                .UseEnvironment("Development")
                .UseSetting("ConnectionStrings:Default", postgres.GetConnectionString())
                .UseSetting("Database:MigrateOnStartup", "false"));

        using var client = factory.CreateClient();   // старт приложения без миграций
        await client.GetAsync("/health");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Без флага схема не накатывается: у свежей БД нет ни одной применённой миграции.
        Assert.Empty(db.Database.GetAppliedMigrations());
    }
}
