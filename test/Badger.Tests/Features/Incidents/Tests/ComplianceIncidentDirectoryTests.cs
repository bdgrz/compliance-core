using Badger.Features.Incidents.Models;
using System.Security.Claims;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Contracts;
using Badger.Features.Incidents.Readers;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Changes.Commands;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Events;
using Badger.Features.Incidents.Handlers;
using Badger.Features.Incidents.Projectors;
using Badger.Features.Incidents.Queries;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Incidents.Tests;

public sealed class ComplianceIncidentDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);
    [Fact]
    public async Task ShouldProjectCurrentChronologyAndPageWithinTenantAndProgramGivenReplay()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var directory = new FitzComplianceIncidentDirectory(new InMemoryKvClient(), fixture.Incidents);
        var tenant = fixture.Tenant;
        var program = fixture.Program;
        var foreign = Uuid.CreateVersion4();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        await RecordAndAssessAsync(fixture, tenant, program, first);
        await RecordAndAssessAsync(fixture, tenant, program, second);
        await RecordAndAssessAsync(fixture, foreign, program, Uuid.CreateVersion4());

        // Act
        await ProjectAsync(directory, fixture, tenant);
        await ProjectAsync(directory, fixture, foreign);
        await ProjectAsync(directory, fixture, tenant);
        var page = await directory.ListAsync(tenant, program, 1, null, TestContext.Current.CancellationToken);
        var next = await directory.ListAsync(tenant, program, 1, page.NextCursor, TestContext.Current.CancellationToken);
        var detail = await directory.GetAsync(tenant, first, TestContext.Current.CancellationToken);
        var wrongTenant = await directory.GetAsync(foreign, first, TestContext.Current.CancellationToken);
        var wrongProgram = await directory.ListAsync(tenant, Uuid.CreateVersion4(), 20, null, TestContext.Current.CancellationToken);
        var get = new GetComplianceIncidentHandler(fixture.Incidents, Visibility(), new(fixture.Reader));
        var result = await get.HandleAsync(Context(new GetComplianceIncident(tenant, program, first)), CancellationToken.None);
        var hidden = await get.HandleAsync(Context(new GetComplianceIncident(tenant, Uuid.CreateVersion4(), first)), CancellationToken.None);
        var list = await new ListComplianceIncidentsHandler(directory, Visibility(), new(directory, fixture.Events)).HandleAsync(
            Context(new ListComplianceIncidents(tenant, program, 1)), CancellationToken.None);

        // Assert
        Assert.Single(page.Items);
        Assert.NotNull(page.NextCursor);
        Assert.Single(next.Items);
        Assert.Equal(new[] { first, second }.Order(), page.Items.Concat(next.Items).Select(item => item.ComplianceIncidentId).Order());
        Assert.All(page.Items.Concat(next.Items), item => { Assert.Equal(tenant, item.TenantId); Assert.Equal(program, item.ProgramId); });
        Assert.Equal(2, detail!.Revision);
        Assert.NotNull(detail.CurrentAssessment);
        Assert.Null(wrongTenant);
        Assert.Empty(wrongProgram.Items);
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(first, result.Value.ComplianceIncidentId);
        Assert.Equal(RequestErrorKind.NotFound, hidden.Error!.Kind);
        Assert.True(list.IsSuccess, list.Error?.Message);
        Assert.Single(list.Value.Items);
    }
    [Fact]
    public async Task ShouldAnswerTransientGivenListedIncidentWithoutVisibleDetail()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var directory = new FitzComplianceIncidentDirectory(new InMemoryKvClient(), fixture.Incidents);
        await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, fixture.Incident);
        await ProjectAsync(directory, fixture, fixture.Tenant);
        var partial = new MissingDetail(directory);

        // Act
        var list = await new ListComplianceIncidentsHandler(partial, Visibility(), new(partial, fixture.Events)).HandleAsync(
            Context(new ListComplianceIncidents(fixture.Tenant, fixture.Program, 1)), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, list.Error!.Kind);
        Assert.True(list.Error.IsTransient);
    }
    [Fact]
    public async Task ShouldHideRestrictedIncidentFromProgramListAndDetailGivenOrdinaryProgramReader()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var directory = new FitzComplianceIncidentDirectory(new InMemoryKvClient(), fixture.Incidents);
        var visible = Uuid.CreateVersion4();
        var restricted = Uuid.CreateVersion4();
        await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, visible);
        await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, restricted, "restricted");
        await ProjectAsync(directory, fixture, fixture.Tenant);

        // Act
        var list = await new ListComplianceIncidentsHandler(directory, Visibility(), new(directory, fixture.Events)).HandleAsync(
            Context(new ListComplianceIncidents(fixture.Tenant, fixture.Program, 1)), CancellationToken.None);
        var hidden = await new GetComplianceIncidentHandler(fixture.Incidents, Visibility(), new(fixture.Reader)).HandleAsync(
            Context(new GetComplianceIncident(fixture.Tenant, fixture.Program, restricted)), CancellationToken.None);

        // Assert
        Assert.True(list.IsSuccess, list.Error?.Message);
        Assert.Equal([visible], list.Value.Items.Select(item => item.ComplianceIncidentId));
        Assert.Null(list.Value.NextCursor);
        Assert.Equal(RequestErrorKind.NotFound, hidden.Error!.Kind);
    }
    [Fact]
    public async Task ShouldAllowRestrictedIncidentToItsAssessorGivenAssessorMemberIdentity()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, fixture.Incident, "restricted", RbacIds.Member(fixture.Tenant, fixture.User));
        var context = new RequestContext<GetComplianceIncident>(new(fixture.Tenant, fixture.Program, fixture.Incident), Actor(fixture.User));

        // Act
        var result = await new GetComplianceIncidentHandler(fixture.Incidents, Visibility(), new(fixture.Reader)).HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(fixture.Incident, result.Value.ComplianceIncidentId);
    }
    [Fact]
    public async Task ShouldRejectRevisionGapAndChangedReplayGivenProjectedIncident()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var directory = new FitzComplianceIncidentDirectory(new InMemoryKvClient(), fixture.Incidents);
        var sources = await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, fixture.Incident);
        await ProjectFactsAsync(directory, fixture.Tenant, [sources[0]]);
        var fact = Assert.IsType<ComplianceIncidentImpactAssessed>(sources[1]);

        // Act
        var gap = fact with { Revision = 3, NativeSequence = 3, Header = fact.Header with { Revision = 3 } };
        var gapFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectFactsAsync(directory, fixture.Tenant, [gap]));
        await ProjectFactsAsync(directory, fixture.Tenant, [fact]);
        var changed = fact with { Header = fact.Header with { ActorDisplay = "Different actor display" } };
        var replayFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectFactsAsync(directory, fixture.Tenant, [changed]));

        // Assert
        Assert.Contains("skipped a native source fact", gapFailure.Message, StringComparison.Ordinal);
        Assert.Contains("conflicting same-sequence authority", replayFailure.Message, StringComparison.Ordinal);
        Assert.Equal(2, (await directory.GetAsync(fixture.Tenant, fixture.Incident,
            TestContext.Current.CancellationToken))!.Revision);
    }
    [Fact]
    public async Task ShouldServeOnlyCurrentAssessmentGivenIncidentDetailQuery()
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        var rules = await RecordAndAssessAsync(fixture, fixture.Tenant, fixture.Program, fixture.Incident);
        var request = new GetComplianceImpactAssessment(fixture.Tenant, fixture.Program, fixture.Incident);
        var handler = new GetComplianceImpactAssessmentHandler(fixture.Incidents, Visibility(), new(fixture.Reader));

        // Act
        var result = await handler.HandleAsync(Context(request), CancellationToken.None);
        var foreign = await handler.HandleAsync(Context(request with { ProgramId = Uuid.CreateVersion4() }), CancellationToken.None);
        var before = (await fixture.Incidents.ReadAsync(fixture.Tenant, fixture.Program, fixture.Incident, TestContext.Current.CancellationToken)).Rules;
        Assert.Null(before.Revise(before.Revision, before.Current!.Current!.Content with { Title = "Corrected chronology" }, "Correction", Uuid.CreateVersion4(), "Recorder", Now.AddHours(2)));
        await IncidentSeeds.AppendAsync(fixture.Writer, fixture.Incidents, fixture.Content, before);
        var missing = await handler.HandleAsync(Context(request), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, result.Value.ContentVersion);
        Assert.Equal("significant", result.Value.Significance);
        Assert.Equal(RequestErrorKind.NotFound, foreign.Error!.Kind);
        Assert.Equal(RequestErrorKind.NotFound, missing.Error!.Kind);
        Assert.Equal(3, (await fixture.Incidents.ReadAsync(fixture.Tenant, fixture.Program, fixture.Incident, TestContext.Current.CancellationToken)).View!.Revision);
        Assert.Equal(2, rules.Length);
    }
    static RequestContext<T> Context<T>(T request) where T : IRequestBase => new(request, Actor(Uuid.CreateVersion4()));
    static ClaimsPrincipal Actor(Uuid user) => new(new ClaimsIdentity([new Claim("iss", "bdgrz"), new Claim("sub", user.ToString())], "BdgrzSession"));
    static RestrictedComplianceRecordVisibility Visibility() => new(new StubPermissions());
    static async Task<DomainEvent[]> RecordAndAssessAsync(IncidentNativeFixture fixture, Uuid tenant, Uuid program, Uuid id, string handling = "confidential", Uuid? assessor = null)
    {
        var rules = new ComplianceIncidentRules(tenant, program, id);
        var source = Uuid.CreateVersion4();
        Assert.Null(rules.Record(new(null, null, null, null, "Production credential alert", "Customer data was briefly exposed.", "security", "high", Now.AddMinutes(-30),
            Now.AddMinutes(-20), Uuid.CreateVersion4(), true, false, [source], handling, []), Uuid.CreateVersion4(), "Recorder", Now));
        Assert.Null(rules.Assess(1, new("significant", "Customer data was affected by the security incident.", true, true, true, true,
            ["scope", "control", "risk", "vendor", "evidence"], [new("system_instance", source, Uuid.CreateVersion4(), 1)], [], [], false, true, false),
            assessor ?? Uuid.CreateVersion4(), "Assessor", Now.AddHours(1)));
        await IncidentSeeds.WriteAsync(fixture.Writer, fixture.Content, rules);
        var result = new List<DomainEvent>();
        await foreach (var record in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString(), ComplianceIncident.Area, id.ToString()), EventCursor.Start, CancellationToken.None))
            if (!record.Event.Metadata.IsAudit)
                result.Add(record.Event);
        return result.ToArray();
    }
    static async Task ProjectFactsAsync(FitzComplianceIncidentDirectory directory, Uuid tenant, IReadOnlyList<DomainEvent> facts)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(new(ComplianceIncidentDirectoryProjector.ProjectorName,
            EventStreamPattern.ForPattern(tenant.ToString(), ComplianceIncident.Area)), ProjectionCheckpoint.Start));
        foreach (var fact in facts)
            await directory.ApplyAsync(fact);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
    static async Task ProjectAsync(FitzComplianceIncidentDirectory directory, IncidentNativeFixture fixture, Uuid tenant)
    {
        var start = await directory.LoadCheckpointAsync(tenant);
        var pattern = EventStreamPattern.ForPattern(tenant.ToString(), ComplianceIncident.Area);
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(new(ComplianceIncidentDirectoryProjector.ProjectorName, pattern), start));
        var cursor = start.Cursor;
        await foreach (var record in fixture.Events.ReadAsync(pattern, start.Cursor, CancellationToken.None))
        { if (record.Event is IComplianceIncidentFact) await directory.ApplyAsync(record.Event); cursor = record.NextCursor; }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }
    sealed class MissingDetail(IComplianceIncidentDirectoryReader inner) : IComplianceIncidentDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
            inner.LoadCheckpointAsync(tenantId, ct);

        public ValueTask<ComplianceIncidentView?> GetAsync(Uuid tenantId, Uuid changeId, CancellationToken ct = default) =>
            ValueTask.FromResult<ComplianceIncidentView?>(null);

        public ValueTask<Page<ComplianceIncidentSummaryView>> ListAsync(Uuid tenantId, Uuid programId, int limit,
            string? cursor, CancellationToken ct = default) => inner.ListAsync(tenantId, programId, limit, cursor, ct);
    }

    sealed class StubPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenant, Uuid user, Uuid member, string permission, CancellationToken ct = default) => ValueTask.FromResult(false);
    }
}
