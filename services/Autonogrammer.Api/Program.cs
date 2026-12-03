using Autonogrammer.Api;
using Autonogrammer.Api.Accounts;
using Autonogrammer.Api.Automations;
using Autonogrammer.Api.Cloud;
using Autonogrammer.Api.Coordination;
using Autonogrammer.Api.Cowork;
using Autonogrammer.Api.Cowork.Artifacts;
using Autonogrammer.Api.DataPlane;
using Autonogrammer.Api.Dispatch;
using Autonogrammer.Api.Dispatch.Devices;
using Autonogrammer.Api.Endpoints;
using Autonogrammer.Api.Harness;
using Autonogrammer.Api.Health;
using Autonogrammer.Api.Hosting;
using Autonogrammer.Api.Metrics;
using Autonogrammer.Api.Middleware;
using Autonogrammer.Api.OpenApi;
using Autonogrammer.Api.Options;
using Autonogrammer.Api.Persistence;
using Autonogrammer.Api.Security;
using Autonogrammer.Api.Serialization;
using Autonogrammer.Api.Services;
using Autonogrammer.Api.Services.Providers;
using Autonogrammer.Api.Services.WorkspaceSettings;
using Autonogrammer.Api.Sse;
using Autonogrammer.Api.Workflows;
using Autonogrammer.Contracts.Serialization;
using Autonogrammer.Harness.Abstractions;
using Autonogrammer.Harness.Acp;
using Autonogrammer.Parser;
using Autonogrammer.Sandbox;
using Autonogrammer.Sandbox.Abstractions;
using Autonogrammer.SessionRuns;
using Autonogrammer.Sessions;
using Autonogrammer.Workflows;
using Autonogrammer.Worktrees;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

// The migrate verb runs before the web host exists: it builds its own minimal configuration and registers no hosting, authentication or harness option.
if (MigrateCommand.IsMigrate(args))
{
    return await MigrateCommand.RunAsync(args, Console.Out, Console.Error, CancellationToken.None).ConfigureAwait(false);
}

var builder = WebApplication.CreateBuilder(args);

