using System.Diagnostics.Metrics;
using System.Globalization;
using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Host;

/// <summary>
///     Writes one structured security record for each request-authorizer or permission denial made
///     while this API host serves an HTTP or MCP call.
/// </summary>
/// <remarks>
///     Portia reports each authorization policy outcome through its versioned
///     <c>portia.authorization.duration</c> instrument, synchronously on the dispatching call. This
///     listener reads the outcome tags there and adds only opaque identifiers from the ambient request:
///     the route template (never its values), the parsed <c>Tenant-Id</c> header, and the Bdgrz
///     subject. Emails, slugs, query strings, and bodies are never read, so a denial cannot disclose
///     client data or confirm a tenant to an outsider beyond the not-found response already returned.
/// </remarks>
sealed partial class AuthorizationDenialLog(
    IHttpContextAccessor httpContexts,
    ILoggerFactory loggers) : IHostedService, IDisposable
{
    /// <summary>The path the Portia MCP transport is mapped at.</summary>
    public const string McpPath = "/mcp";

    const string AuthorizationInstrument = "portia.authorization.duration";

    readonly ILogger _logger = loggers.CreateLogger("Badger.Authorization");
    MeterListener? _listener;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == PortiaTelemetry.SourceName &&
                    instrument.Name == AuthorizationInstrument)
                    meterListener.EnableMeasurementEvents(instrument);
            },
        };
        _listener.SetMeasurementEventCallback<double>(OnAuthorizationMeasured);
        _listener.Start();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _listener?.Dispose();
        _listener = null;
    }

    void OnAuthorizationMeasured(Instrument instrument, double measurement,
        ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        string? outcome = null, component = null, stage = null;
        foreach (var tag in tags)
        {
            switch (tag.Key)
            {
                case "portia.outcome":
                    outcome = tag.Value as string;
                    break;
                case "portia.component.name":
                    component = tag.Value as string;
                    break;
                case "portia.stage":
                    stage = tag.Value as string;
                    break;
            }
        }

        if (outcome is not ("unauthorized" or "forbidden" or "not_found"))
            return;

        // This runs inside Portia's authorization call; a failed observation must never change or
        // replace the authorization result the caller receives.
        try
        {
            // The listener is process-wide; only the host that owns the ambient call records it.
            var httpContext = httpContexts.HttpContext;
            if (httpContext is null ||
                !ReferenceEquals(httpContext.RequestServices.GetService<AuthorizationDenialLog>(), this))
                return;

            var route = (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
            LogDenied(_logger, outcome, stage ?? "unknown", component ?? "unknown", Transport(route),
                httpContext.Request.Method, route, TenantId(httpContext), ActorId(httpContext.User),
                httpContext.TraceIdentifier);
        }
#pragma warning disable CA1031 // Observation failures are swallowed so authorization stays authoritative.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    static string Transport(string? route) =>
        route is not null && (route == McpPath || route.StartsWith(McpPath + "/", StringComparison.Ordinal))
            ? "mcp"
            : "http";

    static string? TenantId(HttpContext httpContext)
    {
        var value = PortiaHttpBinding.ReadHeader(httpContext, "Tenant-Id");
        if (value is null && httpContext.Request.RouteValues.TryGetValue("tenant_id", out var routeValue))
            value = routeValue as string;
        return Uuid.TryParse(value, CultureInfo.InvariantCulture, out var tenantId)
            ? tenantId.ToString()
            : null;
    }

    // Uses the request authorizers' own actor rule: only the Bdgrz session subject names the actor.
    static string? ActorId(ClaimsPrincipal user) =>
        UserIdentityClaims.TryGetBdgrzSubject(user, out var userId) ? userId.ToString() : null;

    [LoggerMessage(EventId = 4031, EventName = "AuthorizationDenied", Level = LogLevel.Warning,
        Message = "Authorization denied: {outcome} by {component} ({stage}) for {transport} {method} {route} " +
            "tenant {tenant_id} actor {actor_id} trace {trace_id}")]
    static partial void LogDenied(ILogger logger, string outcome, string stage, string component,
        string transport, string method, string? route, string? tenant_id, string? actor_id, string trace_id);
}
