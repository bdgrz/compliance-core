using System.Globalization;
using System.Net;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Handlers;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Projections;
using Badger.Features.Programs.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.AuditorRequests.Tests;

[Trait("Category", "WebIntegration")]
public sealed class AuditorRequestScopedReadHttpTests
{
    [Theory]
    [InlineData("requests")]
    [InlineData("responses")]
    [InlineData("selection")]
    public async Task ShouldReturnCompleteScopedReadGivenActualNativeSourceAndCaughtUpDiscovery(string route)
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        var native = fixture.Native;
        var response = Uuid.CreateVersion4();
        Assert.True((await native.DraftAsync(fixture.RequestId, response)).IsSuccess);
        Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, (await native.MaterializeAsync(response)).State);
        Assert.True((await native.SubmitAsync(fixture.RequestId, response)).IsSuccess);
        var population = await native.SeedFrozenPopulationAsync();
        var selection = Uuid.CreateVersion4();
        await fixture.SelectAsync(selection, population.PopulationId, population.IncludedRowId);
        Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, (await native.MaterializeAsync(selection)).State);
        await fixture.ProjectAsync();
        var path = route switch
        {
            "requests" => fixture.RequestsPath(),
            "responses" => fixture.ResponsesPath(),
            _ => fixture.SelectionPath(selection),
        };

        // Act
        using var result = await fixture.Api.GetAsync(path, cancellationToken: TestContext.Current.CancellationToken);
        var json = await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.StatusCode == HttpStatusCode.OK, json);
        if (route == "requests")
        {
            var page = JsonSerializer.Deserialize(json, (System.Text.Json.Serialization.Metadata.JsonTypeInfo<Page<AuditorRequestSummaryView>>)ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(Page<AuditorRequestSummaryView>))!)!;
            var item = Assert.Single(page.Items);
            Assert.Equal(fixture.RequestId, item.AuditorRequestId);
            Assert.Equal("External request wording", item.Name);
            Assert.Equal("submitted", item.Status);
        }
        else if (route == "responses")
        {
            var page = JsonSerializer.Deserialize(json, (System.Text.Json.Serialization.Metadata.JsonTypeInfo<Page<AuditorRequestResponseView>>)ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(Page<AuditorRequestResponseView>))!)!;
            var item = Assert.Single(page.Items);
            Assert.Equal(response, item.AuditorRequestResponseId);
            Assert.Equal(fixture.RequestId, item.AuditorRequestId);
            Assert.Equal("submitted", item.Status);
            Assert.Null(item.ArtifactId);
        }
        else
        {
            var item = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.SampleSelectionView)!;
            Assert.Equal(selection, item.SampleSelectionId);
            Assert.Equal(fixture.RequestId, item.AuditorRequestId);
            Assert.Equal(population.ContentSha256, item.PopulationContentSha256);
            Assert.Equal(population.IncludedRowId, Assert.Single(item.SelectedRowIds));
        }
    }

    [Fact]
    public async Task ShouldRequireCaughtUpSelectionLocatorAndActualMaterializationGivenHttpRead()
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        var population = await fixture.Native.SeedFrozenPopulationAsync();
        var selection = Uuid.CreateVersion4();
        await fixture.SelectAsync(selection, population.PopulationId, population.IncludedRowId);
        var route = fixture.SelectionPath(selection);

        // Act
        using var behind = await fixture.Api.GetAsync(route, cancellationToken: TestContext.Current.CancellationToken);
        await fixture.ProjectAsync();
        using var pending = await fixture.Api.GetAsync(route, cancellationToken: TestContext.Current.CancellationToken);
        await fixture.Native.MaterializeAsync(selection);
        using var complete = await fixture.Api.GetAsync(route, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, behind.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
    }

    [Theory]
    [InlineData("request")]
    [InlineData("requests")]
    [InlineData("responses")]
    [InlineData("selection")]
    public async Task ShouldRequireCurrentClientPermissionGivenExistingScopedRead(string kind)
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        await fixture.ProjectAsync();
        var path = kind switch
        {
            "request" => fixture.RequestPath(fixture.RequestId),
            "requests" => fixture.RequestsPath(),
            "responses" => fixture.ResponsesPath(),
            _ => fixture.SelectionPath(Uuid.CreateVersion4()),
        };
        fixture.Permissions.Allowed = false;
        using var anonymous = fixture.Factory.CreateClient();

        // Act
        using var denied = await fixture.Api.GetAsync(path, cancellationToken: TestContext.Current.CancellationToken);
        using var unauthenticated = await anonymous.ForTenant(fixture.Native.TenantId).GetAsync(path, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("firm_staff")]
    public async Task ShouldPreserveClientOnlyDisclosureGivenProfessionalOrGuestMembership(string affiliation)
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync(affiliation);
        var route = fixture.RequestPath(fixture.RequestId);

        // Act
        using var result = await fixture.Api.GetAsync(route, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.StatusCode);
    }

    [Fact]
    public async Task ShouldRefuseAnotherExistingProgramAndMalformedRequestIdentityGivenHttpRead()
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        var otherProgram = Uuid.CreateVersion4();
        await fixture.SeedProgramAsync(otherProgram);
        var other = $"/v1/auditor-requests/{fixture.RequestId}?program_id={otherProgram}";

        // Act
        using var wrongScope = await fixture.Api.GetAsync(other, cancellationToken: TestContext.Current.CancellationToken);
        using var malformed = await fixture.Api.GetAsync(fixture.RequestPath("not-a-uuid"), cancellationToken: TestContext.Current.CancellationToken);
        using var empty = await fixture.Api.GetAsync(fixture.RequestPath(Uuid.Empty), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, wrongScope.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task ShouldRefuseForeignContinuationGivenActualScopedRequestPages()
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        var second = fixture.Native.NewRecordCommand() with { Wording = "Second request" };
        Assert.True((await fixture.Native.Handler<RecordAuditorRequestHandler>()
            .HandleAsync(fixture.Native.Context(second), CancellationToken.None)).IsSuccess);
        await fixture.ProjectAsync();
        using var first = await fixture.Api.GetAsync(fixture.RequestsPath() + "&limit=1", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var page = JsonSerializer.Deserialize(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            (System.Text.Json.Serialization.Metadata.JsonTypeInfo<Page<AuditorRequestSummaryView>>)ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(Page<AuditorRequestSummaryView>))!)!;
        Assert.NotNull(page.NextCursor);
        var otherProgram = Uuid.CreateVersion4();
        await fixture.SeedProgramAsync(otherProgram);
        var other = $"/v1/auditor-requests?program_id={otherProgram}";

        // Act
        using var next = await fixture.Api.GetAsync(fixture.RequestsPath() + "&limit=1&cursor=" + Uri.EscapeDataString(page.NextCursor), cancellationToken: TestContext.Current.CancellationToken);
        using var wrong = await fixture.Api.GetAsync(other + "&limit=1&cursor=" + Uri.EscapeDataString(page.NextCursor), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        var last = JsonSerializer.Deserialize(await next.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            (System.Text.Json.Serialization.Metadata.JsonTypeInfo<Page<AuditorRequestSummaryView>>)ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(Page<AuditorRequestSummaryView>))!)!;
        Assert.NotEqual(Assert.Single(page.Items).AuditorRequestId, Assert.Single(last.Items).AuditorRequestId);
        Assert.Null(last.NextCursor);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldUseCanonicalRouteIdentityGivenMisleadingAuditorReadQuery(bool responses)
    {
        // Arrange
        await using var fixture = await HttpFixture.CreateAsync();
        // The responses read takes auditor_request_id from the query, so only the tenant misleads there.
        var route = responses ? fixture.ResponsesPath() : fixture.RequestPath(fixture.RequestId);
        var query = $"&tenant_id={Uuid.CreateVersion4()}" +
                    (responses ? string.Empty : $"&auditor_request_id={Uuid.CreateVersion4()}");

        // Act
        using var result = await fixture.Api.GetAsync(route + query, cancellationToken: TestContext.Current.CancellationToken);
        var json = await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.StatusCode == HttpStatusCode.OK, json);
        using var body = JsonDocument.Parse(json);
        if (!responses)
        {
            Assert.Equal(fixture.Native.TenantId.ToString(), body.RootElement.GetProperty("tenant_id").GetString());
            Assert.Equal(fixture.Native.ProgramId.ToString(), body.RootElement.GetProperty("program_id").GetString());
            Assert.Equal(fixture.RequestId.ToString(), body.RootElement.GetProperty("auditor_request_id").GetString());
        }
        else
            Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
    }

    sealed class HttpFixture : IAsyncDisposable
    {
        public AuditorRequestFixture Native { get; } = new();
        public MutablePermissions Permissions { get; } = new();
        public WebApplicationFactory<global::Program> Factory { get; }
        public HttpClient Client { get; }
        public Uuid RequestId { get; private set; }
        public TenantHttpClient Api => Client.ForTenant(Native.TenantId);

        public string RequestsPath() => $"/v1/auditor-requests?program_id={Native.ProgramId}";
        public string RequestPath(object requestId) => $"/v1/auditor-requests/{requestId}?program_id={Native.ProgramId}";
        public string ResponsesPath() =>
            $"/v1/audit-responses?program_id={Native.ProgramId}&auditor_request_id={RequestId}";
        public string SelectionPath(Uuid selection) =>
            $"/v1/sample-selections/{selection}?program_id={Native.ProgramId}";

        HttpFixture(string affiliation)
        {
            Factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.RemoveAll<IImmutableContentStore>();
                services.AddSingleton<IEventStore>(Native.Events);
                services.AddSingleton<IDomainEventReader>(Native.Events);
                services.AddSingleton(Native.Content);
                services.RemoveAll<IPermissionAuthorizer>();
                services.AddSingleton<IPermissionAuthorizer>(Permissions);
                services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(Permissions));
                services.RemoveAll<ITenantMembershipDirectoryReader>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true, affiliation));
            }));
            Client = Factory.CreateClient();
        }

        public static async Task<HttpFixture> CreateAsync(string affiliation = "client_personnel")
        {
            var fixture = new HttpFixture(affiliation);
            fixture.RequestId = await fixture.Native.SeedRequestAsync();
            await fixture.SeedProgramAsync(fixture.Native.ProgramId);
            var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(fixture.Client, "auditor-scoped-reader@example.test"), CultureInfo.InvariantCulture);
            await fixture.Native.SeedMemberAsync(user);
            return fixture;
        }

        public async Task SeedProgramAsync(Uuid programId)
        {
            var program = new ProgramRules(Native.TenantId, programId);
            Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null), Native.MemberId,
                "Program author", AuditorRequestFixture.Now));
            await ProgramSeeds.WriteAsync(Native.Reader, Native.Writer, Native.Events, Native.Content, program);
        }

        public async Task SelectAsync(Uuid selection, Uuid population, Uuid row)
        {
            var request = await Native.RequestAsync(RequestId);
            var command = new RecordSampleSelection(Native.TenantId, Native.ProgramId, Native.ExaminationId, RequestId,
                request.Revision, selection, population, 1, [row], "random", "external_email", "sample-source");
            var admitted = await Native.Handler<RecordSampleSelectionHandler>().HandleAsync(Native.Context(command), CancellationToken.None);
            Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        }

        public async Task ProjectAsync()
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            var projection = scope.ServiceProvider.GetRequiredService<IAuditorRequestDirectoryProjection>();
            var directory = scope.ServiceProvider.GetRequiredService<IAuditorRequestDirectoryReader>();
            var identity = new CheckpointIdentity(FitzAuditorRequestDirectory.ProjectorName,
                EventStreamPattern.ForPattern(Native.TenantId.ToString(), AuditorRequest.Area));
            var checkpoint = await directory.LoadCheckpointAsync(Native.TenantId);
            await using var batch = await projection.BeginAsync(new ProjectionBatchContext(identity, checkpoint));
            var cursor = checkpoint.Cursor;
            await foreach (var record in Native.Events.ReadAsync(identity.Pattern, cursor, CancellationToken.None))
            {
                if (record.Event is AuditorRequestRecorded created)
                    await projection.ApplyAsync(created);
                if (record.Event is AuditorSampleSelectionAdmitted selection)
                    await projection.ApplyAsync(selection);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
            await Native.DisposeAsync();
        }
    }

    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}
