using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.E2E;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Work.Tests;

[Trait("Category", "WebIntegration")]
public sealed class WorkDigestAuthorizationHttpTests
{
    [Fact]
    public async Task ShouldReturnFrozenNativeBytesAndCurrentRevisionGivenIdentifiedOperatorRetryAfterProgress()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();
        var command = Uuid.CreateVersion4();
        var route = fixture.Route(command);
        var body = Body(3);
        using var first = await fixture.Client.PutAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var bytes = await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        await fixture.MutateAsync(owner => owner.StartAttempt(fixture.Week, fixture.At.AddMinutes(4)));
        await fixture.MutateAsync(owner => owner.RecordUnknown(fixture.Week, fixture.At.AddMinutes(5), "later_ambiguous"));

        // Act
        using var replay = await fixture.Client.PutAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        using var current = await fixture.Client.GetAsync(fixture.StatusRoute, TestContext.Current.CancellationToken);
        using var conflict = await fixture.Client.PutAsJsonAsync(route, Body(3, "Another rationale"), cancellationToken: TestContext.Current.CancellationToken);
        var fact = Assert.Single((await fixture.FactsAsync()).OfType<WorkDigestUnknownRetryAuthorized>());
        var descriptor = await FirstResponses.ReplayAsync(fixture.Content, fixture.Tenant.ToString(), fact.FirstResponse!, TestContext.Current.CancellationToken);
        var frozen = await fixture.Content.ReadVerifiedAsync(fixture.Tenant.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content, TestContext.Current.CancellationToken);
        var envelope = await fixture.Content.ReadJsonAsync<MutationResultContent>(fixture.Tenant.ToString(), fact.OperationResult!, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(bytes, await replay.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(frozen.ToArray(), bytes);
        Assert.Equal("application/json", replay.Content.Headers.ContentType?.ToString());
        Assert.Equal(WorkDigestRetryContent.ResultSchema, envelope.Schema);
        Assert.Equal(descriptor.Body, envelope.Value);
        Assert.Equal(command, fact.Operation.LogicalId);
        using var originalBody = JsonDocument.Parse(bytes);
        Assert.Equal(1, originalBody.RootElement.GetProperty("attempts").GetInt32());
        Assert.Equal(4, originalBody.RootElement.GetProperty("revision").GetInt64());
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        using var currentBody = JsonDocument.Parse(await current.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, currentBody.RootElement.GetProperty("attempts").GetInt32());
        Assert.Equal("unknown", currentBody.RootElement.GetProperty("status").GetString());
        Assert.Equal(6, currentBody.RootElement.GetProperty("revision").GetInt64());
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task ShouldUseCanonicalRouteScopeGivenConflictingBodyAndQueryIdentities()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();
        var command = Uuid.CreateVersion4();
        var body = Body(3);
        body["command_id"] = Uuid.CreateVersion4().ToString();
        body["tenant_id"] = Uuid.CreateVersion4().ToString();
        body["member_id"] = Uuid.CreateVersion4().ToString();
        body["week_of"] = "2026-10-19";

        // Act
        using var response = await fixture.Client.PutAsJsonAsync(fixture.Route(command) + $"?command_id={Uuid.CreateVersion4()}&tenant_id={Uuid.CreateVersion4()}", body, cancellationToken: TestContext.Current.CancellationToken);
        using var read = await fixture.Client.GetAsync(fixture.StatusRoute + $"?tenant_id={Uuid.CreateVersion4()}&member_id={Uuid.CreateVersion4()}&week_of=2026-10-19", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var value = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Tenant.ToString(), value.RootElement.GetProperty("tenant_id").GetString());
        Assert.Equal(fixture.Member.ToString(), value.RootElement.GetProperty("member_id").GetString());
        Assert.Equal("2026-10-12", value.RootElement.GetProperty("week_of").GetString());
        Assert.Equal(command, Assert.Single((await fixture.FactsAsync()).OfType<WorkDigestUnknownRetryAuthorized>()).Operation.LogicalId);
    }

    [Fact]
    public async Task ShouldAuthorizeCurrentOperatorBeforeOriginalReadsGivenIdentifiedHttpReplay()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();
        var route = fixture.Route(Uuid.CreateVersion4());
        using var first = await fixture.Client.PutAsJsonAsync(route, Body(3), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var reads = fixture.Content.Reads;
        fixture.Operators.Allowed = false;

        // Act
        using var denied = await fixture.Client.PutAsJsonAsync(route, Body(3), cancellationToken: TestContext.Current.CancellationToken);
        using var anonymous = fixture.Factory.CreateClient();
        using var unauthorized = await anonymous.PutAsJsonAsync(route, Body(3), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(reads, fixture.Content.Reads);
        Assert.Single((await fixture.FactsAsync()).OfType<WorkDigestUnknownRetryAuthorized>());
    }

    [Fact]
    public async Task ShouldExposeOnlySelectedIdentifiedPutGivenDigestAuthorizationHttpContract()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();

        // Act
        using var old = await fixture.Client.PostAsJsonAsync(fixture.StatusRoute + "/retry-authorizations", Body(3), cancellationToken: TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(await fixture.Client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        var paths = document.RootElement.GetProperty("paths");
        Assert.False(paths.TryGetProperty("/api/v1/platform/tenants/{tenant_id}/members/{member_id}/work-digest-dispatches/{week_of}/retry-authorizations", out _));
        var selected = paths.GetProperty("/api/v1/platform/tenants/{tenant_id}/members/{member_id}/work-digest-dispatches/{week_of}/retry-authorizations/{command_id}");
        Assert.True(selected.TryGetProperty("put", out var put));
        Assert.False(selected.TryGetProperty("post", out _));
        Assert.Equal(["command_id", "member_id", "tenant_id", "week_of"], put.GetProperty("parameters").EnumerateArray()
            .Where(parameter => parameter.GetProperty("in").GetString() == "path")
            .Select(parameter => parameter.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
    }

    static Dictionary<string, object> Body(long revision, string rationale = "Verified relay receipt") => new()
    {
        ["expected_revision"] = revision,
        ["evidence_reference"] = "receipt:http",
        ["rationale"] = rationale
    };

    sealed class Fixture : IAsyncDisposable
    {
        readonly InMemoryEventStore _events = new();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Member { get; } = Uuid.CreateVersion4();
        public DateOnly Week { get; } = new(2026, 10, 12);
        public DateTimeOffset At { get; } = new(2026, 10, 12, 9, 0, 0, TimeSpan.Zero);
        public OperatorAccess Operators { get; } = new();
        public ReadCountingContent Content { get; } = new(new FitzKvImmutableContentStore(new InMemoryKvClient()));
        public WebApplicationFactory<global::Program> Factory { get; }
        public HttpClient Client { get; }
        public string StatusRoute => $"/api/v1/platform/tenants/{Tenant}/members/{Member}/work-digest-dispatches/2026-10-12";
        public string Route(Uuid command) => StatusRoute + $"/retry-authorizations/{command}";
        public Fixture()
        {
            Factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(_events);
                services.AddSingleton<IDomainEventReader>(_events);
                services.RemoveAll<IImmutableContentStore>();
                services.AddSingleton<IImmutableContentStore>(Content);
                services.RemoveAll<IPlatformOperatorAccess>();
                services.AddSingleton<IPlatformOperatorAccess>(Operators);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new Clock(At.AddMinutes(3)));
            }));
            Client = Factory.CreateClient();
        }
        public async Task LoginAndSeedAsync()
        {
            _ = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(Client, "digest-operator@example.test"), CultureInfo.InvariantCulture);
            await MutateAsync(owner => owner.Schedule(new WorkDigestScheduleWindow(Week, "UTC", At), Uuid.CreateVersion4(), TimeSpan.FromDays(1), At));
            await MutateAsync(owner => owner.StartAttempt(Week, At.AddMinutes(1)));
            await MutateAsync(owner => owner.RecordUnknown(Week, At.AddMinutes(2), "ambiguous"));
        }
        public async Task MutateAsync(Func<WorkDigestDispatch, bool> mutation)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(new WorkDigestDispatch(Tenant, Member), owner =>
            {
                Assert.True(mutation(owner));
                return AggregateOutcome.Commit(Result.Success);
            }, new Cntryl.Portia.RequestContext<Mutation>(new Mutation(), RequestActor.System));
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
        public async Task<IReadOnlyList<DomainEvent>> FactsAsync()
        {
            var facts = new List<DomainEvent>();
            await foreach (var record in _events.ReadAsync(new WorkDigestDispatch(Tenant, Member).Stream, 0, CancellationToken.None))
                if (!record.Event.Metadata.IsAudit)
                    facts.Add(record.Event);
            return facts;
        }
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }
    sealed record Mutation : IRequest;
    sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
    sealed class OperatorAccess : IPlatformOperatorAccess
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
    sealed class ReadCountingContent(IImmutableContentStore inner) : IImmutableContentStore
    {
        public int Reads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            Reads++;
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }
}
