using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Api.Data;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var basePath = Directory.GetCurrentDirectory();
        if (!File.Exists(Path.Combine(basePath, "appsettings.json")))
            basePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddUserSecrets<AppDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var options = new DbContextOptionsBuilder<AppDbContext>();
        var provider = configuration["DatabaseProvider"]
            ?? throw new InvalidOperationException("DatabaseProvider is required.");

        switch (provider.Trim().ToUpperInvariant())
        {
            case "SQLITE":
                var sqliteConnection = configuration.GetConnectionString("SQLite")
                    ?? throw new InvalidOperationException(
                        "ConnectionStrings:SQLite is required when DatabaseProvider is SQLite.");
                options.UseSqlite(sqliteConnection);
                break;
            case "POSTGRESQL":
                var postgresConnection = configuration.GetConnectionString("PostgreSQL");
                if (string.IsNullOrWhiteSpace(postgresConnection))
                    throw new InvalidOperationException(
                        "ConnectionStrings:PostgreSQL is required when DatabaseProvider is PostgreSQL.");
                options.UseNpgsql(postgresConnection);
                break;
            default:
                throw new InvalidOperationException(
                    $"Unsupported DatabaseProvider '{provider}'. Use 'SQLite' or 'PostgreSQL'.");
        }

        return new AppDbContext(options.Options);
    }
}
