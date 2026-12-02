using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.Applications;
using Bdgrz.Compliance.Features.Applications.Aggregates;
using Bdgrz.Compliance.Features.Applications.Commands;
using Bdgrz.Compliance.Features.Applications.Events;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.Applications.Projectors;
using Bdgrz.Compliance.Features.Applications.Queries;
using Bdgrz.Compliance.Features.Applications.Readers;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Features.Workforce.Rules;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Bdgrz.Compliance.Features.Authentication;
using Bdgrz.Compliance.Features.UserIdentities.Aggregates;
using Bdgrz.Compliance.Features.UserIdentities.Events;
using Bdgrz.Compliance.Host.Mcp;

namespace Bdgrz.Compliance.Tests.Features.Applications.Tests;

/// <summary>Exercises production HTTP and registered MCP binding with local event and permission observations.</summary>
[Trait("Category", "WebIntegration")]
public sealed class ApplicationRevisionFieldPresenceMcpTests
{
    [Theory]
    [InlineData(false, "classification")]
    [InlineData(false, "system_owner_person_id")]
    [InlineData(false, "access_owner_person_id")]
    [InlineData(true, "classification")]
    [InlineData(true, "system_owner_person_id")]
    [InlineData(true, "access_owner_person_id")]
    public async Task ShouldRetainOmissionAndRejectExplicitNullWithoutAppendGivenGovernedMcpTool(
        bool preview, string field)
    {
        // Arrange
        await using var fixture = new Fixture(true);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        var toolName = preview ? "bdgrz.application.change.preview" : "bdgrz.application.revise";
        var before = await fixture.EventsAsync();
        var arguments = fixture.McpArguments(preview, 1);

        // Act
        await scenario.When(toolName, arguments, TestContext.Current.CancellationToken).ExpectSuccess();
        var retained = await fixture.EventsAsync();
        arguments[preview ? "expected_application_revision" : "expected_revision"] = preview ? 1 : 2;
        if (!preview)
            arguments["command_id"] = Uuid.CreateVersion4().ToString();
        arguments[field] = null;
        var cleared = await scenario.When(toolName, arguments, TestContext.Current.CancellationToken);

        // Assert
        if (preview)
            Assert.Equal(before, retained);
        else
        {
            Assert.Equal(before.Length + 1, retained.Length);
            var revised = Assert.IsType<ApplicationRevised>(retained[^1].Event);
            Assert.Equal("internal", revised.Classification);
            Assert.Equal(fixture.Owner, revised.SystemOwnerPersonId);
            Assert.Equal(fixture.Owner, revised.AccessOwnerPersonId);
        }
        Assert.True(cleared.IsError, "An explicit required-field clear must fail validation.");
        Assert.Equal("Validation", cleared.Error?.GetProperty("kind").GetString());
        Assert.Equal(retained, await fixture.EventsAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldPreserveAdvertisedSchemaAndHintsGivenRegisteredMcpTool(bool preview)
    {
        // Arrange: the input schema is frozen from the pre-adapter registered tools.
        await using var fixture = new Fixture(false);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        var expected = JsonNode.Parse("""
            {"type":"object","properties":{
              "command_id":true,"tenant_id":true,"application_id":true,
              "expected_revision":{"type":["string","integer"],"pattern":"^-?(?:0|[1-9]\\d*)$"},
              "name":{"type":"string"},"purpose":{"type":"string"},
              "owner_reference":{"type":["string","null"]},
              "classification":{"type":["string","null"],"default":null},
              "system_owner_person_id":{"default":null},"access_owner_person_id":{"default":null},
              "is_restricted":{"type":["boolean","null"],"default":null},
              "application_kind":{"type":["string","null"],"default":null},
              "criticality":{"type":["string","null"],"default":null}},
             "required":["command_id","tenant_id","application_id","expected_revision","name","purpose","owner_reference"]}
            """)!;
        if (preview)
        {
            expected["required"] = new JsonArray("tenant_id", "application_id", "expected_application_revision", "change_kind");
            var properties = expected["properties"]!.AsObject();
            properties.Remove("command_id");
            properties["expected_application_revision"] = properties["expected_revision"]!.DeepClone();
            properties.Remove("expected_revision");
            properties.Remove("is_restricted");
            properties["change_kind"] = JsonNode.Parse("""{"type":"string"}""");
            foreach (var field in new[] { "name", "purpose", "owner_reference" })
                properties[field] = JsonNode.Parse("""{"type":["string","null"],"default":null}""");
        }

        // Act
        var tools = await scenario.ListTools(TestContext.Current.CancellationToken);
        var tool = Assert.Single(tools, item => item.Name == McpToolName(preview));

        // Assert: default:null is a constructor annotation; setters still default to null.
        Assert.True(JsonNode.DeepEquals(WithoutNullDefaults(expected),
            WithoutNullDefaults(JsonNode.Parse(tool.InputSchema.GetRawText())!)), tool.InputSchema.GetRawText());
        Assert.Equal(preview ? "Invokes the PreviewApplicationChange request." : "Invokes the ReviseApplication request.", tool.Description);
        Assert.Null(tool.Title);
        Assert.Equal(preview ? true : (bool?)null, tool.ReadOnly);
        Assert.Equal(preview ? false : (bool?)null, tool.Destructive);
        Assert.Equal(preview ? null : (bool?)true, tool.Idempotent);
        Assert.Null(tool.OpenWorld);
        Assert.Null(tool.Metadata);
        Assert.Equal(preview, tool.OutputSchema.HasValue);
    }

    [Theory]
    [InlineData(false, "classification")]
    [InlineData(false, "system_owner_person_id")]
    [InlineData(false, "access_owner_person_id")]
    [InlineData(true, "classification")]
    [InlineData(true, "system_owner_person_id")]
    [InlineData(true, "access_owner_person_id")]
    public async Task ShouldPreserveLegacyClearGivenUngovernedMcpTool(bool preview, string field)
    {
        // Arrange
        await using var fixture = new Fixture(false);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        var before = await fixture.EventsAsync();
        var arguments = fixture.McpArguments(preview, 1);
        arguments[field] = null;

        // Act
        var result = await scenario.When(McpToolName(preview), arguments, TestContext.Current.CancellationToken).ExpectSuccess();

        // Assert
        var after = await fixture.EventsAsync();
        if (preview)
        {
            Assert.Equal(before, after);
            Assert.Contains(result.StructuredJson!.Value.GetProperty("result").GetProperty("changes").EnumerateArray(),
                change => change.GetProperty("field").GetString() == field && change.GetProperty("after").ValueKind == JsonValueKind.Null);
        }
        else
        {
            Assert.Equal(before.Length + 1, after.Length);
            var revised = Assert.IsType<ApplicationRevised>(after[^1].Event);
            Assert.Null(revised.Classification);
            Assert.Null(revised.SystemOwnerPersonId);
            Assert.Null(revised.AccessOwnerPersonId);
        }
    }

    [Theory]
    [InlineData(false, "tenant", "NotFound")]
    [InlineData(true, "tenant", "NotFound")]
    [InlineData(false, "owner", "Validation")]
    [InlineData(true, "owner", "Validation")]
    [InlineData(false, "stale", "Conflict")]
    [InlineData(true, "stale", "Conflict")]
    public async Task ShouldRetainExistingFenceWithoutAppendGivenInvalidMcpToolRequest(
        bool preview, string invalid, string kind)
    {
        // Arrange
        await using var fixture = new Fixture(true);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        var before = await fixture.EventsAsync();
        var arguments = fixture.McpArguments(preview, invalid == "stale" ? 2 : 1);
        if (invalid == "tenant")
            arguments["tenant_id"] = Uuid.CreateVersion4().ToString();
        if (invalid == "owner")
            arguments["system_owner_person_id"] = Uuid.CreateVersion4().ToString();

        // Act
        await scenario.When(McpToolName(preview), arguments, TestContext.Current.CancellationToken).ExpectFailure(kind);

        // Assert
        Assert.Equal(before, await fixture.EventsAsync());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ShouldRejectUnauthorizedActorWithoutAppendGivenMcpTool(
        bool preview, bool inventoryAllowed)
    {
        // Arrange
        await using var fixture = new Fixture(true, inventoryAllowed, previewAllowed: false);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        var before = await fixture.EventsAsync();

        // Act
        await scenario.When(McpToolName(preview), fixture.McpArguments(preview, 1), TestContext.Current.CancellationToken)
            .ExpectFailure("Forbidden");

        // Assert
        Assert.Equal(before, await fixture.EventsAsync());
        if (inventoryAllowed)
            Assert.Contains(fixture.Calls, call => call.Request is PreviewApplicationChange);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldForwardOriginalActorAndExecutionContextGivenMcpTool(bool preview)
    {
        // Arrange
        await using var fixture = new Fixture(true);
        await fixture.SeedAsync();
        await using var scenario = await fixture.ConnectMcpAsync();
        fixture.Calls.Clear();

        // Act
        await scenario.When(McpToolName(preview), fixture.McpArguments(preview, 1), TestContext.Current.CancellationToken)
            .ExpectSuccess();

        // Assert
        var outer = Assert.Single(fixture.Calls, call => preview
            ? call.Request is PreviewApplicationChangeMcpInput : call.Request is ReviseApplicationMcpInput);
        var inner = Assert.Single(fixture.Calls, call => preview
            ? call.Request is PreviewApplicationChange : call.Request is ReviseApplication);
        Assert.Equal(outer.Context.ExecutionId, inner.Context.ExecutionId);
        Assert.Equal(outer.Context.StartedAt, inner.Context.StartedAt);
        Assert.Same(outer.Context.Metadata, inner.Context.Metadata);
        Assert.Same(outer.Context.Invocation, inner.Context.Invocation);
        Assert.IsType<McpInvocation>(inner.Context.Invocation);
        Assert.True(inner.Context.Actor.Identity!.IsAuthenticated);
        Assert.Equal(outer.Context.Actor.Claims.Select(claim => (claim.Type, claim.Value)),
            inner.Context.Actor.Claims.Select(claim => (claim.Type, claim.Value)));
    }

    static string McpToolName(bool preview) => preview ? "bdgrz.application.change.preview" : "bdgrz.application.revise";

    static JsonNode WithoutNullDefaults(JsonNode node)
    {
        if (node is JsonObject value)
        {
            if (value.ContainsKey("default") && value["default"] is null)
                value.Remove("default");
            foreach (var property in value.ToArray())
                if (property.Value is not null)
                    value[property.Key] = WithoutNullDefaults(property.Value.DeepClone());
            if (value.Count == 0)
                return JsonValue.Create(true)!;
        }
        else if (node is JsonArray array)
            for (var index = 0; index < array.Count; index++)
                if (array[index] is { } item)
                    array[index] = WithoutNullDefaults(item.DeepClone());
        return node;
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly WebApplicationFactory<McpProgram> _factory;
        readonly HttpClient _client;
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Application { get; } = Uuid.CreateVersion4();
        public Uuid Owner { get; } = Uuid.CreateVersion4();
        public List<BusCall> Calls { get; } = [];
        readonly InMemoryEventStore _events = new();

        public Fixture(bool? enabled = null, bool inventoryAllowed = true, bool previewAllowed = true,
            Action<IWebHostBuilder>? configureHost = null)
        {
            _factory = new WebApplicationFactory<McpProgram>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
                builder.UseSetting("BDGRZ_SESSION_SIGNING_KEY", "bdgrz-test-session-signing-key-000001");
                builder.UseSetting("Cassie:ConnectionString", "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=test");
                builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
                builder.UseSetting("Fitz:ApplicationName", "application-field-presence-tests");
                if (enabled.HasValue)
                    builder.UseSetting("Compliance:Applications:GovernedRevisionsEnabled", enabled.Value.ToString());
                configureHost?.Invoke(builder);
                builder.ConfigureServices(services =>
                {
                    foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                                 descriptor.ImplementationType?.Name != "ComplianceReadinessLifecycle").ToArray())
                        services.Remove(descriptor);
                    services.RemoveAll<IEventStore>();
                    services.RemoveAll<IDomainEventReader>();
                    services.AddSingleton<IEventStore>(_events);
                    services.AddSingleton<IDomainEventReader>(_events);
                    services.RemoveAll<IKvClient>();
                    services.AddSingleton<IKvClient>(new InMemoryKvClient());
                    services.RemoveAll<ITenantMembershipDirectoryReader>();
                    services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
                    services.RemoveAll<ITenantActivity>();
                    services.AddSingleton<ITenantActivity, ActiveTenant>();
                    services.RemoveAll<IPermissionAuthorizer>();
                    services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(inventoryAllowed));
                    services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                    services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PreviewPermissions(previewAllowed));
                    services.RemoveAll<IApplicationReadinessImpactReader>();
                    services.AddSingleton<IApplicationReadinessImpactReader>(new EmptyReadinessImpact());
                    var bus = services.Last(descriptor => descriptor.ServiceType == typeof(IRequestBus));
                    services.RemoveAll<IRequestBus>();
                    services.Add(new ServiceDescriptor(typeof(IRequestBus), provider =>
                        new ObservedBus((IRequestBus)(bus.ImplementationInstance ??
                            bus.ImplementationFactory?.Invoke(provider) ??
                            ActivatorUtilities.CreateInstance(provider, bus.ImplementationType!)), Calls), bus.Lifetime));
                });
            });
            _client = _factory.CreateClient();
        }

        public async Task SeedAsync()
        {
            var user = Uuid.CreateVersion4();
            var identity = new UserIdentity(Uuid.CreateVersion4());
            await _events.AppendAsync(identity.Stream, 0,
                [DomainEventSeed.Attach(new UserIdentityRegistered(user, "test", "revision-tests", null), identity.Id, 1)]);
            var token = _factory.Services.GetRequiredService<BdgrzSessionTokens>()
                .Issue(identity.Id, user, null, DateTimeOffset.UtcNow);
            _client.DefaultRequestHeaders.Add("Cookie", $"bdgrz_session={token}");
            await using var scope = _factory.Services.CreateAsyncScope();
            var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            var actor = Uuid.CreateVersion4();
            var now = new DateTimeOffset(2026, 10, 11, 12, 0, 0, TimeSpan.Zero);
            var owner = new PersonRules(Tenant, Owner);
            Assert.True(owner.Record("Owner", null, ActorReference.ForMember(actor, "Author"), now).IsSuccess);
            await PersonSeeds.AppendAsync(scope.ServiceProvider, owner);
            var application = new DeclaredApplication(Tenant, Application);
            Assert.True(application.Declare("Payroll", "Run payroll", "Finance", actor,
                "Author", now, "internal", Owner, Owner, applicationKind: "service", criticality: "critical").IsSuccess);
            await writer.SaveAsync(application, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            var directory = scope.ServiceProvider.GetRequiredService<FitzApplicationDirectory>();
            await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity("ApplicationDirectoryV2", EventStreamPattern.ForPattern(Tenant.ToString())),
                ProjectionCheckpoint.Start)))
            {
                foreach (var record in await EventsAsync())
                    await directory.ApplyAsync(record.Event);
                var cursor = EventCursor.Start;
                await foreach (var record in _events.ReadAsync(
                                   EventStreamPattern.ForPattern(Tenant.ToString()), cursor,
                                   CancellationToken.None))
                    cursor = record.NextCursor;
                await batch.CommitAsync(new ProjectionCheckpoint(cursor));
            }
            var incoming = scope.ServiceProvider.GetRequiredService<FitzApplicationIncomingRelationshipDirectory>();
            var pattern = EventStreamPattern.ForPattern(Tenant.ToString(), "applications");
            await using (var incomingBatch = await incoming.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity(ApplicationIncomingRelationshipProjector.ProjectorName, pattern),
                ProjectionCheckpoint.Start)))
            {
                var cursor = EventCursor.Start;
                await foreach (var record in _events.ReadAsync(pattern, cursor, CancellationToken.None))
                {
                    await incoming.ApplyAsync(record.Event);
                    cursor = record.NextCursor;
                }
                await incomingBatch.CommitAsync(new ProjectionCheckpoint(cursor));
            }
        }

        public ValueTask<McpScenario> ConnectMcpAsync() => McpScenario.ConnectAsync(_client, new Uri(_client.BaseAddress!, "/mcp"));

        public Dictionary<string, object?> McpArguments(bool preview, long revision)
        {
            var arguments = new Dictionary<string, object?>
            {
                ["tenant_id"] = Tenant.ToString(),
                ["application_id"] = Application.ToString(),
                [preview ? "expected_application_revision" : "expected_revision"] = revision,
                ["name"] = "Payroll",
                ["purpose"] = "Run payroll",
                ["owner_reference"] = "Finance",
            };
            if (preview)
                arguments["change_kind"] = "revise";
            else
                arguments["command_id"] = Uuid.CreateVersion4().ToString();
            return arguments;
        }

        public async Task<DomainEventRecord[]> EventsAsync()
        {
            var records = new List<DomainEventRecord>();
            await foreach (var record in _events.ReadAsync(new EventStreamAddress(Tenant.ToString(),
                               "applications", Application.ToString()), 0, CancellationToken.None))
                records.Add(record);
            return records.ToArray();
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _factory.DisposeAsync();
        }
    }

    sealed record BusCall(IRequestBase Request, RequestDispatchContext Context);

    sealed class EmptyReadinessImpact : IApplicationReadinessImpactReader
    {
        public ValueTask<Result<ApplicationReadinessImpact>> ReadAsync(Uuid tenantId, Uuid applicationId,
            IReadOnlyCollection<Uuid> systemInstanceIds, bool systemInstanceListComplete, CancellationToken ct) =>
            ValueTask.FromResult(Result<ApplicationReadinessImpact>.Success(
                new ApplicationReadinessImpact([], systemInstanceListComplete, false, false)));
    }

    sealed class ObservedBus(IRequestBus inner, List<BusCall> calls) : IRequestBus
    {
        public RequestDispatchContext CreateContext(ClaimsPrincipal actor, RequestMetadata? metadata = null) =>
            inner.CreateContext(actor, metadata);
        public ValueTask<Result> AuthorizeAsync(IRequestBase request, RequestDispatchContext context, CancellationToken ct = default) =>
            inner.AuthorizeAsync(request, context, ct);
        public ValueTask<Result> DispatchAsync(IRequest request, RequestDispatchContext context, CancellationToken ct = default)
        {
            calls.Add(new(request, context));
            return inner.DispatchAsync(request, context, ct);
        }
        public ValueTask<Result<TOut>> DispatchAsync<TOut>(IRequest<TOut> request, RequestDispatchContext context, CancellationToken ct = default)
        {
            calls.Add(new(request, context));
            return inner.DispatchAsync(request, context, ct);
        }
        public IAsyncEnumerable<TOut> DispatchStreamAsync<TOut>(IStreamRequest<TOut> request, RequestDispatchContext context,
            CancellationToken ct = default) => inner.DispatchStreamAsync(request, context, ct);
    }

    sealed class PreviewPermissions(bool allowed) : IAccessGrantPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            Uuid programId, string permission, CancellationToken ct = default) => ValueTask.FromResult(allowed);
        public ValueTask<ProgramAccessVisibility> GetProgramVisibilityAsync(Uuid tenantId,
            Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(new ProgramAccessVisibility(allowed, new HashSet<Uuid>()));
    }

}
