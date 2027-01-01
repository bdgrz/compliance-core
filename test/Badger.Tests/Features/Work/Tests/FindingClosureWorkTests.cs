using Badger.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Services;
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
using Badger.Features.AccessControl.Handlers;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Operations.Readers;
using Badger.Features.Policies.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Readers;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Features.Operations.Models;
namespace Badger.Tests.Features.Work.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class FindingClosureWorkTests
{
    [Fact]
    public async Task ShouldReconcileAssignedClosureCountsActionsAndNotificationsGivenSourceCompletion()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await ReadyAsync(fixture, fixture.OwnerUserId);
        var queue = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "unassigned"));
        var item = Assert.Single(queue.Items);
        await fixture.AsAsync(fixture.ApproverUserId, new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, item.WorkItemId, 0, fixture.ApproverMemberId));

        // Act
        var mine = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        var detail = await fixture.AsAsync(fixture.ApproverUserId,
            new GetWorkItem(fixture.TenantId, fixture.ProgramId, item.WorkItemId));
        var reminders = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWorkReminders(fixture.TenantId, fixture.ProgramId));
        var digest = await fixture.AsAsync(fixture.ApproverUserId,
            new GetWorkDigest(fixture.TenantId, fixture.ProgramId));
        var closed = await fixture.CloseAsync(fixture.ApproverUserId, finding);
        var after = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "all"));
        var afterReminders = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWorkReminders(fixture.TenantId, fixture.ProgramId));
        var afterDigest = await fixture.AsAsync(fixture.ApproverUserId,
            new GetWorkDigest(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.Equal(new WorkCountsView(1, 1, 0, 0), mine.Counts);
        Assert.Equal(Assert.Single(mine.Items), detail.Item);
        Assert.Equal(item.WorkItemId, Assert.Single(reminders).WorkItemId);
        Assert.Equal(item.WorkItemId, Assert.Single(digest.Overdue).WorkItemId);
        Assert.Equal(FindingStates.Closed, closed.Status);
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), after.Counts);
        Assert.Empty(afterReminders);
        Assert.Empty(afterDigest.Overdue);
    }

    [Theory]
    [InlineData("finding_owner")]
    [InlineData("action_owner")]
    [InlineData("completer")]
    [InlineData("no_management")]
    public async Task ShouldOmitClosureCountsAndActionsGivenIneligibleActor(string role)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await ReadyAsync(fixture,
            role == "completer" ? fixture.ApproverUserId : fixture.OwnerUserId);
        var actor = role switch
        {
            "finding_owner" => fixture.LeadUserId,
            "completer" => fixture.ApproverUserId,
            "no_management" => fixture.OutsiderUserId,
            _ => fixture.OwnerUserId,
        };
        var candidate = FindingClosureWork.Candidate(finding)!;

        // Act
        var queue = await fixture.AsAsync(actor, new ListWork(fixture.TenantId,
            fixture.ProgramId, "all"));
        var detail = await fixture.Scenario(actor).When(new GetWorkItem(fixture.TenantId,
            fixture.ProgramId, candidate.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        var reminders = await fixture.AsAsync(actor,
            new ListWorkReminders(fixture.TenantId, fixture.ProgramId));
        var digest = await fixture.AsAsync(actor,
            new GetWorkDigest(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), queue.Counts);
        Assert.Empty(queue.Items);
        Assert.False(detail.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, detail.Error.Kind);
        Assert.Empty(reminders);
        Assert.Empty(digest.DueSoon);
        Assert.Empty(digest.Overdue);
    }

    [Fact]
    public async Task ShouldDropPreviousAssignmentGivenClosureProposalRevisionChange()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await ReadyAsync(fixture, fixture.OwnerUserId);
        var candidate = FindingClosureWork.Candidate(finding)!;
        await fixture.AsAsync(fixture.ApproverUserId, new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, candidate.WorkItemId, 0, fixture.ApproverMemberId));

        // Act
        var proposal = finding.ClosureProposal!;
        finding = await fixture.AsAsync(fixture.LeadUserId, new WithdrawFindingClosure(
            Uuid.CreateVersion4(),
            fixture.TenantId,
            fixture.ProgramId,
            finding.FindingId,
            finding.Revision,
            proposal.ClosureId,
            proposal.ProposalRevision
        ));
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(
            fixture,
            EvidenceInspectionOutcome.Clean
        );
        var nextProposal = ProposeFindingClosureHandlerTests.Command(fixture, finding, artifact) with
        {
            ClosureId = proposal.ClosureId,
            PreviousProposalRevision = proposal.ProposalRevision,
        };
        finding = await fixture.AsAsync(fixture.LeadUserId, nextProposal);
        var queue = await fixture.AsAsync(fixture.ApproverUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "unassigned"));
        var previous = await fixture.Scenario(fixture.ApproverUserId).When(new GetWorkItem(fixture.TenantId, fixture.ProgramId, candidate.WorkItemId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);

        // Assert
        var item = Assert.Single(queue.Items);
        Assert.NotEqual(candidate.WorkItemId, item.WorkItemId);
        Assert.Equal(FindingClosureWork.Candidate(finding)!.WorkItemId, item.WorkItemId);
        Assert.Null(item.AssigneeMemberId);
        Assert.False(previous.IsSuccess);
        Assert.Equal(RequestErrorKind.NotFound, previous.Error.Kind);
    }

    [Fact]
    public async Task ShouldRejectAssignmentGivenSourceInvolvedMember()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await ReadyAsync(fixture, fixture.OwnerUserId);
        var candidate = FindingClosureWork.Candidate(finding)!;

        // Act
        var assigned = await fixture.Scenario(fixture.ApproverUserId).When(new AssignWorkItem(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, candidate.WorkItemId,
                0, fixture.OwnerMemberId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.False(assigned.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, assigned.Error.Kind);
    }

    [Fact]
    public async Task ShouldFenceClosureCountsGivenLaggingOrChangingSourceProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        var finding = await ReadyAsync(fixture, fixture.OwnerUserId);
        var events = fixture.Provider.GetRequiredService<IDomainEventReader>();
        await using var findingScope = fixture.Provider.CreateAsyncScope();
        await using var directory = new CassieFindingClosureWorkItemDirectory(database.Database,
            findingScope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var consistency = new WorkQueueReadConsistency(events, [directory]);
        var lagging = await consistency.CaptureAsync(fixture.TenantId, CancellationToken.None);
        var pattern = directory.SourcePattern(fixture.TenantId);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity(CassieFindingClosureWorkItemDirectory.ProjectorName,
                             pattern), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            var cursor = ProjectionCheckpoint.Start.Cursor;
            await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await directory.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        var projected = await directory.LoadProjectedProgramAsync(
            fixture.TenantId,
            fixture.ProgramId,
            CancellationToken.None
        );
        var projectedStates = await ReadProjectedStatesAsync(database);
        var captured = await consistency.CaptureAsync(fixture.TenantId, CancellationToken.None);
        await using var scope = fixture.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var queue = new WorkQueueReader(services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<WorkAssignmentReader>(), services.GetRequiredService<ControlReader>(), services.GetRequiredService<PolicyReader>(),
            services.GetRequiredService<OperatingAuthority>(), TimeProvider.System, consistency,
            accountableWorkItems: [directory],
            operatingReader: services.GetRequiredService<ControlOperationsReader>(),
            mappingReader: services.GetRequiredService<ControlMappingReader>(),
            applicabilityReader: services.GetRequiredService<ApplicabilityReader>(),
            evaluationReader: services.GetRequiredService<ControlEvaluationReader>(),
            riskGovernance: services.GetRequiredService<Badger.Features.Risks.Readers.RiskGovernanceReader>(),
            evidenceRequests: services.GetRequiredService<Badger.Features.Evidence.Readers.EvidenceRequestReader>(),
            sourcePermissions: services.GetRequiredService<IPermissionAuthorizer>());

        // Act
        var read = await queue.ReadAsync(fixture.TenantId, fixture.ProgramId,
            new OperationsActor(fixture.ApproverUserId, fixture.ApproverMemberId, "Reviewer"),
            30, CancellationToken.None);
        var proposal = finding.ClosureProposal!;
        await fixture.AsAsync(fixture.LeadUserId, new WithdrawFindingClosure(
            Uuid.CreateVersion4(),
            fixture.TenantId,
            fixture.ProgramId,
            finding.FindingId,
            finding.Revision,
            proposal.ClosureId,
            proposal.ProposalRevision
        ));
        var changed = await consistency.ConfirmUnchangedAndCaughtUpAsync(fixture.TenantId,
            captured.Value, CancellationToken.None);

        // Assert
        Assert.False(lagging.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, lagging.Error.Kind);
        Assert.True(lagging.Error.IsTransient);
        Assert.True(captured.IsSuccess);
        Assert.NotNull(FindingClosureWork.Candidate(finding));
        Assert.Single(projectedStates);
        Assert.NotNull(FindingClosureWork.Candidate(Assert.Single(projectedStates)));
        Assert.True(projected.IsSuccess, projected.Error?.Message);
        Assert.Single(projected.Value!);
        Assert.True(read.IsSuccess);
        var entry = Assert.Single(read.Value.Entries);
        Assert.Equal(FindingClosureWork.Kind, entry.Item.Kind);
        Assert.Equal(finding.FindingId, entry.Item.SourceId);
        Assert.False(changed.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error.Kind);
        Assert.True(changed.Error.IsTransient);
    }

    static async Task<FindingView> ReadyAsync(OperationsFixture fixture, Uuid completerUserId)
    {
        var finding = await fixture.RaiseFindingAsync(
            fixture.LeadMemberId,
            fixture.Today.AddDays(-8)
        );
        finding = await fixture.AddActionAsync(
            finding,
            fixture.OwnerMemberId,
            fixture.Today,
            $"Fix item due {fixture.Today:yyyy-MM-dd}."
        );
        finding = await fixture.AsAsync(completerUserId, fixture.Complete(finding,
            Assert.Single(finding.CorrectiveActions).ActionId, "Removed obsolete access.",
            OperationsFixture.FullSupport));
        finding = await fixture.ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(
            fixture,
            EvidenceInspectionOutcome.Clean
        );
        return await fixture.AsAsync(
            fixture.LeadUserId,
            ProposeFindingClosureHandlerTests.Command(fixture, finding, artifact)
        );
    }

    static async Task<List<FindingClosureWorkState>> ReadProjectedStatesAsync(
        CassieRepositoryTestDatabase database
    )
    {
        var states = new List<FindingClosureWorkState>();
        await using var connection = await database.DataSource.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload FROM work_finding_closures";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var state = System.Text.Json.JsonSerializer.Deserialize(
                reader.GetString(0),
                ComplianceCoreJsonContext.Default.FindingClosureWorkState
            );
            Assert.NotNull(state);
            states.Add(state);
        }
        return states;
    }
}
