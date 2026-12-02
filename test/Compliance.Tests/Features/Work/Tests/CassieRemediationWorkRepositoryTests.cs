using Cntryl.Cassie.Commands;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Remediation.Commands;
using Bdgrz.Compliance.Features.Remediation.Events;
using Bdgrz.Compliance.Features.Remediation.Handlers;
using Bdgrz.Compliance.Features.Remediation.Readers;
using Bdgrz.Compliance.Features.Work.Readers;
using Bdgrz.Compliance.Features.Work.Services;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Testing;
namespace Bdgrz.Compliance.Tests.Features.Work.Tests;

[Trait("Category", "CassieIntegration")]
[Collection("Cassie test server")]
public sealed class CassieRemediationWorkRepositoryTests
{
    [Fact]
    public async Task ShouldReadCommittedWorkGivenRepositoryRecreated()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        var reader = scope.ServiceProvider.GetRequiredService<FindingReader>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await using (var writer = new CassieCorrectiveActionWorkItemDirectory(database.Database, reader, TimeProvider.System))
            await ProjectAsync(writer, CassieCorrectiveActionWorkItemDirectory.ProjectorName, writer.SourcePattern(fixture.TenantId),
                ProjectionCheckpoint.Start, events, writer.ApplyAsync);

        // Act
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database, reader, TimeProvider.System);
        var work = await repository.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);
        var otherProgram = await repository.LoadProjectedProgramAsync(fixture.TenantId, Uuid.CreateVersion4(), ct: TestContext.Current.CancellationToken);
        var otherTenant = await repository.LoadProjectedProgramAsync(Uuid.CreateVersion4(), fixture.ProgramId, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(work.IsSuccess, work.Error?.Message);
        Assert.Equal(Assert.Single(finding.CorrectiveActions).Description, Assert.Single(work.Value).Summary);
        Assert.Empty(otherProgram.Value);
        Assert.Empty(otherTenant.Value);
        Assert.True(await repository.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken) > 0);
        Assert.NotEqual(ProjectionCheckpoint.Start, await repository.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRollbackRowsRevisionAndCheckpointGivenProjectionBatchDiscarded()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var pattern = repository.SourcePattern(fixture.TenantId);

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(
            CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await ApplySourceAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), pattern, ProjectionCheckpoint.Start, repository.ApplyAsync);

        // Assert
        Assert.Empty((await repository.LoadProjectedProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken)).Value);
        Assert.Equal(0, await repository.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken));
        Assert.Equal(ProjectionCheckpoint.Start, await repository.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldKeepRebuildRowsSeparateGivenCandidateGenerationProjected()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var pattern = repository.SourcePattern(fixture.TenantId);
        var candidate = new CheckpointIdentity(CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern, "candidate");
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(candidate, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            var cursor = await ApplySourceAsync(events, pattern, ProjectionCheckpoint.Start, repository.ApplyAsync);
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        var published = await repository.LoadProjectedProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);
        var publishedRevision = await repository.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var candidateCheckpoint = await ((IProjectionStore)repository).LoadCheckpointAsync(candidate, TestContext.Current.CancellationToken);
        await ProjectAsync(repository, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern,
            ProjectionCheckpoint.Start, events, repository.ApplyAsync);

        // Assert
        Assert.Empty(published.Value);
        Assert.Equal(0, publishedRevision);
        Assert.NotEqual(ProjectionCheckpoint.Start, candidateCheckpoint);
        Assert.Single((await repository.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ShouldRefuseCrossTenantWriteGivenBatchBoundToAnotherTenant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        var owner = await fixture.FindingStreamAsync(finding.FindingId);
        await using var repository = new CassieFindingClosureWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var otherTenant = Uuid.CreateVersion4();

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(
            CassieFindingClosureWorkItemDirectory.ProjectorName, repository.SourcePattern(otherTenant)), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await repository.ApplyAsync(owner.Raised!));

        // Assert
        Assert.Empty((await repository.LoadProjectedProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken)).Value);
        Assert.Empty((await repository.LoadProjectedProgramAsync(otherTenant, fixture.ProgramId, ct: TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task ShouldRefreshOwnedWorkGivenCorrectiveActionChanged()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var pattern = repository.SourcePattern(fixture.TenantId);
        await ProjectAsync(repository, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern,
            ProjectionCheckpoint.Start, events, repository.ApplyAsync);
        var checkpoint = await repository.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var before = Assert.Single((await repository.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken)).Value);
        var command = CorrectiveActionChangeWorkflowTests.Change(fixture, finding);

        // Act
        await fixture.AsAsync(fixture.LeadUserId, command);
        await ProjectAsync(repository, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern,
            checkpoint, events, repository.ApplyAsync);
        var result = await repository.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var current = Assert.Single(result.Value);
        Assert.Equal(before.WorkItemId, current.WorkItemId);
        Assert.Equal(command.Description.Trim(), current.Summary);
        Assert.Equal(command.OwnerMemberId, current.Responsible.Id);
        Assert.Equal(command.DueOn, current.DueOn);
    }

    [Fact]
    public async Task ShouldCreateClosureReviewOnlyAfterProposalGivenActionCancelled()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        var reader = scope.ServiceProvider.GetRequiredService<FindingReader>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await using var work = new CassieCorrectiveActionWorkItemDirectory(database.Database, reader, TimeProvider.System);
        await using var closures = new CassieFindingClosureWorkItemDirectory(database.Database, reader, TimeProvider.System);
        var pattern = work.SourcePattern(fixture.TenantId);
        await ProjectAsync(work, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern,
            ProjectionCheckpoint.Start, events, work.ApplyAsync);
        await ProjectAsync(closures, CassieFindingClosureWorkItemDirectory.ProjectorName, pattern,
            ProjectionCheckpoint.Start, events, closures.ApplyAsync);
        var workCheckpoint = await work.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var closureCheckpoint = await closures.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var action = Assert.Single(finding.CorrectiveActions);

        // Act
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, new CancelCorrectiveAction(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, finding.FindingId, action.Revision, action.ActionId, "Duplicate; retained work covers it."));
        await ProjectAsync(work, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern, workCheckpoint, events, work.ApplyAsync);
        await ProjectAsync(closures, CassieFindingClosureWorkItemDirectory.ProjectorName, pattern, closureCheckpoint, events, closures.ApplyAsync);
        var cancelledWork = await work.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);
        var cancelledClosures = await closures.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, TestContext.Current.CancellationToken);

        Assert.Equal("cancelled", Assert.Single(cancelled.CorrectiveActions).Status);
        Assert.True(cancelledWork.IsSuccess, cancelledWork.Error?.Message);
        Assert.Empty(cancelledWork.Value);
        Assert.True(cancelledClosures.IsSuccess, cancelledClosures.Error?.Message);
        Assert.Empty(cancelledClosures.Value);

        closureCheckpoint = await closures.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var resolved = await fixture.ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        var outcome = Assert.Single((await fixture.FindingHistoryAsync(finding.FindingId)).Facts
            .OfType<FindingCorrectiveActionResolved>());
        Assert.Equal(action.ActionId, outcome.ActionId);
        Assert.Equal("cancelled", outcome.Outcome);
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var proposal = ProposeFindingClosureHandlerTests.Command(fixture, resolved, artifact);
        var handler = ActivatorUtilities.CreateInstance<ProposeFindingClosureHandler>(scope.ServiceProvider);
        var proposed = await handler.HandleAsync(ProposeFindingClosureHandlerTests.Context(proposal, fixture.OwnerUserId),
            CancellationToken.None);
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);
        var stored = await fixture.FindingStreamAsync(finding.FindingId);
        var recorded = Assert.IsType<FindingClosureProposed>(stored.ClosureProposal);
        Assert.Equal(proposal.ClosureId, recorded.ClosureId);
        Assert.Equal(fixture.OwnerMemberId.ToString(), recorded.ProposedBy.Id);
        await ProjectAsync(closures, CassieFindingClosureWorkItemDirectory.ProjectorName, pattern, closureCheckpoint, events, closures.ApplyAsync);
        var closureWork = await closures.LoadProgramAsync(fixture.TenantId, fixture.ProgramId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(closureWork.IsSuccess, closureWork.Error?.Message);
        var closure = Assert.Single(closureWork.Value);
        Assert.Equal(FindingClosureWork.Kind, closure.Kind);
        Assert.Single(closure.Excluded);
        Assert.Contains(fixture.OwnerMemberId, closure.Excluded);
        Assert.DoesNotContain(fixture.LeadMemberId, closure.Excluded);
        Assert.DoesNotContain(fixture.ApproverMemberId, closure.Excluded);
    }

    [Fact]
    public async Task ShouldRefusePoisonedRowGivenPayloadNamesAnotherTenant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        await ProjectAsync(repository, CassieCorrectiveActionWorkItemDirectory.ProjectorName,
            repository.SourcePattern(fixture.TenantId), ProjectionCheckpoint.Start,
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), repository.ApplyAsync);
        await using var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload FROM work_corrective_actions";
        var original = Assert.IsType<string>(await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken));
        var poisoned = original.Replace(fixture.TenantId.ToString(), Uuid.CreateVersion4().ToString(), StringComparison.Ordinal);
        Assert.NotEqual(original, poisoned);
        command.CommandText = "UPDATE work_corrective_actions SET payload = @payload";
        _ = command.Parameters.Add(new CassieParameter { ParameterName = "payload", Value = poisoned });
        Assert.Equal(1, await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken));

        // Act
        var result = await repository.LoadProjectedProgramAsync(fixture.TenantId, fixture.ProgramId, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ShouldPreservePoisonedRowAndCheckpointGivenRefreshFindsPreviousScopeMismatch(bool closure, bool program)
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        var reader = scope.ServiceProvider.GetRequiredService<FindingReader>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await using var work = new CassieCorrectiveActionWorkItemDirectory(database.Database, reader, TimeProvider.System);
        await using var closures = new CassieFindingClosureWorkItemDirectory(database.Database, reader, TimeProvider.System);
        IProjectionStore repository = closure ? closures : work;
        Func<DomainEvent, CancellationToken, ValueTask> apply = closure ? closures.ApplyAsync : work.ApplyAsync;
        var name = closure ? CassieFindingClosureWorkItemDirectory.ProjectorName : CassieCorrectiveActionWorkItemDirectory.ProjectorName;
        var table = closure ? "work_finding_closures" : "work_corrective_actions";
        var pattern = work.SourcePattern(fixture.TenantId);
        var identity = new CheckpointIdentity(name, pattern);
        await ProjectAsync(repository, name, pattern, ProjectionCheckpoint.Start, events, apply);
        var checkpoint = await repository.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken);
        var revision = await work.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var original = await ReadPayloadAsync(database, table);
        var oldId = program ? fixture.ProgramId : fixture.TenantId;
        var poisoned = original.Replace(oldId.ToString(), Uuid.CreateVersion4().ToString(), StringComparison.Ordinal);
        Assert.NotEqual(original, poisoned);
        await using (var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"UPDATE {table} SET payload = @payload";
            _ = command.Parameters.Add(new CassieParameter { ParameterName = "payload", Value = poisoned });
            Assert.Equal(1, await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken));
        }
        var retained = await ReadPayloadAsync(database, table);
        await fixture.AsAsync(fixture.LeadUserId, CorrectiveActionChangeWorkflowTests.Change(fixture, finding));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectAsync(repository, name, pattern, checkpoint, events, apply));

        // Assert
        Assert.Equal(retained, await ReadPayloadAsync(database, table));
        Assert.Equal(checkpoint, await repository.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken));
        Assert.Equal(revision, await work.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRefuseRefreshWithoutMutationGivenWorkIdentityBelongsToAnotherFinding()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var finding = await CorrectiveActionChangeWorkflowTests.OpenAsync(fixture);
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await using var repository = new CassieCorrectiveActionWorkItemDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<FindingReader>(), TimeProvider.System);
        var pattern = repository.SourcePattern(fixture.TenantId);
        var identity = new CheckpointIdentity(CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern);
        await ProjectAsync(repository, CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern,
            ProjectionCheckpoint.Start, events, repository.ApplyAsync);
        var checkpoint = await repository.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var revision = await repository.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken);
        var original = await ReadPayloadAsync(database, "work_corrective_actions");
        var otherFinding = Uuid.CreateVersion4();
        var foreign = original.Replace(finding.FindingId.ToString(), otherFinding.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(original, foreign);
        await using (var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE work_corrective_actions SET finding_id = @finding, payload = @payload";
            _ = command.Parameters.Add(new CassieParameter { ParameterName = "finding", Value = otherFinding.ToString() });
            _ = command.Parameters.Add(new CassieParameter { ParameterName = "payload", Value = foreign });
            Assert.Equal(1, await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken));
        }
        var retained = await ReadPayloadAsync(database, "work_corrective_actions");
        await fixture.AsAsync(fixture.LeadUserId, CorrectiveActionChangeWorkflowTests.Change(fixture, finding));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => ProjectAsync(repository,
            CassieCorrectiveActionWorkItemDirectory.ProjectorName, pattern, checkpoint, events, repository.ApplyAsync));

        // Assert
        Assert.Equal(retained, await ReadPayloadAsync(database, "work_corrective_actions"));
        Assert.Equal(checkpoint, await repository.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken));
        Assert.Equal(revision, await repository.LoadRevisionAsync(fixture.TenantId, TestContext.Current.CancellationToken));
    }

    static async Task<string> ReadPayloadAsync(CassieRepositoryTestDatabase database, string table)
    {
        await using var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT payload FROM {table}";
        return Assert.IsType<string>(await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken));
    }

    static async Task ProjectAsync(IProjectionStore repository, string name, EventStreamPattern pattern,
        ProjectionCheckpoint checkpoint, IDomainEventReader events, Func<DomainEvent, CancellationToken, ValueTask> apply)
    {
        await using var batch = await repository.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(name, pattern), checkpoint), TestContext.Current.CancellationToken);
        var cursor = await ApplySourceAsync(events, pattern, checkpoint, apply);
        await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
    }

    static async Task<EventCursor> ApplySourceAsync(IDomainEventReader events, EventStreamPattern pattern,
        ProjectionCheckpoint checkpoint, Func<DomainEvent, CancellationToken, ValueTask> apply)
    {
        var cursor = checkpoint.Cursor;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            await apply(record.Event, CancellationToken.None);
            cursor = record.NextCursor;
        }
        return cursor;
    }
}
