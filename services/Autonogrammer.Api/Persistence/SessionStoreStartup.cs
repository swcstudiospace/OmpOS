using Autonogrammer.Api.Options;
using Autonogrammer.Sessions.Postgres;
using Autonogrammer.Sessions.Postgres.Migrations;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Autonogrammer.Api.Persistence;

/// <summary>
/// Startup for the session store. When <c>Sessions:Store</c> is <c>Postgres</c>, <see cref="StartingAsync"/> resolves the data source,
/// which throws naming <c>Sessions:Postgres:ConnectionString</c> when that key is missing. The schema is created by the migration runner, not by the
/// API: the one-shot migrate service runs it with the migration role. Only when <c>Sessions:Postgres:AutoMigrate</c> is <see langword="true"/> (development
/// and tests; default <see langword="false"/>) does this step run the same runner with the runtime connection string.
/// The host runs every service's <see cref="StartingAsync"/> before any <c>StartAsync</c>, and the web server listens only in its
/// <c>StartAsync</c>, so no request can run before the schema exists. A failure stops startup. When the store is <c>InMemory</c> it
/// creates nothing outside the Production environment. In the Production environment an <c>InMemory</c> store refuses startup, naming
/// <c>Sessions:Store</c>, because session state would be neither durable nor shared between instances, unless
/// <c>Cloud:AllowInMemoryInProduction</c> parses as <see langword="true"/>, in which case it returns without throwing and
/// <c>Program.cs</c> logs the one warning about the override.
/// </summary>
internal sealed class SessionStoreStartup : IHostedLifecycleService
{
    private const string InMemoryInProductionMessage =
        "Sessions:Store is InMemory in the Production environment, so the host refuses to start. Session state is not durable and is not shared between instances; set Sessions:Store to Postgres.";

    private readonly IServiceProvider _services;
    private readonly IOptions<SessionsOptions> _options;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    /// <summary>Initializes a new instance of the <see cref="SessionStoreStartup"/> class.</summary>
    /// <param name="services">The application service provider, used to resolve the data source only for the PostgreSQL store.</param>
    /// <param name="options">The sessions options; reading them runs their validation.</param>
    /// <param name="environment">The host environment, used to decide whether an in-memory store refuses startup.</param>
    /// <param name="configuration">The application configuration, used to read the <c>Cloud:AllowInMemoryInProduction</c> override.</param>
    public SessionStoreStartup(
        IServiceProvider services,
        IOptions<SessionsOptions> options,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        _services = services;
        _options = options;
        _environment = environment;
        _configuration = configuration;
    }

    /// <inheritdoc />
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        if (!SessionsOptions.IsPostgresStore(_options.Value.Store))
        {
            if (_environment.IsProduction())
            {
                // Cloud:AllowInMemoryInProduction=true explicitly overrides the refusal; Program.cs logs the one warning.
                if (bool.TryParse(_configuration["Cloud:AllowInMemoryInProduction"], out var allowInMemoryInProduction) && allowInMemoryInProduction)
                {
                    return;
                }

                throw new InvalidOperationException(InMemoryInProductionMessage);
            }

            return;
        }

        var dataSource = _services.GetRequiredService<NpgsqlDataSource>();
        if (_options.Value.Postgres.AutoMigrate)
        {
            var runner = new MigrationRunner(dataSource, resilience: _services.GetRequiredService<PostgresResilience>());
            await runner.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