// Fail-fast options: every section binds with data-annotation validation on start,
// so a missing required key (notably Harness:Adapter) names itself in the startup error.
// Data-annotation validation does not recurse into nested objects, so the nested rate-limit
// section is bound and validated on its own; ApiOptions.RateLimit reads the same values.
builder.Services.AddOptions<ApiOptions>().BindConfiguration(ApiOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<ApiOptions>, ApiCorsOptionsValidator>();
builder.Services.AddOptions<ApiRateLimitOptions>().BindConfiguration($"{ApiOptions.SectionName}:RateLimit").ValidateDataAnnotations().ValidateOnStart();
// Harness:Adapter selects the harness. Outside Development the in-memory echo adapter is refused: the hosted path runs omp over RPC (default since Phase 84) or ACP (supported rollback / remote boundary).
var harnessInDevelopment = builder.Environment.IsDevelopment();
var allowInMemoryInProduction = builder.Environment.IsProduction()
    && bool.TryParse(builder.Configuration["Cloud:AllowInMemoryInProduction"], out var allowInMemory) && allowInMemory;
builder.Services.AddOptions<HarnessOptions>()
    .BindConfiguration(HarnessOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(static options => HarnessOptions.IsSupportedAdapter(options.Adapter), "Harness:Adapter must be InMemory, Acp or Rpc.")
    .Validate(options => harnessInDevelopment || allowInMemoryInProduction || !HarnessOptions.IsInMemoryAdapter(options.Adapter), "Harness:Adapter must be Acp or Rpc outside the Development environment; InMemory is a development-only adapter.")
    .Validate(static options => !HarnessOptions.IsAcpAdapter(options.Adapter) || !string.IsNullOrWhiteSpace(options.Acp.OmpPath), "Harness:Acp:OmpPath must be set when Harness:Adapter is Acp.")
    .Validate(static options => !HarnessOptions.IsRpcAdapter(options.Adapter) || !string.IsNullOrWhiteSpace(options.Rpc.OmpPath), "Harness:Rpc:OmpPath must be set when Harness:Adapter is Rpc.")
    .Validate(static options => !HarnessOptions.IsRpcAdapter(options.Adapter) || options.Acp.Approval.Kinds.Count == 0, "Harness:Acp:Approval:Kinds is configured but Harness:Adapter is Rpc: omp RPC has no observed permission-request surface (OQ-525), so RPC cannot honour configured approval kinds and stays deny-by-default. Keep approval-configured flows on Harness:Adapter=Acp, or clear Harness:Acp:Approval:Kinds to run Rpc.")
    .ValidateOnStart();
builder.Services.AddEngineIsolation(builder.Environment);
builder.Services.AddOptions<SessionsOptions>()
    .BindConfiguration(SessionsOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(static options => string.IsNullOrEmpty(options.Store) || SessionsOptions.IsSupportedStore(options.Store), "Sessions:Store must be Postgres or InMemory.")
    .Validate(static options => !SessionsOptions.IsPostgresStore(options.Store) || !string.IsNullOrWhiteSpace(options.Postgres.ConnectionString), "Sessions:Postgres:ConnectionString is required when Sessions:Store is Postgres.")
    .Validate(options => !(builder.Environment.IsProduction() && options.Postgres.AutoMigrate), "Sessions:Postgres:AutoMigrate must not be true in the Production environment; the migrate service applies the schema.")
    .ValidateOnStart();
builder.Services.AddOptions<CoordinationOptions>()
    .BindConfiguration(CoordinationOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(static options => string.IsNullOrEmpty(options.Store) || CoordinationOptions.IsSupportedStore(options.Store), "Coordination:Store must be Dragonfly or InMemory.")
    .Validate(static options => !CoordinationOptions.IsDragonflyStore(options.Store) || !string.IsNullOrWhiteSpace(options.Dragonfly.ConnectionString), "Coordination:Dragonfly:ConnectionString is required when Coordination:Store is Dragonfly.")
    .ValidateOnStart();
builder.Services.AddOptions<OtelOptions>().BindConfiguration(OtelOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<DebugOptions>().BindConfiguration(DebugOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
// Worktrees: the operator-controlled root for per-run git worktrees and the repository they come from. Unset values are allowed; a set value
// must be an absolute path, so a relative root or repository stops startup and the error names the key.
builder.Services.AddOptions<WorktreesOptions>()
    .BindConfiguration(WorktreesOptions.SectionName)
    .Validate(static options => string.IsNullOrWhiteSpace(options.Root) || Path.IsPathFullyQualified(options.Root), "Worktrees:Root must be an absolute path when set.")
    .Validate(static options => string.IsNullOrWhiteSpace(options.Repository) || Path.IsPathFullyQualified(options.Repository), "Worktrees:Repository must be an absolute path when set.")
    .ValidateOnStart();

// Authentication: OIDC bearer (OD-03) or the single-operator owner token (Api:Auth:Mode). ApiAuthOptionsValidator checks the options against the
// host environment on start. The fallback policy requires an authenticated user for every endpoint without its own policy; health and, in
// Development, OpenAPI opt out below.
builder.Services.AddApiAuthentication(builder.Environment);

// Source-generation-only JSON: API DTOs plus every contract shape.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApiJsonContext.Default);
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AutonogrammerJsonContext.Default);
});

// Session state and prompt execution (in-memory adapter; no model calls).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApiSessionStore(builder.Configuration);
builder.Services.AddApiCoordination(builder.Configuration);
builder.Services.AddDataPlane();
builder.Services.AddSingleton<SessionService>();
builder.Services.AddOmpParser();
builder.Services.AddSingleton<RunRegistry>();
// Harness:Adapter picks the factory, exhaustively: Acp runs omp over ACP stdio through OmpAcpClient, which takes its permission resolver from DI;
// Rpc runs omp over RPC stdio; InMemory is the development echo adapter. Any other value throws instead of falling through to InMemory.
builder.Services.AddSingleton<OmpAcpClient>(static services => new OmpAcpClient(services.GetService<IPermissionResolver>()));
builder.Services.AddSingleton<AcpHarnessSessionFactory>();
builder.Services.AddSingleton<OmpRpcHarnessSessionFactory>();
builder.Services.AddSingleton<InMemoryHarnessSessionFactory>();
builder.Services.AddSingleton<IHarnessSessionFactory>(static services =>
{
    var adapter = services.GetRequiredService<IOptions<HarnessOptions>>().Value.Adapter;
    if (HarnessOptions.IsAcpAdapter(adapter))
    {
        return services.GetRequiredService<AcpHarnessSessionFactory>();
    }

    if (HarnessOptions.IsRpcAdapter(adapter))
    {
        return services.GetRequiredService<OmpRpcHarnessSessionFactory>();
    }

    if (HarnessOptions.IsInMemoryAdapter(adapter))
    {
        return services.GetRequiredService<InMemoryHarnessSessionFactory>();
    }

    throw new InvalidOperationException($"Unsupported Harness:Adapter '{adapter}'. Supported values: InMemory, Acp, Rpc.");
});
builder.Services.AddSingleton<PromptRunner>();
builder.Services.AddSessionWebServices();
builder.Services.AddCloudAgentServices();
builder.Services.AddProviderServices();
builder.Services.AddWorkspaceSettingsServices();
builder.Services.AddAutomationServices();
builder.Services.AddDispatchServices(builder.Environment);
builder.Services.AddDispatchHub();
builder.Services.AddAccountsServices();
builder.Services.AddCoworkServices();
builder.Services.AddCoworkArtifactServices(builder.Configuration);
builder.Services.AddCoworkProjects(builder.Configuration);
builder.Services.AddCoworkMemory(builder.Configuration);

// The API is the composition root for session runs. Each prompt runs in this process through DirectSessionRunner, which holds
// the session's run lease from the coordination store for the whole run. The sandbox is the in-memory fake provider.
builder.Services.AddSingleton<ISandboxProvider, FakeSandboxProvider>();
builder.Services.AddSingleton<ISessionRunObserver, ApiSessionRunObserver>();
// The activities are wrapped so a hosted run (POST /sessions/{id}/runs) reports when its harness starts the prompt.
builder.Services.AddSingleton<SessionRunActivities>();
builder.Services.AddSingleton<ISessionRunActivities>(static services => new RunTrackingActivities(
    services.GetRequiredService<SessionRunActivities>(),
    services.GetRequiredService<RunRegistry>()));
builder.Services.AddSingleton<ISessionRunWorkflow, DirectSessionRunner>();
builder.Services.AddSingleton<DirectSessionRunDispatcher>();
builder.Services.AddSingleton<SessionEventStreamer>();
builder.Services.AddSingleton<SessionChangePublisher>();
builder.Services.AddSingleton<SessionSignalSubscriber>();
builder.Services.AddSingleton<IHostedService>(static services => services.GetRequiredService<SessionSignalSubscriber>());
// The reaper is always registered. Its sweep reads Coordination:Store at each sweep and does nothing unless the store is Dragonfly,
// where leases are shared between instances; see SessionRunReaper.
builder.Services.AddSingleton<SessionRunReaper>();
builder.Services.AddSingleton<IHostedService>(static services => services.GetRequiredService<SessionRunReaper>());
builder.Services.AddSingleton<ApiMetrics>();

// CORS locked to Api:Cors:Origins; empty means no cross-origin traffic. The policy is
// built from IOptions on first use (see ConfigureCorsOptions) so late configuration
// sources are honored.
builder.Services.AddCors();
builder.Services.AddSingleton<IConfigureOptions<CorsOptions>, ConfigureCorsOptions>();

// RFC 9457 bodies for unhandled exceptions (Production) and validation faults.
builder.Services.AddProblemDetails(static options =>
{
    // The exception handler writes a title-only 500 by default, which leaves no
    // stable contract for clients. Default the detail to a fixed, internals-free
    // sentence so 500s always carry status/title/detail and never leak.
    options.CustomizeProblemDetails = static context =>
    {
        if (context.ProblemDetails.Status == StatusCodes.Status500InternalServerError
            && context.ProblemDetails.Detail is null)
        {
            context.ProblemDetails.Detail = "An unexpected error occurred.";
        }
    };
});

// Each limiter policy is a keyed IRateLimiterPolicy<string>, resolved when the limiter options are built. The session policies are the
// defaults; registering a different policy under the same key substitutes the limiter for that endpoint group.
builder.Services.AddKeyedSingleton<IRateLimiterPolicy<string>, SessionRateLimiterPolicy>(SessionEndpoints.PromptsPolicy);
builder.Services.AddKeyedSingleton<IRateLimiterPolicy<string>, SessionCreationRateLimiterPolicy>(SessionEndpoints.CreationPolicy);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
builder.Services.AddOptions<RateLimiterOptions>().Configure<IServiceProvider>(static (options, services) =>
{
    options.AddPolicy(SessionEndpoints.PromptsPolicy, services.GetRequiredKeyedService<IRateLimiterPolicy<string>>(SessionEndpoints.PromptsPolicy));
    options.AddPolicy(SessionEndpoints.CreationPolicy, services.GetRequiredKeyedService<IRateLimiterPolicy<string>>(SessionEndpoints.CreationPolicy));
});

builder.Services.AddHealthChecks()
    .AddCheck("self", static _ => HealthCheckResult.Healthy("Live."), tags: ["live"])
    .AddCheck<HarnessReadinessCheck>("harness", tags: ["ready"])
    .AddCheck<SessionRepositoryCheck>("repository", tags: ["ready"]);

builder.Services.AddAutonogrammerOpenApi();

builder.Services.AddApiTelemetry(builder.Configuration, builder.Environment);

builder.AddHostingHardening();

var app = builder.Build();
// Recompute after Build: WebApplicationFactory's ConfigureAppConfiguration/UseEnvironment apply only by then,
// so the early value (kept for the ValidateOnStart closure above) can miss a Production override.
allowInMemoryInProduction = app.Environment.IsProduction()
    && bool.TryParse(app.Configuration["Cloud:AllowInMemoryInProduction"], out var allowInMemoryAfterBuild) && allowInMemoryAfterBuild;

// Cloud production guard: in Production the session repository must not resolve to the in-memory store
// (Sessions:Store drives that resolution in SessionStoreRegistration) and the harness must not be the in-memory
// echo adapter, unless Cloud:AllowInMemoryInProduction=true explicitly allows it. The check runs after Build and
// before Start, so a refused host never serves a request; SessionStoreStartup keeps its own refusal as a backstop
// for hosts that bypass this composition root.
if (app.Environment.IsProduction())
{
    var inMemorySettings = new List<string>();
    if (string.Equals(app.Configuration["Sessions:Store"], SessionsOptions.InMemoryStore, StringComparison.OrdinalIgnoreCase))
    {
        inMemorySettings.Add("Sessions:Store is InMemory (the session repository resolves to the in-memory store)");
    }

    if (HarnessOptions.IsInMemoryAdapter(app.Configuration["Harness:Adapter"]))
    {
        inMemorySettings.Add("Harness:Adapter is InMemory");
    }

    if (inMemorySettings.Count > 0)
    {
        var offenders = string.Join("; ", inMemorySettings);
        if (!allowInMemoryInProduction)
        {
            throw new InvalidOperationException(
                $"The Production host refuses to start with in-memory settings: {offenders}. " +
                "Set Sessions:Store to Postgres and Harness:Adapter to Acp or Rpc, or set Cloud:AllowInMemoryInProduction=true to allow in-memory operation in Production.");
        }

        CloudGuardLog.InMemoryAllowed(app.Logger, offenders);
    }
}

// Before the first engine process exists: the engine runs model-chosen commands as this user, so the API's own /proc entries are closed first.
ProcessHardening.ApplyIfEnabled(app.Logger, app.Configuration, app.Environment);

app.UseHostingHardening();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

// Unhandled exceptions become ProblemDetails 500s outside Development. The developer
// exception page stays Development-only (framework default); Production never leaks internals.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

// After the exception handler: the handler would otherwise take a timeout for a client that went away (499) and hide the 504 problem.
app.UseHostingRequestTimeouts();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<DataPlaneProblemMiddleware>();
app.UseCors(ConfigureCorsOptions.PolicyName);
app.UseApiAuthentication();

app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<AccountDisabledMiddleware>();
app.UseMiddleware<AccountEnrollmentMiddleware>();
app.UseMiddleware<CloudDisabledMiddleware>();
app.UseMiddleware<AutomationDisabledMiddleware>();
app.UseMiddleware<DispatchDisabledMiddleware>();
app.UseMiddleware<ArtifactsDisabledMiddleware>();
app.UseMiddleware<CoworkDisabledMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference().AllowAnonymous();
}

// OpenAPI document is anonymous in Development only; elsewhere the fallback policy requires a token.
var openApi = app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    openApi.AllowAnonymous();
}
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = static check => check.Tags.Contains("live") }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = static check => check.Tags.Contains("ready"),
    ResultStatusCodes =
    {
        [HealthStatus.Healthy] = StatusCodes.Status200OK,
        [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
        [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
    },
}).AllowAnonymous();
app.MapHostingEndpoints();
app.MapAuthConfigEndpoints();
app.MapDataPlaneEndpoints();
app.MapSessionEndpoints();
app.MapToolApprovalEndpoints();
app.MapEventStreamEndpoints();
app.MapRunEndpoints();
app.MapCatalogEndpoints();
app.MapAccountEndpoints();
app.MapCatalogEventEndpoints();
app.MapStageEndpoints();
app.MapSteeringEndpoints();
app.MapSessionConfigEndpoints();
app.MapChangeReviewEndpoints();
app.MapSourceEndpoints();
app.MapWorkspaceSettingsEndpoints();
app.MapProviderEndpoints();
app.MapCloudAgentEndpoints();
app.MapAutomationEndpoints();
app.MapDispatchEndpoints();
app.MapCoworkSessionEndpoints();
app.MapCoworkArtifactEndpoints();
app.MapCoworkProjects();
app.MapCoworkMemory();

// Start without RunAsync's dispose-on-failure: RunAsync disposes the host when startup
// validation throws, which races WebApplicationFactory's in-memory-host observation
// (DeferredHost.StartAsync resolves IHostApplicationLifetime from the same provider)
// and intermittently surfaces ObjectDisposedException instead of the keyed
// OptionsValidationException. Disposing only after a successful start keeps shutdown
// behavior identical while making startup failures deterministic.
var started = false;
try
{
    app.Start();
    started = true;
    await app.WaitForShutdownAsync().ConfigureAwait(false);
}
finally
{
    if (started)
    {
        ((IDisposable)app).Dispose();
    }
}

// The schema wait asks for exit code 1 through Environment.ExitCode and stops the host; the normal end of the process keeps 0.
return Environment.ExitCode;

/// <summary>
/// The API host entry point. Internal with InternalsVisibleTo for
/// <c>WebApplicationFactory&lt;Program&gt;</c> integration tests.
/// </summary>
partial class Program
{
}
